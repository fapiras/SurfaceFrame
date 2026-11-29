using System.Globalization;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace SurfaceFrame;

internal sealed class DisplaySchedule(LocalStorage storage) : IDisposable
{
    private const uint Continuous = 0x80000000;
    private const uint SystemRequired = 0x00000001;
    private const uint SystemCommand = 0x0112;
    private const int MonitorPower = 0xF170;
    private const int PowerOff = 2;
    private readonly string stampPath = Path.Combine(storage.Root, "display-off-date.txt");
    private DateOnly? lastOff;
    private bool stampLoaded;
    private bool keepingAwake;
    private long lastCheck;

    internal void Tick(FrameSettings settings, IntPtr windowHandle)
    {
        if (System.Diagnostics.Stopwatch.GetElapsedTime(lastCheck) < TimeSpan.FromSeconds(1))
            return;
        lastCheck = System.Diagnostics.Stopwatch.GetTimestamp();
        SetKeepAwake(settings.DisplayOffEnabled &&
            Forms.SystemInformation.PowerStatus.PowerLineStatus == Forms.PowerLineStatus.Online);
        if (!settings.DisplayOffEnabled || windowHandle == IntPtr.Zero)
            return;
        if (!stampLoaded)
        {
            lastOff = ReadLastOff();
            stampLoaded = true;
        }

        DateTime now = DateTime.Now;
        if (!IsDue(now, settings.DisplayOffTime, lastOff))
            return;

        lastOff = DateOnly.FromDateTime(now);
        if (!PostMessage(windowHandle, SystemCommand, MonitorPower, PowerOff))
        {
            storage.Log("Windows non ha accettato lo spegnimento programmato del display.");
            return;
        }

        try
        {
            Directory.CreateDirectory(storage.Root);
            File.WriteAllText(stampPath, lastOff.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            storage.Log("Salvataggio spegnimento programmato del display", error);
        }
    }

    internal static bool IsDue(DateTime now, TimeOnly scheduledTime, DateOnly? lastOff)
    {
        var today = DateOnly.FromDateTime(now);
        TimeSpan elapsed = now - today.ToDateTime(scheduledTime);
        return lastOff != today && elapsed >= TimeSpan.Zero && elapsed < TimeSpan.FromMinutes(2);
    }

    private DateOnly? ReadLastOff()
    {
        try
        {
            return File.Exists(stampPath) && DateOnly.TryParseExact(File.ReadAllText(stampPath),
                "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            storage.Log("Lettura spegnimento programmato del display", error);
            return null;
        }
    }

    private void SetKeepAwake(bool required)
    {
        if (keepingAwake != required && SetThreadExecutionState(Continuous | (required ? SystemRequired : 0)) != 0)
            keepingAwake = required;
    }

    public void Dispose() => SetKeepAwake(false);

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr handle, uint message, nint wParam, nint lParam);
}
