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
        Remember(token.RefreshToken);
        auth.TokenRefreshed += (_, renewed) => Dispatcher.InvokeAsync(() =>
        {
            if (closed || client != spotify) return;
            try { Remember(renewed.RefreshToken); }
            catch { SpotifyStatus = "Sessione non salvata. Ricollega Spotify al prossimo avvio."; }
        });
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
        bool visible = settings.ShowSpotifyPlayer && mode == Mode.Frame && current is not null &&
            NightBlack.Visibility != Visibility.Visible;
        SpotifyPanel.Visibility = visible && (playing || now < pausedUntil) ? Visibility.Visible : Visibility.Collapsed;
        if (visible && playing && durationMs > 0)
            SpotifyProgress.Value = Math.Clamp((progressMs + Environment.TickCount64 - progressAt) / durationMs, 0, 1);
        if (!settings.ShowSpotifyPlayer || (!visible && settingsWindow is null) || spotifyBusy ||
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
        var cancel = spotifyLifetime.Token;
        int delay = 8;
        try
        {
            if (!spotifyLoaded)
            {
                spotifyLoaded = true;
                if (!File.Exists(SpotifyPath)) return;
                var id = settings.SpotifyClientId;
                var refresh = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(SpotifyPath),
                    Encoding.UTF8.GetBytes(id), DataProtectionScope.CurrentUser));
                var session = await new OAuthClient().RequestToken(new PKCETokenRefreshRequest(id, refresh), cancel);
                cancel.ThrowIfCancellationRequested();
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
            var playbackState = await player.GetCurrentPlayback(cancel);
            if (cancel.IsCancellationRequested || client != spotify) return;
            var track = playbackState?.Item as FullTrack;
            var active = playbackState?.IsPlaying == true;
            bool show = ShowTrack(active, playing, track != null, DateTime.UtcNow, ref pausedUntil);
            playing = active && track != null;
            SpotifyCommandStatus.Text = "";
            if (!show || track == null)
            {
                SpotifyStatus = "Collegato · nessun brano in riproduzione.";
                SpotifyCover.Source = null;
                coverUrl = null;
                return;
            }
            delay = 5;
            SpotifyStatus = "Collegato · " + track.Name;
            SpotifyTitle.Text = track.Name;
            SpotifyDetails.Text = string.Join(", ", track.Artists.Select(a => a.Name));
            progressMs = playbackState!.ProgressMs;
            durationMs = track.DurationMs;
            progressAt = Environment.TickCount64;
            SpotifyProgress.Value = durationMs > 0 ? Math.Clamp(progressMs / durationMs, 0, 1) : 0;
            SetMusicModes(playbackState.ShuffleState, playbackState.RepeatState);
            SpotifyToggle.Content = playing ? "\uE769" : "\uE768";
            SpotifyToggle.ToolTip = playing ? "Pausa" : "Riprendi";
            AutomationProperties.SetName(SpotifyToggle, playing ? "Pausa" : "Riprendi");
            var url = track.Album?.Images?.OrderBy(i => Math.Abs(i.Width - 200)).FirstOrDefault()?.Url;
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
        catch (Exception error) when (!cancel.IsCancellationRequested)
        {
            delay = 30;
            if (spotify == null) spotifyLoaded = false;
            SpotifyStatus = error switch
            {
                APITooManyRequestsException => "Spotify ha limitato le richieste. Attendo prima di riprovare.",
                APIUnauthorizedException or CryptographicException => "Ricollega Spotify dalle impostazioni.",
                _ => "Spotify non disponibile. Controlla rete, account Premium e dispositivo attivo."
            };
            if (error is APITooManyRequestsException rate)
            {
                delay = Math.Max(30, (int)Math.Ceiling(rate.RetryAfter.TotalSeconds));
                pendingMusicCommands.Clear();
                spotifyBlockedUntil = DateTime.UtcNow.AddSeconds(delay);
            }
            if (command != null) SpotifyCommandStatus.Text = SpotifyStatus;
            else { playing = false; pausedUntil = DateTime.MinValue; }
        }
        catch (Exception) when (cancel.IsCancellationRequested) { }
        finally
        {
            if (!cancel.IsCancellationRequested) spotifyDue = DateTime.UtcNow.AddSeconds(delay);
            spotifyBusy = false;
            if (!cancel.IsCancellationRequested && pendingMusicCommands.TryDequeue(out var pending))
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
