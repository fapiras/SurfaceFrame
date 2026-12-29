using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace SurfaceFrame;

public partial class MainWindow
{
    private CancellationTokenSource? bridgeStop;
    private (string Origin,string Protected)? activeBridge;
    private bool remoteBlack;
    private string? commandError;
    internal string RemoteStatus { get; private set; } = "Controllo remoto disattivato.";
    private readonly MachineStats machine = new();

    private void ConfigureBridge()
    {
        var address = settings.DashboardUri;
        var origin = address?.GetLeftPart(UriPartial.Authority);
        var secret = settings.WeatherTokenProtected;
        if (settings.RemoteControl && activeBridge == (origin,secret) && activeBridge != null) return;
        bridgeStop?.Cancel();
        activeBridge = null;
        remoteBlack = false;
        RemoteStatus = settings.RemoteControl ? "Inserisci URL e token di Home Assistant." : "Controllo remoto disattivato.";
        if (!settings.RemoteControl || address == null || origin == null || string.IsNullOrEmpty(secret)) return;
        activeBridge = (origin,secret);
        bridgeStop = new();
        var ct = bridgeStop.Token;
        var bridge = new FrameBridge(
            () => Dispatcher.Invoke(() => { ct.ThrowIfCancellationRequested(); return RemoteSnapshot(); }),
            message => Dispatcher.Invoke(() => { if (!ct.IsCancellationRequested && !closed) ApplyCommand(message); }),
            message => Dispatcher.InvokeAsync(() => { if (!ct.IsCancellationRequested) RemoteStatus = message; }));
        _ = Task.Run(() => bridge.RunAsync(FrameBridge.Endpoint(address), () => WeatherSource.ReadToken(origin,secret),ct),ct);
    }

    private BitmapSource? lastCover, frozenCover;
    internal BridgeSnapshot RemoteSnapshot()
    {
        bool track = settings.ShowSpotifyPlayer && (playing || DateTime.UtcNow<pausedUntil);
        var cover = track ? SpotifyCover.Source as BitmapSource : null;
        if (cover != lastCover || frozenCover == null)
        {
            lastCover = cover;
            frozenCover = null;
            if (cover != null && !cover.IsDownloading && cover.CanFreeze)
            {
                frozenCover = cover.CloneCurrentValue();
                frozenCover.Freeze();
            }
        }
        var stats = machine.Sample();
        static string Limit(string? text) => text == null ? "" : text.Length > 240 ? text[..240] : text;
        var items = new[] { current, partner }.OfType<PhotoItem>().ToArray();
        var data = new {
            photo_name = Limit(string.Join(" · ",items.Select(p => p.Name))),
            photo_date = string.Join(" · ",items.Select(p => (p.TakenAt ?? p.PhotoDate)?.ToString("dd/MM/yyyy")).Distinct()),
            photo_location = settings.ShowPlace ? Limit(string.Join(" · ",items.Where(p=> !string.IsNullOrWhiteSpace(p.Place)).Select(p=>NearbyCity.Label(p.Place!)).Distinct())) : "",
            paused, shuffle=settings.Shuffle, smart_pairs=settings.SmartPairs, anniversary=settings.Anniversary,
            only_stars=settings.OnlyStars, has_partner=partner != null, favorite=current!=null && settings.Stars.Contains(current.Key),
            favorite_right=partner!=null && settings.Stars.Contains(partner.Key),
            clock_visible=settings.ClockVisible, weather_visible=settings.WeatherVisible, show_place=settings.ShowPlace,
            show_spotify_player=settings.ShowSpotifyPlayer, black_screen=NightBlack.Visibility==Visibility.Visible,
            display_off_enabled=settings.DisplayOffEnabled, display_off_time=settings.DisplayOffTime.ToString("HH:mm",CultureInfo.InvariantCulture),
            display_on_time=settings.DisplayOnTime.ToString("HH:mm",CultureInfo.InvariantCulture),
            brightness=settings.ManualBrightness, brightness_mode=settings.BrightnessMode.ToString().ToLowerInvariant(),
            slide_seconds=settings.SlideSeconds, mode=mode.ToString().ToLowerInvariant(), catalog_count=playback.CatalogCount,
            onedrive_status=Limit(OneDriveStatus), spotify_status=Limit(SpotifyStatus),
            spotify_title=track ? Limit(SpotifyTitle.Text) : "",
            spotify_artist=track ? Limit(SpotifyDetails.Text) : "",
            spotify_playing=track && playing, spotify_shuffle=shuffleOn, spotify_repeat=repeatAll,
            app_ram_mb=stats.App, system_ram_free_mb=stats.Free, system_ram_total_mb=stats.Total,
            cpu_percent=stats.Cpu, disk_free_gb=stats.Disk, battery_percent=stats.Battery, ac_power=stats.Power,
            uptime_seconds=stats.Uptime, version=UpdateService.CurrentVersion.ToString(),
            last_error=Limit(commandError ?? photoError ?? storage.StartupError)
        };
        return new(data,FrontPhoto.Source as BitmapSource,settings.ShowSpotifyPlayer ? frozenCover : null);
    }

