using SpotifyAPI.Web;
using SpotifyAPI.Web.Auth;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media.Imaging;

namespace SurfaceFrame;

public partial class MainWindow
{
    private static readonly Uri Callback = new("http://127.0.0.1:55431/callback");
    private CancellationTokenSource spotifyLifetime = new();
    private SpotifyClient? spotify;
    private DateTime spotifyDue, pausedUntil, spotifyBlockedUntil;
    private bool spotifyBusy, playing, spotifyLoaded;
    private bool shuffleOn, repeatAll;
    private DateTime lastSpotifyTick;
    private bool wasBlack;
    private int spotifyFailures;
    private bool checkTrack = true;
    private bool lastVisible;
    private DateTime lastGoodPlayback;
    internal async Task VerifySpotifyAsync()
    {
        if (!settings.ShowSpotifyPlayer || string.IsNullOrEmpty(settings.SpotifyClientId))
        {
            SpotifyStatus = "Attiva il lettore e salva il Client ID.";
            return;
        }
        if (spotifyBusy || DateTime.UtcNow < spotifyBlockedUntil) return;
        if (spotify == null) spotifyLoaded = false;
        checkTrack = true;
        SpotifyStatus = "Verifica del brano in corso…";
        await SpotifyWorkAsync(null);
    }
    internal static bool PreferDirect(bool requested, bool hasCommand) => requested && !hasCommand;
    internal static DateTime NextSpotifyCheck(DateTime now, DateTime due, DateTime blocked,
        DateTime previous, bool woke)
    {
        if (woke || (previous != default && now - previous > TimeSpan.FromMinutes(2)))
            due = now;
        return due < blocked ? blocked : due;
    }
    private readonly Queue<string> pendingMusicCommands = new();
    private double progressMs, durationMs;
    private long progressAt;
    private string? coverUrl;
    internal string SpotifyStatus { get; private set; } = "Spotify non collegato.";
    private string SpotifyPath => Path.Combine(storage.Root, "auth", "spotify.bin");

    internal async Task ConnectSpotifyAsync()
    {
        string id = settings.SpotifyClientId;
        if (id.Length != 32 || !id.All(Uri.IsHexDigit))
        {
            SpotifyStatus = "Controlla il Client ID di Spotify.";
            return;
        }
        var cancel = spotifyLifetime.Token;
        SpotifyStatus = "Completa l’accesso nel browser entro tre minuti.";
        try
        {
            var (verifier, challenge) = PKCEUtil.GenerateCodes();
            string state = Guid.NewGuid().ToString("N");
            var login = new LoginRequest(Callback, id, LoginRequest.ResponseType.Code)
            {
                CodeChallenge = challenge, CodeChallengeMethod = "S256", State = state,
                Scope = new[] { Scopes.UserReadPlaybackState, Scopes.UserModifyPlaybackState }
            };
            var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var server = new EmbedIOAuthServer(Callback, Callback.Port);
            server.AuthorizationCodeReceived += (_, response) =>
            {
                if (response.State == state) result.TrySetResult(response.Code);
                return Task.CompletedTask;
            };
            server.ErrorReceived += (_, _, returnedState) => { if (state == returnedState) result.TrySetCanceled(); return Task.CompletedTask; };
            await server.Start();
            try
            {
                BrowserUtil.Open(login.ToUri());
                string code = await result.Task.WaitAsync(TimeSpan.FromMinutes(3), cancel);
                var token = await new OAuthClient().RequestToken(new PKCETokenRequest(id, code, Callback, verifier), cancel);
                cancel.ThrowIfCancellationRequested();
                SetSpotifySession(id, token);
            }
            finally { await server.Stop(); }
        }
        catch (Exception) when (!cancel.IsCancellationRequested)
        {
            SpotifyStatus = "Accesso non completato. Verifica Client ID, URI, porta locale e consenso.";
        }
        catch (Exception) when (cancel.IsCancellationRequested) { }
    }

    internal static string KeepRefresh(PKCETokenResponse response, string previous)
    {
        if (string.IsNullOrWhiteSpace(response.RefreshToken)) response.RefreshToken = previous;
        return response.RefreshToken;
    }

