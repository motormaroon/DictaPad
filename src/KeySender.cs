using System;
using System.Collections.Generic;

[Flags]
internal enum Mods { None = 0, Ctrl = 1, Shift = 2, Alt = 4 }

// Everything that presses keys. Each call goes out as one SendInput list, so no other input can
// land between a modifier going down and coming up. Keys held down (the 🎤 key) are remembered,
// and ReleaseAll lets them go: it is called on every way out, so Ctrl is never left stuck.
internal static class KeySender
{
    internal const ushort VkBackspace = 0x08, VkEnter = 0x0D, VkSpace = 0x20, VkDelete = 0x2E,
        VkPrintScreen = 0x2C, VkZero = 0x30, VkY = 0x59, VkZ = 0x5A, VkAdd = 0x6B, VkSubtract = 0x6D;
    private const ushort VkShift = 0x10, VkControl = 0x11, VkAlt = 0x12;

    private static readonly List<ushort> held = new List<ushort>();

    internal static bool IsHolding { get { return held.Count > 0; } }

    internal static bool Tap(Mods mods, ushort vk)
    {
        return Native.Send(BuildTap(mods, vk));
    }

    internal static bool Type(string text)
    {
        return Native.Send(BuildText(text));
    }

    // Presses and keeps holding (modifiers first), until ReleaseAll.
    internal static bool Press(Mods mods, ushort vk)
    {
        ReleaseAll();
        var keys = new List<ushort>(ModifierKeys(mods));
        keys.Add(vk);
        var inputs = new List<Native.Input>();
        foreach (ushort key in keys)
            inputs.Add(Native.VirtualKey(key, false));
        held.AddRange(keys);
        bool sent = Native.Send(inputs.ToArray());
        if (!sent)
            ReleaseAll();
        return sent;
    }

    // Lets go of held keys, last pressed first.
    internal static void ReleaseAll()
    {
        if (held.Count == 0)
            return;
        var inputs = new List<Native.Input>();
        for (int i = held.Count - 1; i >= 0; i--)
            inputs.Add(Native.VirtualKey(held[i], true));
        held.Clear();
        Native.Send(inputs.ToArray());
    }

    internal static Native.Input[] BuildTap(Mods mods, ushort vk)
    {
        ushort[] modifiers = ModifierKeys(mods);
        var inputs = new List<Native.Input>();
        foreach (ushort key in modifiers)
            inputs.Add(Native.VirtualKey(key, false));
        inputs.Add(Native.VirtualKey(vk, false));
        inputs.Add(Native.VirtualKey(vk, true));
        for (int i = modifiers.Length - 1; i >= 0; i--)
            inputs.Add(Native.VirtualKey(modifiers[i], true));
        return inputs.ToArray();
    }

    // Characters go as Unicode, not as keys, so they come out right on any keyboard layout.
    internal static Native.Input[] BuildText(string text)
    {
        var inputs = new List<Native.Input>();
        foreach (char c in text)
        {
            inputs.Add(Native.Character(c, false));
            inputs.Add(Native.Character(c, true));
        }
        return inputs.ToArray();
    }

    private static ushort[] ModifierKeys(Mods mods)
    {
        var keys = new List<ushort>();
        if ((mods & Mods.Ctrl) != 0) keys.Add(VkControl);
        if ((mods & Mods.Shift) != 0) keys.Add(VkShift);
        if ((mods & Mods.Alt) != 0) keys.Add(VkAlt);
        return keys.ToArray();
    }
}
