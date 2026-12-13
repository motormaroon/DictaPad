using System;
using System.Runtime.InteropServices;
using System.Text;

// Windows functions DictaPad calls directly.
internal static class Native
{
    // ---- DPI ----

    private static readonly IntPtr PerMonitorAwareV2 = new IntPtr(-4); // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2

    [DllImport("user32.dll")]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr context);

    [DllImport("user32.dll")]
    internal static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll")]
    internal static extern uint GetDpiForSystem();

    // Sharp drawing on every monitor, at each monitor's own scaling (Windows 10 1703 or later).
    internal static void UsePerMonitorDpi()
    {
        try { SetProcessDpiAwarenessContext(PerMonitorAwareV2); }
        catch (EntryPointNotFoundException) { } // Older Windows: stays at system DPI.
    }

    internal static int WindowDpi(IntPtr window)
    {
        try
        {
            uint dpi = window != IntPtr.Zero ? GetDpiForWindow(window) : GetDpiForSystem();
            return dpi == 0 ? 96 : (int)dpi;
        }
        catch (EntryPointNotFoundException) { return 96; }
    }

    // ---- Windows ----

    [DllImport("user32.dll")]
    internal static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll")]
    internal static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    internal static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern IntPtr FindWindow(string className, string title);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    // Dark title bars for dialogs (attribute 20 on current Windows, 19 on early Windows 10 builds).
    internal static void UseDarkTitleBar(IntPtr window, bool dark)
    {
        int value = dark ? 1 : 0;
        try
        {
            if (DwmSetWindowAttribute(window, 20, ref value, sizeof(int)) != 0)
                DwmSetWindowAttribute(window, 19, ref value, sizeof(int));
        }
        catch (DllNotFoundException) { }
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    // Makes Windows redraw a window's frame, e.g. after its title bar changed between dark and light.
    internal static void RedrawFrame(IntPtr window)
    {
        const uint NoSize = 0x1, NoMove = 0x2, NoZOrder = 0x4, NoActivate = 0x10, FrameChanged = 0x20;
        SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0, NoSize | NoMove | NoZOrder | NoActivate | FrameChanged);
    }

    // ---- Elevation ----
    // Windows does not let a normal app send keys to a window that runs as administrator.

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(IntPtr token, int type, out int value, int length, out int returned);

    private const uint QueryLimitedInformation = 0x1000; // PROCESS_QUERY_LIMITED_INFORMATION
    private const uint TokenQuery = 0x0008;
    private const int TokenElevation = 20;

    private static bool? selfElevated;

    // True when the window in front runs as administrator and DictaPad does not, so keys can't reach it.
    // Unknown counts as reachable: better to try than to refuse wrongly.
    internal static bool ForegroundIsOutOfReach()
    {
        if (!selfElevated.HasValue)
            selfElevated = IsElevated(GetCurrentProcess()) ?? false;
        if (selfElevated.Value)
            return false;

        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero)
            return false;
        uint processId;
        GetWindowThreadProcessId(window, out processId);
        if (processId == 0)
            return false;
        IntPtr process = OpenProcess(QueryLimitedInformation, false, processId);
        if (process == IntPtr.Zero)
            return false;
        try { return IsElevated(process) ?? false; }
        finally { CloseHandle(process); }
    }

    private static bool? IsElevated(IntPtr process)
    {
        IntPtr token;
        if (!OpenProcessToken(process, TokenQuery, out token))
            return null;
        try
        {
            int elevated, returned;
            if (!GetTokenInformation(token, TokenElevation, out elevated, sizeof(int), out returned))
                return null;
            return elevated != 0;
        }
        finally { CloseHandle(token); }
    }

    // ---- Keyboard input ----

    [StructLayout(LayoutKind.Sequential)]
    internal struct MouseInput { public int Dx, Dy; public uint Data, Flags, Time; public IntPtr Extra; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct KeyboardInput { public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; }

    // The mouse member is never used; it makes the union, and so Input, the size Windows expects.
    [StructLayout(LayoutKind.Explicit)]
    internal struct InputUnion { [FieldOffset(0)] public MouseInput Mouse; [FieldOffset(0)] public KeyboardInput Keyboard; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Input { public uint Type; public InputUnion U; }

    internal const uint KeyUpFlag = 0x0002;
    internal const uint UnicodeFlag = 0x0004;
    internal const uint ExtendedFlag = 0x0001;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint code, uint mapType);

    internal static Input VirtualKey(ushort vk, bool up)
    {
        var input = new Input { Type = 1 }; // INPUT_KEYBOARD
        input.U.Keyboard.Vk = vk;
        input.U.Keyboard.Scan = (ushort)MapVirtualKey(vk, 0); // MAPVK_VK_TO_VSC
        input.U.Keyboard.Flags = (up ? KeyUpFlag : 0) | (IsExtended(vk) ? ExtendedFlag : 0);
        return input;
    }

    internal static Input Character(char c, bool up)
    {
        var input = new Input { Type = 1 };
        input.U.Keyboard.Scan = c;
        input.U.Keyboard.Flags = UnicodeFlag | (up ? KeyUpFlag : 0);
        return input;
    }

    // Keys that sit in the extended block of a real keyboard: without the flag, Delete arrives as the
    // numpad's Del in apps that read scan codes.
    private static bool IsExtended(ushort vk)
    {
        return vk == 0x2E   // Delete
            || vk == 0x2C   // Print Screen
            || vk == 0x2D   // Insert
            || (vk >= 0x21 && vk <= 0x28); // Page Up/Down, End, Home, arrows
    }

    internal static bool Send(Input[] inputs)
    {
        if (inputs.Length == 0)
            return true;
        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input))) == inputs.Length;
    }

    // ---- Theme ----

    internal static string ClassName(IntPtr window)
    {
        var name = new StringBuilder(256);
        GetClassName(window, name, name.Capacity);
        return name.ToString();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int max);
}