    private void SetSpotifySession(string id, PKCETokenResponse token)
    {
        var auth = new PKCEAuthenticator(id, token);
        var client = new SpotifyClient(SpotifyClientConfig.CreateDefault().WithAuthenticator(auth));
        void Remember(string refresh)
        {
            if (string.IsNullOrEmpty(refresh)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(SpotifyPath)!);
            var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(refresh), Encoding.UTF8.GetBytes(id),
                DataProtectionScope.CurrentUser);
            File.WriteAllBytes(SpotifyPath + ".tmp", bytes);
            File.Move(SpotifyPath + ".tmp", SpotifyPath, true);
        }
        var retained = token.RefreshToken;
        Remember(retained);
        auth.TokenRefreshed += (_, renewed) =>
        {
            // The authenticator mutates InitialToken before this callback. Restore it synchronously.
            var fresh = KeepRefresh(renewed, retained);
            if (fresh == retained) return;
            retained = fresh;
            Dispatcher.InvokeAsync(() =>
            {
                if (closed || client != spotify) return;
                try { Remember(fresh); }
                catch { SpotifyStatus = "Sessione non salvata. Ricollega Spotify al prossimo avvio."; }
            });
        };
        spotify = client;
        spotifyLoaded = true;
        spotifyDue = DateTime.MinValue;
        SpotifyStatus = "Spotify collegato.";
    }

    internal void DisconnectSpotify()
    {
        pendingMusicCommands.Clear();
        spotifyLifetime.Cancel();
        spotifyLifetime = new();
        spotify = null;
        spotifyLoaded = true;
        playing = false;
        pausedUntil = DateTime.MinValue;
        SpotifyPanel.Visibility = Visibility.Collapsed;
        SpotifyCover.Source = null;
        coverUrl = null;
        SpotifyStatus = "Spotify non collegato.";
        try { File.Delete(SpotifyPath); }
        catch { SpotifyStatus = "Impossibile rimuovere la sessione salvata."; }
    }

    private void UpdateSpotify(DateTime now)
    {
        bool black = NightBlack.Visibility == Visibility.Visible;
        spotifyDue = NextSpotifyCheck(now, spotifyDue, spotifyBlockedUntil, lastSpotifyTick, wasBlack && !black);
        if (wasBlack && !black && spotifyLoaded && spotify != null)
            storage.Log("Spotify · fine oscuramento, controllo programmato");
        wasBlack = black;
        lastSpotifyTick = now;
        bool visible = settings.ShowSpotifyPlayer && mode == Mode.Frame &&
            NightBlack.Visibility != Visibility.Visible;
        if (visible && !lastVisible)
        {
            spotifyDue = spotifyBlockedUntil;
            checkTrack = true;
        }
        lastVisible = visible;
        SpotifyPanel.Visibility = visible && (playing || now < pausedUntil) ? Visibility.Visible : Visibility.Collapsed;
        if (visible && playing && durationMs > 0)
            SpotifyProgress.Value = Math.Clamp((progressMs + Environment.TickCount64 - progressAt) / durationMs, 0, 1);
        if (!settings.ShowSpotifyPlayer || (!visible && settingsWindow is null && activeBridge == null) || spotifyBusy ||
            now < spotifyDue || string.IsNullOrEmpty(settings.SpotifyClientId)) return;
        if (!spotifyLoaded || spotify is not null) _ = SpotifyWorkAsync(null);
    }

    internal static bool ShowTrack(bool active, bool wasPlaying, bool hasTrack, DateTime now, ref DateTime grace)
    {
        if (!hasTrack || active) grace = DateTime.MinValue;
        else if (wasPlaying) grace = now.AddSeconds(15);
        return hasTrack && (active || now < grace);
    }

    private async Task SpotifyWorkAsync(string? command)
    {
        if (DateTime.UtcNow < spotifyBlockedUntil) return;
        if (spotifyBusy)
        {
            if (command != null && pendingMusicCommands.Count < 4) pendingMusicCommands.Enqueue(command);
            return;
        }
        spotifyBusy = true;
        var lifetime = spotifyLifetime.Token;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var cancel = timeout.Token;
        int delay = 8;
        try
        {
            if (!spotifyLoaded)
            {
                spotifyLoaded = true;
                if (!File.Exists(SpotifyPath))
                {
                    SpotifyStatus = "Sessione assente. Premi Salva e collega Spotify.";
                    return;
                }
                var id = settings.SpotifyClientId;
                var refresh = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(SpotifyPath),
                    Encoding.UTF8.GetBytes(id), DataProtectionScope.CurrentUser));
                var session = await new OAuthClient().RequestToken(new PKCETokenRefreshRequest(id, refresh), cancel);
                cancel.ThrowIfCancellationRequested();
                KeepRefresh(session, refresh);
                SetSpotifySession(id, session);
            }
            if (spotify is not { } client) return;
            var player = client.Player;
            if (command != null)
            {
                switch (command)
                {
                    case "shuffle": await player.SetShuffle(new PlayerShuffleRequest(!shuffleOn), cancel); break;
                    case "repeat": await player.SetRepeat(new PlayerSetRepeatRequest(repeatAll ?
                        PlayerSetRepeatRequest.State.Off : PlayerSetRepeatRequest.State.Context), cancel); break;
                    case "previous": await player.SkipPrevious(cancel); break;
                    case "next": await player.SkipNext(cancel); break;
                    case "pause": await player.PausePlayback(cancel); break;
                    case "play": await player.ResumePlayback(cancel); break;
                }
                await Task.Delay(500, cancel);
            }
            // Alternate endpoints while idle without doubling the polling rate.
            bool direct = PreferDirect(checkTrack, command != null);
            checkTrack = !direct;
            var playbackState = direct ? null : await player.GetCurrentPlayback(cancel);
            var song = direct ? await player.GetCurrentlyPlaying(
                new PlayerCurrentlyPlayingRequest(PlayerCurrentlyPlayingRequest.AdditionalTypes.Track), cancel) : null;
            cancel.ThrowIfCancellationRequested();
            if (client != spotify) return;
            if (spotifyFailures > 0) storage.Log("Spotify · comunicazione ripristinata");
            spotifyFailures = 0;
            var track = (direct ? song?.Item : playbackState?.Item) as FullTrack;
            var active = (direct ? song?.IsPlaying : playbackState?.IsPlaying) == true;
            var now = DateTime.UtcNow;
            if (active && track != null)
            {
                lastGoodPlayback = now;
                checkTrack = false;
            }
            else if (!direct && playing && command == null && now - lastGoodPlayback < TimeSpan.FromSeconds(12))
            {
                checkTrack = true;
                delay = 1;
                return;
            }
            bool show = ShowTrack(active, playing, track != null, DateTime.UtcNow, ref pausedUntil);
            playing = active && track != null;
            SpotifyCommandStatus.Text = "";
            if (!show || track == null)
            {
                SpotifyStatus = $"{DateTime.Now:HH:mm:ss} · {(direct ? "Brano" : "Dispositivo")} · " +
                    (active ? "Contenuto senza dati musicali." : "Nessun brano in riproduzione.");
                SpotifyCover.Source = null;
                coverUrl = null;
                return;
            }
            delay = 5;
            SpotifyStatus = $"{DateTime.Now:HH:mm:ss} · {(direct ? "Brano" : "Dispositivo")} · {track.Name}";
            SpotifyTitle.Text = track.Name;
            SpotifyDetails.Text = string.Join(", ", track.Artists?.Select(a => a.Name) ?? []);
            progressMs = song?.ProgressMs ?? playbackState?.ProgressMs ?? 0;
            durationMs = track.DurationMs;
            progressAt = Environment.TickCount64;
            SpotifyProgress.Value = durationMs > 0 ? Math.Clamp(progressMs / durationMs, 0, 1) : 0;
            if (playbackState != null) SetMusicModes(playbackState.ShuffleState, playbackState.RepeatState);
            SpotifyToggle.Content = playing ? "\uE769" : "\uE768";
            SpotifyToggle.ToolTip = playing ? "Pausa" : "Riprendi";
            AutomationProperties.SetName(SpotifyToggle, playing ? "Pausa" : "Riprendi");
            var url = track.Album?.Images?.OrderBy(i => Math.Abs(i.Width - 200)).FirstOrDefault()?.Url;
            try
            {
            if (url != coverUrl)
            {
                coverUrl = url;
                SpotifyCover.Source = null;
                SpotifyCover.Visibility = Visibility.Collapsed;
                if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.Host == "i.scdn.co")
                {
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.DecodePixelWidth = 180;
                    image.UriSource = uri;
                    image.EndInit();
                    SpotifyCover.Source = image;
                    SpotifyCover.Visibility = Visibility.Visible;
                }
            }
            }
            catch (Exception artworkError)
            {
                SpotifyCover.Visibility = Visibility.Collapsed;
                storage.Log("Spotify · copertina non disponibile",artworkError);
            }
        }
        catch (Exception error) when (!lifetime.IsCancellationRequested)
        {
            spotifyFailures++;
            delay = spotifyFailures == 1 ? 8 : 30;
            bool recover = spotify != null && (error is APIUnauthorizedException or ArgumentException ||
                error is APIException { Response.StatusCode: System.Net.HttpStatusCode.Unauthorized } ||
                spotifyFailures == 3 && error is HttpRequestException or OperationCanceledException);
            if (recover)
            {
                spotify = null;
                pendingMusicCommands.Clear();
                if (spotifyFailures == 1) delay = 1;
            }
            if (error is ArgumentException argument && spotifyFailures <= 2)
                storage.Log("Spotify · parametro " + (argument.ParamName == "refreshToken" ? "refreshToken" : "altro") +
                    " · " + error.TargetSite?.Name);
            if (spotifyFailures <= 2 || spotifyFailures % 20 == 0)
                storage.Log("Spotify · " + (recover ? "rinnovo sessione" :
                    spotify == null ? "ripristino sessione" : command == null ? "lettura stato" : "comando"), error);
            if (spotify == null) spotifyLoaded = false;
            SpotifyStatus = error switch
            {
                APITooManyRequestsException => "Spotify ha limitato le richieste. Attendo prima di riprovare.",
                ArgumentException when recover => "Sessione Spotify non valida. Ripristino automatico…",
                APIUnauthorizedException when recover => "Sessione scaduta. Rinnovo automatico in corso…",
                OperationCanceledException => "Spotify non risponde. Riprovo automaticamente.",
                HttpRequestException => "Rete non disponibile. Riprovo automaticamente.",
                APIUnauthorizedException or CryptographicException => "Ricollega Spotify dalle impostazioni.",
                APIException api when api.Response != null => $"Spotify HTTP {(int)api.Response.StatusCode} · {error.GetType().Name}. Nuovo tentativo automatico.",
                _ => $"Spotify · {error.GetType().Name}. Nuovo tentativo automatico."
            };
            if (error is APITooManyRequestsException rate)
            {
                delay = Math.Max(30, (int)Math.Ceiling(rate.RetryAfter.TotalSeconds));
                pendingMusicCommands.Clear();
                spotifyBlockedUntil = DateTime.UtcNow.AddSeconds(delay);
                SpotifyStatus = $"Limite Spotify. Nuovo controllo alle {spotifyBlockedUntil.ToLocalTime():dd/MM HH:mm:ss}.";
                storage.Log($"Spotify · limite richieste, attesa {delay} s");
            }
            if (command != null) SpotifyCommandStatus.Text = SpotifyStatus;
            else if (DateTime.UtcNow - lastGoodPlayback > TimeSpan.FromSeconds(12) || spotifyFailures > 1)
            { playing = false; pausedUntil = DateTime.MinValue; }
        }
        catch (Exception) when (cancel.IsCancellationRequested) { }
        finally
        {
            if (!lifetime.IsCancellationRequested) spotifyDue = DateTime.UtcNow.AddSeconds(delay);
            spotifyBusy = false;
            if (!lifetime.IsCancellationRequested && pendingMusicCommands.TryDequeue(out var pending))
                _ = SpotifyWorkAsync(pending);
        }
    }

    internal void SetMusicModes(bool shuffled, string? repeat)
    {
        shuffleOn = shuffled;
        repeatAll = repeat == "context";
        SpotifyShuffle.Tag = shuffled ? "on" : "off";
        SpotifyRepeat.Tag = repeatAll ? "on" : "off";
        SpotifyRepeat.Content = repeat == "track" ? "\uE8ED" : "\uE8EE";
        SpotifyShuffle.ToolTip = shuffled ? "Disattiva casuale" : "Attiva casuale";
        SpotifyRepeat.ToolTip = repeatAll ? "Disattiva ripeti tutto" : "Attiva ripeti tutto";
        AutomationProperties.SetName(SpotifyShuffle, (string)SpotifyShuffle.ToolTip);
        AutomationProperties.SetName(SpotifyRepeat, (string)SpotifyRepeat.ToolTip);
    }

    private async void SpotifyShuffle_Click(object sender, RoutedEventArgs args) => await SpotifyWorkAsync("shuffle");
    private async void SpotifyRepeat_Click(object sender, RoutedEventArgs args) => await SpotifyWorkAsync("repeat");
    private async void SpotifyPrevious_Click(object sender, RoutedEventArgs args) => await SpotifyWorkAsync("previous");
    private async void SpotifyNext_Click(object sender, RoutedEventArgs args) => await SpotifyWorkAsync("next");
    private async void SpotifyToggle_Click(object sender, RoutedEventArgs args) => await SpotifyWorkAsync(playing ? "pause" : "play");
}