    internal void ApplyCommand(JsonElement message)
    {
        try
        {
            commandError = null;
            if (settingsWindow != null) { commandError="Chiudi le impostazioni sul Surface."; return; }
            string? action = message.GetProperty("command").GetString();
            message.TryGetProperty("value",out var value);
            switch (action)
            {
                case "next": if (mode == Mode.Frame) Next_Click(this,new()); break;
                case "previous": if (mode == Mode.Frame) Previous_Click(this,new()); break;
                case "pause": SetPaused(value.GetBoolean()); break;
                case "refresh_catalog": RefreshSoon(); break;
                case "favorite":
                    if (current != null && settings.Stars.Contains(current.Key)!=value.GetBoolean()) MarkPhoto(current,false);
                    break;
                case "favorite_right": MarkPhoto(partner,false); break;
                case "exclude": MarkPhoto(current,true); break;
                case "exclude_right": MarkPhoto(partner,true); break;
                case "black_screen":
                    remoteBlack = value.GetBoolean();
                    nightOverridden = !remoteBlack;
                    if (remoteBlack && mode != Mode.Frame) ShowFrame();
                    UpdateNightMode();
                    break;
                case "mode":
                    if (value.GetString() is not ("frame" or "home")) throw new ArgumentException();
                    remoteBlack=false;
                    nightOverridden=true;
                    if (value.GetString()=="home") ShowHome(); else ShowFrame();
                    UpdateNightMode();
                    break;
                case "spotify_verify": _ = VerifySpotifyAsync(); break;
                case "spotify_play_pause": _ = SpotifyWorkAsync(playing ? "pause" : "play"); break;
                case "spotify_next": _ = SpotifyWorkAsync("next"); break;
                case "spotify_previous": _ = SpotifyWorkAsync("previous"); break;
                case "spotify_shuffle": if (value.GetBoolean()!=shuffleOn) _ = SpotifyWorkAsync("shuffle"); break;
                case "spotify_repeat": if (value.GetBoolean()!=repeatAll) _ = SpotifyWorkAsync("repeat"); break;
                default:
                    var changed = JsonSerializer.Deserialize<FrameSettings>(JsonSerializer.Serialize(settings))!;
                    SetRemoteOption(changed,action,value);
                    storage.Save(changed);
                    settings = changed;
                    if (action is "only_stars" or "smart_pairs" or "shuffle" or "anniversary")
                    {
                        CancelWork();
                        playback.Refilter(settings);
                        next = previousPhoto = forwardPhoto = null;
                        if (current != null && (!settings.Allows(current) || partner != null &&
                            (!settings.SmartPairs || !settings.Allows(partner)))) ClearPhotos();
                        preloadDue = DateTime.MinValue;
                        UpdateFrameStatus();
                    }
                    if (action is "brightness" or "brightness_mode")
                    {
                        brightnessRequested=true;
                        brightnessTarget=null;
                        nextBrightnessReading=DateTime.MinValue;
                    }
                    if (action=="slide_seconds") slideDue=DateTime.UtcNow.AddSeconds(settings.SlideSeconds);
                    if (action?.StartsWith("display_",StringComparison.Ordinal)==true) nightOverridden=false;
                    ConfigureWeather();
                    UpdatePhotoInfo();
                    UpdateClockWeather(DateTime.UtcNow);
                    UpdateNightMode();
                    break;
            }
        }
        catch (Exception error)
        {
            commandError="Comando non applicato · " + error.GetType().Name;
            storage.Log("Comando Home Assistant",error);
        }
    }

