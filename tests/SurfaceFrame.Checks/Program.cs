using System.IO;
using System.Threading.Tasks;
using System.Text;
using System.Net.Http;
using SurfaceFrame.Verification;

namespace SurfaceFrame;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        if (Environment.GetEnvironmentVariable("SURFACEFRAME_PREVIEW") is { Length: > 0 } folder)
        {
            var app = new App();
            app.InitializeComponent();
            var main = new MainWindow(new LocalStorage(folder));
            var dialog = new SettingsWindow(main, new FrameSettings());
            Directory.CreateDirectory(folder);
            for (int i = 0; i < dialog.Sections.Items.Count; i++)
            {
                dialog.Sections.SelectedIndex = i;
                var grid = (System.Windows.Controls.Grid)dialog.Content;
                grid.Measure(new System.Windows.Size(920, 660));
                grid.Arrange(new System.Windows.Rect(0,0,920,660));
                grid.UpdateLayout();
                var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(920,660,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                bmp.Render(grid);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
                using var output = File.Create(Path.Combine(folder, $"settings-{i}.png"));
                encoder.Save(output);
            }
            main.SurfaceRoot.Children.Remove(main.SpotifyPanel);
            var sample = new System.Windows.Controls.Grid {
                Background = new System.Windows.Media.LinearGradientBrush(System.Windows.Media.Colors.SteelBlue, System.Windows.Media.Colors.SandyBrown, 30) };
            sample.Children.Add(main.SpotifyPanel);
            main.SpotifyPanel.Visibility = System.Windows.Visibility.Visible;
            main.SpotifyPanel.Margin = new System.Windows.Thickness(24);
            main.SpotifyTitle.Text = "Luce sulle dune";
            main.SpotifyDetails.Text = "Artista di esempio";
            main.SpotifyCover.Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/SurfaceFrame;component/Assets/SurfaceFrame.ico"));
            main.SpotifyCover.Visibility = System.Windows.Visibility.Visible;
            main.SpotifyProgress.Value = .42;
            main.SetMusicModes(false, "off");
            if (Equals(main.SpotifyShuffle.Tag,"on") || Equals(main.SpotifyRepeat.Tag,"on")) throw new Exception();
            main.SetMusicModes(true, "context");
            if (!Equals(main.SpotifyShuffle.Tag,"on") || !Equals(main.SpotifyRepeat.Tag,"on")) throw new Exception();
            sample.Measure(new System.Windows.Size(436,260));
            sample.Arrange(new System.Windows.Rect(0,0,436,260));
            sample.UpdateLayout();
            var preview = new System.Windows.Media.Imaging.RenderTargetBitmap(872,520,192,192,System.Windows.Media.PixelFormats.Pbgra32);
            preview.Render(sample);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(preview));
            using (var stream = File.Create(Path.Combine(folder, "spotify.png"))) png.Save(stream);
            dialog.Close();
            main.Close();
            return 0;
        }
        BridgeChecks.Run();
        CoreChecks.RunAsync().GetAwaiter().GetResult();
        PhotoMetadataChecks.Run();
        CheckUpdates();
        CheckInstallationFolders();
        CheckOneDriveOptions();
        CheckDashboardInactive();
        CheckNightSchedule();
        CheckDisplayOffSchedule();
        CheckWeather();
        CheckContrast();
        CheckRecoveryAndClock();
        CheckSpotifyCallback().GetAwaiter().GetResult();
        var now = DateTime.UtcNow;
        var due = now.AddSeconds(30);
        var blocked = now.AddMinutes(3);
        if (MainWindow.NextSpotifyCheck(now,due,default,now,true) != now ||
            MainWindow.NextSpotifyCheck(now,due,default,now.AddHours(-8),false) != now ||
            MainWindow.NextSpotifyCheck(now,due,blocked,now,true) != blocked ||
            MainWindow.NextSpotifyCheck(now,due,default,now,false) != due)
            throw new Exception("Ripresa del controllo Spotify");
        Console.WriteLine("OK: uscita oscuramento, sospensione simulata, attesa Spotify e ciclo normale.");
        var grace = DateTime.MinValue;
        if (MainWindow.ShowTrack(false, false, true, now, ref grace) ||
            !MainWindow.ShowTrack(true, false, true, now, ref grace) ||
            !MainWindow.ShowTrack(false, true, true, now, ref grace) ||
            MainWindow.ShowTrack(false, false, true, now.AddSeconds(16), ref grace) ||
            MainWindow.ShowTrack(true, true, false, now, ref grace))
            throw new InvalidOperationException("Visibilità player Spotify");
        Console.WriteLine("OK: Spotify, riproduzione, pausa, scomparsa e assenza brano.");
        Console.WriteLine("OK: oscuramento e ripristino giornalieri e meteo Home Assistant.");
        CheckAdaptiveBrightness();
        CheckOfflinePhoto();
        Console.WriteLine("OK: modalità notte e salvataggio e riproduzione offline.");
        CheckImage(120, 80, 8, ".jpg", true, 0);
        CheckImage(80, 80, 1, ".jpg", true, 0);
        CheckImage(120, 80, 1, ".jpg", true);
        CheckImage(80, 120, 6, ".jpg", true);
        CheckImage(120, 80, 8, ".jpg", false);
        CheckImage(80, 80, 1, ".jpg", false);
        CheckImage(120, 80, 1, ".png", true);
        CheckImage(80, 120, 6, ".png", true);
        CheckImage(120, 80, 1, ".webp", true);
        CheckImage(120, 80, 8, ".webp", false);
        CheckImage(120, 80, 1, ".jpg", false, 1.6);
        Console.WriteLine("OK: decodifica JPG, PNG, WebP e orientamento EXIF, soglia e immagini quadrate.");
        return 0;
    }

    private static void CheckOneDriveOptions()
    {
        if (!new FrameSettings().UsesRclone ||
            new FrameSettings { MicrosoftClientId = Guid.NewGuid().ToString() }.UsesRclone ||
            !new FrameSettings { MicrosoftClientId = Guid.NewGuid().ToString(), UseRclone = true }.UsesRclone)
            throw new InvalidOperationException("Modalità OneDrive predefinita o migrazione impostazioni errata.");
        CheckPersonalDriveEndpointAsync().GetAwaiter().GetResult();
        Console.WriteLine("OK: lettura diretta di OneDrive personale e compatibilità delle impostazioni.");
    }

    private static async Task CheckPersonalDriveEndpointAsync()
    {
        using var graph = new HttpClient(new TestGraph("""{"id":"test-drive","driveType":"personal"}"""));
        if (await RcloneOneDrive.ResolvePersonalDriveAsync(graph, "test-token", CancellationToken.None) != "test-drive")
            throw new InvalidOperationException("Identificativo OneDrive perso.");
        using var business = new HttpClient(new TestGraph("""{"id":"other-drive","driveType":"business"}"""));
        try
        {
            await RcloneOneDrive.ResolvePersonalDriveAsync(business, "test-token", CancellationToken.None);
        }
        catch (RcloneException)
        {
            return;
        }
        throw new InvalidOperationException("OneDrive aziendale accettato.");
    }

    private sealed class TestGraph(string payload) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri?.AbsoluteUri != "https://graph.microsoft.com/v1.0/me/drive?$select=id,driveType" ||
                request.Headers.Authorization?.ToString() != "Bearer test-token")
                throw new InvalidOperationException("Richiesta al drive Microsoft errata.");
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            });
        }
    }

    private static void CheckDashboardInactive()
    {
        var host = new System.Windows.Controls.Grid();
        using var dashboard = new Dashboard(host, new LocalStorage());
        dashboard.Configure(new Uri("http://127.0.0.1:8123/"));
        dashboard.TimerTick();
        if (dashboard.CanRetry || !dashboard.RetryAsync().IsCompletedSuccessfully || host.Children.Count != 0)
            throw new InvalidOperationException("WebView2 è stato richiesto con Home Assistant chiuso.");
        dashboard.SetActive(true);
        if (!dashboard.CanRetry)
            throw new InvalidOperationException("WebView2 non disponibile in modalità Home Assistant.");
        dashboard.SetActive(false);
        if (dashboard.CanRetry)
            throw new InvalidOperationException("WebView2 richiesto al ritorno alla cornice.");
        Console.WriteLine("OK: Home Assistant non inizializza WebView2 in modalità cornice.");
    }

    private static void CheckOfflinePhoto()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var cache = new PhotoCache(new LocalStorage(folder));
            var settings = new FrameSettings { Sources = [new FolderSource { Address = "/Foto" }] };
            using var data = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Fixtures", "120x80-1.jpg"));
            var bitmap = PhotoDecoder.Decode(data, 1, 120, 80, false, CancellationToken.None).Bitmap!;
            var item = new PhotoItem("drive", "photo", "test.jpg", "revision", 0, 120, 80, 1);
            cache.Remember(settings, new DisplayPhoto(item, bitmap), CancellationToken.None);
            var restored = cache.Load(settings, null, [], CancellationToken.None);
            if (restored is not { FromCache: true } || restored.Item.Name != item.Name ||
                restored.Bitmap.PixelWidth != 120 || !restored.Bitmap.IsFrozen)
                throw new InvalidOperationException("La foto non è disponibile dalla cache offline.");
            settings.Sources[0].Address = "/Altre foto";
            if (cache.Load(settings, null, [], CancellationToken.None) is not null)
                throw new InvalidOperationException("La cache ha restituito una foto di un’altra cartella.");
            settings.Sources[0].Address = "/Foto";
            cache.Prune(settings, [], CancellationToken.None);
            if (cache.Load(settings, null, [], CancellationToken.None) is not null)
                throw new InvalidOperationException("La cache conserva una foto rimossa dal catalogo.");
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    private static void CheckNightSchedule()
    {
        var settings = new FrameSettings { NightEnabled = true };
        if (!settings.IsNight(new TimeOnly(23, 0)) || !settings.IsNight(new TimeOnly(0, 0)) ||
            settings.IsNight(new TimeOnly(7, 0)) || settings.IsNight(new TimeOnly(12, 0)))
            throw new InvalidOperationException("Orari notte dopo mezzanotte errati.");
        settings.NightStart = new TimeOnly(10, 0);
        settings.NightEnd = new TimeOnly(11, 0);
        if (!settings.IsNight(new TimeOnly(10, 30)) || settings.IsNight(new TimeOnly(0, 0)))
            throw new InvalidOperationException("Orari notte nello stesso giorno errati.");
        settings.NightEnabled = false;
        if (settings.IsNight(new TimeOnly(10, 30)))
            throw new InvalidOperationException("La modalità notte disattivata risulta attiva.");
    }

    private static void CheckDisplayOffSchedule()
    {
        var settings = new FrameSettings();
        if (!settings.DisplayOffEnabled || settings.IsBlackout(new(23, 29)) ||
            !settings.IsBlackout(new(23, 30)) || !settings.IsBlackout(new(0, 0)) ||
            !settings.IsBlackout(new(6, 59)) || settings.IsBlackout(new(7, 0)))
            throw new InvalidOperationException("Fascia notturna o ripristino mattutino errati.");

        settings.DisplayOffEnabled = false;
        if (settings.IsBlackout(new(23, 45)))
            throw new InvalidOperationException("Oscuramento programmato ancora attivo dopo la disattivazione.");
    }

    private static void CheckWeather()
    {
        var settings = new FrameSettings
        {
            DashboardUrl = "http://homeassistant.local:8123/dashboard-cornice/0",
            WeatherEntity = "weather.casa"
        };
        if (WeatherSource.From(settings) is not null || WeatherSource.IsWeatherEntity("weather.casa/../switch.luci"))
            throw new InvalidOperationException("Configurazione meteo incompleta o entità non valida accettata.");

        if (!settings.ClockVisible || !settings.WeatherVisible)
            throw new InvalidOperationException("Preferenze del widget predefinite errate.");
        settings.ShowClockWeather = false;
        if (settings.ClockVisible || settings.WeatherVisible)
            throw new InvalidOperationException("Preferenza del widget da 1.4.0 ignorata.");
        settings.ShowClockOnPhotos = true;
        if (!settings.ClockVisible || settings.WeatherVisible)
            throw new InvalidOperationException("Impossibile mostrare soltanto l’orario.");
        settings.ShowClockOnPhotos = false;
        settings.ShowWeatherOnPhotos = true;
        if (settings.ClockVisible || !settings.WeatherVisible)
            throw new InvalidOperationException("Impossibile mostrare soltanto il meteo.");

        const string testToken = "header.payload.signature";
        settings.WeatherTokenProtected = WeatherSource.ProtectToken(settings.DashboardUri!, testToken);
        var source = WeatherSource.From(settings) ?? throw new InvalidOperationException("Sorgente meteo mancante.");
        if (source.Endpoint.AbsoluteUri != "http://homeassistant.local:8123/api/states/weather.casa" ||
            source.ReadToken() != testToken || settings.WeatherTokenProtected.Contains(testToken))
            throw new InvalidOperationException("Endpoint meteo o protezione del token errati.");
        try
        {
            _ = (source with { Origin = "http://other.local:8123" }).ReadToken();
            throw new InvalidOperationException("Token decifrabile per un altro indirizzo.");
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
        }

        settings.WeatherEntity = "";
        if (WeatherSource.From(settings)?.Endpoint.AbsolutePath != "/api/states")
            throw new InvalidOperationException("Individuazione automatica delle entità meteo disabilitata.");

        var discovery = WeatherReading.Discover("""
            [{"entity_id":"switch.luce","state":"off"},
             {"entity_id":"weather.casa","state":"sunny","attributes":{"temperature":14,"temperature_unit":"°C"}}]
            """);
        if (discovery.Reading?.Temperature != 14 || WeatherReading.Discover("[]").Reading is not null ||
            !WeatherReading.Discover("""[{"entity_id":"weather.casa"},{"entity_id":"weather.milano"}]""")
                .Status.Contains("weather.milano", StringComparison.Ordinal))
            throw new InvalidOperationException("Individuazione automatica delle entità meteo errata.");

        settings.ShowWeatherOnPhotos = false;
        if (WeatherSource.From(settings) is not null)
            throw new InvalidOperationException("Richieste meteo abilitate anche con widget disattivato.");

        var weather = WeatherReading.Parse("""{"state":"partlycloudy","attributes":{"temperature":14.3,"temperature_unit":"°C"}}""");
        if (weather is null || weather.Temperature != 14.3 || weather.Unit != "°C" ||
            weather.Appearance.Description != "Parzialmente nuvoloso" ||
            WeatherReading.Parse("""{"state":"unavailable","attributes":{"temperature":14.3,"temperature_unit":"°C"}}""") is not null ||
            WeatherReading.Parse("""{"state":"sunny","attributes":{"temperature":"malformed","temperature_unit":"°C"}}""") is not null)
            throw new InvalidOperationException("Interpretazione della risposta meteo errata.");
    }

    private static async Task CheckSpotifyCallback()
    {
        var callback = new Uri("http://127.0.0.1:55431/callback");
        using var server = new SpotifyAPI.Web.Auth.EmbedIOAuthServer(callback, callback.Port);
        var received = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.AuthorizationCodeReceived += (_, response) =>
        {
            received.TrySetResult(response.State == "test" && response.Code == "example");
            return Task.CompletedTask;
        };
        await server.Start();
        try
        {
            using var http = new HttpClient(new HttpClientHandler { UseProxy = false });
            using var result = await http.GetAsync(callback + "?state=test&code=example");
            result.EnsureSuccessStatusCode();
            // The embedded browser page forwards the query to the library via POST.
            using var response = await http.PostAsync("http://127.0.0.1:55431/?request_type=code&state=test&code=example", new StringContent(""));
            response.EnsureSuccessStatusCode();
            if (!await received.Task.WaitAsync(TimeSpan.FromSeconds(4)))
                throw new InvalidOperationException("Callback Spotify");
            Console.WriteLine("OK: callback Spotify locale simulata.");
        }
        finally { await server.Stop(); }
    }

    private static void CheckRecoveryAndClock()
    {
        try
        {
            _ = new SpotifyAPI.Web.PKCETokenRefreshRequest("test", null!);
        }
        catch (ArgumentException e) { Console.WriteLine($"Spotify senza rinnovo: {e.GetType().Name} ({e.ParamName})"); }
        var result = new SpotifyAPI.Web.PKCETokenResponse();
        string key = "test-a";
        foreach (var value in new string?[] { null, "", "test-b", null })
        {
            result.RefreshToken = value!;
            key = MainWindow.KeepRefresh(result,key);
            _ = new SpotifyAPI.Web.PKCETokenRefreshRequest("test", result.RefreshToken);
        }
        if (key != "test-b" || result.RefreshToken != key) throw new Exception("Rinnovo Spotify");
        var label = new System.Windows.Controls.TextBlock { Text="14:04", Width=320, Height=144, FontSize=90,
            FontWeight=System.Windows.FontWeights.Light };
        label.Measure(new(320,144));
        label.Arrange(new(0,0,320,144));
        label.UpdateLayout();
        var mask = OverlayContrast.Ink(label,320,144);
        if (!mask.Any(x=>x!=0)) throw new Exception("Maschera orologio vuota");
        var bytes = new byte[mask.Length];
        foreach (bool darkInk in new[]{true,false})
        {
            for(int i=0;i<bytes.Length;i+=4)
            {
                byte shade = (mask[i+3]>0) == darkInk ? (byte)0 : (byte)255;
                bytes[i]=bytes[i+1]=bytes[i+2]=shade;
                bytes[i+3]=255;
            }
            var image = System.Windows.Media.Imaging.BitmapSource.Create(320,144,96,96,
                System.Windows.Media.PixelFormats.Pbgra32,null,bytes,1280);
            if (OverlayContrast.UseBlack(image,new(320,144),new(0,0,320,144),true,label) == darkInk)
                throw new Exception("Sfondo sotto i tratti");
        }
        Console.WriteLine("OK: rinnovi Spotify consecutivi, contrasto sotto le cifre 14:04.");
    }

    private static void CheckContrast()
    {
        var data = new byte[100 * 100 * 4];
        Array.Fill(data, (byte)255, 0, data.Length / 2);
        var photo = System.Windows.Media.Imaging.BitmapSource.Create(100, 100, 96, 96,
            System.Windows.Media.PixelFormats.Pbgra32, null, data, 400);
        if (!OverlayContrast.UseBlack(photo, new(100,100), new(0,0,60,30), true) ||
            OverlayContrast.UseBlack(photo, new(100,100), new(0,60,60,30), true) ||
            OverlayContrast.UseBlack(photo, new(200,100), new(0,0,40,30), false) ||
            !OverlayContrast.UseBlack(photo, new(200,100), new(0,0,40,30), true))
            throw new InvalidOperationException("Contrasto errato");
        Console.WriteLine("OK: contrasto locale, ritaglio e bande nere.");
    }

    private static void CheckImage(int width, int height, ushort orientation, string extension,
        bool expectLandscape, double threshold = 1)
    {
        using var data = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"{width}x{height}-{orientation}{extension}"));
        var result = PhotoDecoder.Decode(data, threshold, 2736, 1824, false, CancellationToken.None);
        bool visible = result.Bitmap is not null;
        if (visible != expectLandscape || visible &&
            (threshold != 0 && result.Bitmap!.PixelWidth <= result.Bitmap.PixelHeight || !result.Bitmap!.IsFrozen))
            throw new InvalidOperationException($"Filtro errato per {extension} {width}x{height} EXIF {orientation}.");
    }

    private static void CheckAdaptiveBrightness()
    {
        int dark = DisplayBrightness.AdaptiveTarget(0, null);
        int room = DisplayBrightness.AdaptiveTarget(150, null);
        int bright = DisplayBrightness.AdaptiveTarget(2000, null);
        if (dark != 8 || bright != 95 || dark >= room || room >= bright ||
            DisplayBrightness.AdaptiveTarget(2000, dark) != dark + 12 ||
            DisplayBrightness.AdaptiveTarget(0, dark + 2) != dark + 2 ||
            DisplayBrightness.AdaptiveTarget(10000, null) != bright)
            throw new InvalidOperationException("Curva della luminosità adattiva non valida.");
        if (new FrameSettings().BrightnessMode != DisplayBrightnessMode.Windows)
            throw new InvalidOperationException("Le impostazioni esistenti devono lasciare la luminosità a Windows.");
        Console.WriteLine("OK: luminosità adattiva, transizioni graduali, isteresi e impostazioni predefinite.");
    }

    private static void CheckInstallationFolders()
    {
        var root = Directory.CreateTempSubdirectory("sf-check-");
        try
        {
            var version = UpdateService.CurrentVersion;
            var folder = root.CreateSubdirectory($"{version}-{Guid.NewGuid():N}");
            foreach (var name in new[] { "SurfaceFrame.exe", "SurfaceFrame.dll" })
                File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(folder.FullName, name));
            File.WriteAllText(Path.Combine(folder.FullName,"coreclr.dll"), "");
            if (InstallationMaintenance.InstalledVersion(folder) != version || !InstallationMaintenance.SafeTree(folder))
                throw new Exception("Installazione non riconosciuta");
            File.WriteAllText(Path.Combine(folder.FullName, "settings.json"), "{}");
            if (InstallationMaintenance.SafeTree(folder)) throw new Exception("Profilo non protetto");
            folder.MoveTo(Path.Combine(root.FullName, "1.0.0"));
            if (InstallationMaintenance.InstalledVersion(folder) != null) throw new Exception("Versione discordante");
            folder.MoveTo(Path.Combine(root.FullName, version.ToString()));
            if (InstallationMaintenance.InstalledVersion(folder) != version) throw new Exception("Cartella semplice");
            Console.WriteLine("OK: versioni con e senza GUID, versione discordante e dati personali.");
        }
        finally { root.Delete(true); }
    }

    private static void CheckUpdates()
    {
        if (!UpdateService.IsExpectedRepository("1469291609\r\n") ||
            UpdateService.IsExpectedRepository("") || UpdateService.IsExpectedRepository("1469291609\n42") ||
            UpdateService.TryVersion("v1.0.3", out _) || UpdateService.TryVersion("1.0.3.0", out _))
            throw new InvalidOperationException("Identità del repository o versione non validata.");
        Console.WriteLine("OK: identità del repository e formato della versione degli aggiornamenti.");
    }
}
