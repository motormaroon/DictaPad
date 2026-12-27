using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// All calls run on the keypad thread, which owns the Windows execution state.
internal sealed class AwakeMode
{
    private const uint Continuous = 0x80000000, SystemRequired = 1;
    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    internal bool Enabled { get; private set; }
    internal bool Active { get; private set; }
    internal bool Failed { get; private set; }

    internal void Refresh(bool enabled)
    {
        Apply(enabled, SystemInformation.PowerStatus.PowerLineStatus,
            delegate(bool on) { return SetThreadExecutionState(on ? Continuous | SystemRequired : Continuous) != 0; });
    }

    internal void Apply(bool enabled, PowerLineStatus power, Func<bool, bool> request)
    {
        Enabled = enabled;
        bool target = enabled && power == PowerLineStatus.Online;
        Failed = target != Active && !request(target);
        if (!Failed) Active = target;
    }
}
