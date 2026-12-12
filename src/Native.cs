using System;
using System.Runtime.InteropServices;

// Windows functions DictaPad calls directly.
internal static class Native
{
    private static readonly IntPtr PerMonitorAwareV2 = new IntPtr(-4); // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2

    [DllImport("user32.dll")]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr context);

    [DllImport("user32.dll")]
    internal static extern bool DestroyIcon(IntPtr icon);

    // Sharp drawing on every monitor, at each monitor's own scaling (Windows 10 1703 or later).
    internal static void UsePerMonitorDpi()
    {
        try { SetProcessDpiAwarenessContext(PerMonitorAwareV2); }
        catch (EntryPointNotFoundException) { } // Older Windows: stays at system DPI.
    }
}