    internal static void SetRemoteOption(FrameSettings s,string? key,JsonElement val)
    {
        switch(key)
        {
            case "shuffle": s.Shuffle=val.GetBoolean(); break;
            case "smart_pairs": s.SmartPairs=val.GetBoolean(); break;
            case "anniversary": s.Anniversary=val.GetBoolean(); break;
            case "only_stars": s.OnlyStars=val.GetBoolean(); break;
            case "show_place": s.ShowPlace=val.GetBoolean(); break;
            case "clock_visible": s.ShowClockOnPhotos=val.GetBoolean(); break;
            case "weather_visible": s.ShowWeatherOnPhotos=val.GetBoolean(); break;
            case "show_spotify_player": s.ShowSpotifyPlayer=val.GetBoolean(); break;
            case "slide_seconds": s.SlideSeconds=val.GetInt32(); break;
            case "brightness": s.ManualBrightness=val.GetInt32(); s.BrightnessMode=DisplayBrightnessMode.Manual; break;
            case "brightness_mode": s.BrightnessMode=val.GetString() switch {
                "windows"=>DisplayBrightnessMode.Windows,"manual"=>DisplayBrightnessMode.Manual,
                "adaptive"=>DisplayBrightnessMode.Adaptive,_=>throw new ArgumentException() }; break;
            case "display_off_enabled": s.DisplayOffEnabled=val.GetBoolean(); break;
            case "display_off_time": s.DisplayOffTime=TimeOnly.ParseExact(val.GetString()!,"HH:mm",CultureInfo.InvariantCulture); break;
            case "display_on_time": s.DisplayOnTime=TimeOnly.ParseExact(val.GetString()!,"HH:mm",CultureInfo.InvariantCulture); break;
            default: throw new ArgumentException();
        }
        s.Validate();
    }
}

internal sealed class MachineStats
{
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    private long idle,total,lastSample;
    private readonly Stopwatch up = Stopwatch.StartNew();
    internal sealed record Reading(long App,long Free,long Total,double? Cpu,double? Disk,int? Battery,bool? Power,long Uptime);
    private Reading? cached;
    internal Reading Sample()
    {
        if (cached!=null && Environment.TickCount64-lastSample < 15000) return cached;
        lastSample = Environment.TickCount64;
        double? cpu = null, disk = null;
        if (GetSystemTimes(out var rest,out var kernel,out var user))
        {
            long delta = kernel+user-total;
            if (total!=0 && delta>0) cpu=Math.Round(100*Math.Clamp(1-(rest-idle)/(double)delta,0,1),1);
            total=kernel+user; idle=rest;
        }
        using var process=Process.GetCurrentProcess();
        var memory=new Microsoft.VisualBasic.Devices.ComputerInfo();
        var power=Forms.SystemInformation.PowerStatus;
        try { disk=Math.Round(new DriveInfo(Path.GetPathRoot(AppContext.BaseDirectory)!).AvailableFreeSpace/1e9,1); }
        catch (IOException) { }
        cached=new(process.WorkingSet64/1000000,(long)memory.AvailablePhysicalMemory/1000000,
            (long)memory.TotalPhysicalMemory/1000000,cpu,disk,
            power.BatteryLifePercent is >=0 and <=1 ? (int)Math.Round(power.BatteryLifePercent*100) : null,
            power.PowerLineStatus==Forms.PowerLineStatus.Unknown ? null : power.PowerLineStatus==Forms.PowerLineStatus.Online,
            (long)up.Elapsed.TotalSeconds);
        return cached;
    }
}
