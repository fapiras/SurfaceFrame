using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace SurfaceFrame;

internal sealed class DisplaySchedule : IDisposable
{
    private const uint Continuous = 0x80000000;
    private const uint SystemRequired = 0x00000001;
    private const uint DisplayRequired = 0x00000002;
    private bool keepingAwake;
    private long lastCheck;

    internal void Tick(bool enabled)
    {
        if (System.Diagnostics.Stopwatch.GetElapsedTime(lastCheck) < TimeSpan.FromSeconds(1))
            return;
        lastCheck = System.Diagnostics.Stopwatch.GetTimestamp();
        SetKeepAwake(enabled && Forms.SystemInformation.PowerStatus.PowerLineStatus == Forms.PowerLineStatus.Online);
    }

    private void SetKeepAwake(bool required)
    {
        uint flags = Continuous | (required ? SystemRequired | DisplayRequired : 0);
        if (keepingAwake != required && SetThreadExecutionState(flags) != 0)
            keepingAwake = required;
    }

    public void Dispose() => SetKeepAwake(false);

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);
}
