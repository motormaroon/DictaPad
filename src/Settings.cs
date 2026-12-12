using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

internal enum StartupMode { Off, ShowKeypad, ShowIcon, TrayOnly }

// DictaPad's preferences. An installed copy keeps them in HKCU\Software\DictaPad; the portable copy
// (no uninstaller beside the exe) keeps them in DictaPad.settings.json next to the exe, so they
// travel with the folder.
internal sealed class AppSettings
{
    internal const string FileName = "DictaPad.settings.json";
    private const string RegistryPath = @"Software\DictaPad";
    internal static readonly int[] TuckChoices = { 5, 10, 15, 30, 60, 0 }; // minutes; 0 = never

    internal int Size = 1;                  // index into Keypad.KeyHeights: Small, Medium, Large
    internal int Layout;                    // index into KeyLayout.All: two rows, three rows
    internal int Theme = global::Theme.DarkChoice;
    internal int TuckMinutes = 10;
    internal bool HideForScreenshots = true;
    internal bool FoldOpen;
    internal bool HasPosition;
    internal int X, Y;                      // top-left of the full keypad

    internal static string ExeFolder { get { return Path.GetDirectoryName(Application.ExecutablePath); } }

    internal static bool IsPortable
    {
        get { return !File.Exists(Path.Combine(ExeFolder, "unins000.exe")); }
    }

    internal Dictionary<string, object> ToDictionary()
    {
        var values = new Dictionary<string, object>();
        values["Size"] = Size;
        values["Layout"] = Layout;
        values["Theme"] = Theme;
        values["TuckMinutes"] = TuckMinutes;
        values["HideForScreenshots"] = HideForScreenshots ? 1 : 0;
        values["FoldOpen"] = FoldOpen ? 1 : 0;
        if (HasPosition)
        {
            values["X"] = X;
            values["Y"] = Y;
        }
        return values;
    }

    // Reads what it can; anything missing or out of range keeps its default.
    internal static AppSettings FromDictionary(IDictionary<string, object> values)
    {
        var s = new AppSettings();
        int n;
        if (TryInt(values, "Size", out n) && n >= 0 && n <= 2) s.Size = n;
        if (TryInt(values, "Layout", out n) && n >= 0 && n < KeyLayout.All.Length) s.Layout = n;
        if (TryInt(values, "Theme", out n) && n >= 0 && n <= 2) s.Theme = n;
        if (TryInt(values, "TuckMinutes", out n) && Array.IndexOf(TuckChoices, n) >= 0) s.TuckMinutes = n;
        if (TryInt(values, "HideForScreenshots", out n)) s.HideForScreenshots = n != 0;
        if (TryInt(values, "FoldOpen", out n)) s.FoldOpen = n != 0;
        int x, y;
        if (TryInt(values, "X", out x) && TryInt(values, "Y", out y))
        {
            s.HasPosition = true;
            s.X = x;
            s.Y = y;
        }
        return s;
    }

    private static bool TryInt(IDictionary<string, object> values, string name, out int value)
    {
        value = 0;
        object raw;
        if (!values.TryGetValue(name, out raw) || raw == null)
            return false;
        try
        {
            value = Convert.ToInt32(raw);
            return true;
        }
        catch (Exception) { return false; }
    }

    internal static AppSettings Load()
    {
        try
        {
            return IsPortable ? LoadFile() : LoadRegistry();
        }
        catch (Exception ex)
        {
            Log.Write("Could not read settings, using defaults: " + ex.Message);
            return new AppSettings();
        }
    }

    internal void Save()
    {
        try
        {
            if (IsPortable)
                SaveFile();
            else
                SaveRegistry();
        }
        catch (Exception ex)
        {
            Log.Write("Could not save settings: " + ex.Message);
        }
    }

    private static AppSettings LoadFile()
    {
        string path = Path.Combine(ExeFolder, FileName);
        if (!File.Exists(path))
            return new AppSettings();
        var values = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
        return values == null ? new AppSettings() : FromDictionary(values);
    }

    // Written to a temporary file first, so a crash mid-write never leaves a half file behind.
    private void SaveFile()
    {
        string path = Path.Combine(ExeFolder, FileName);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temp, new JavaScriptSerializer().Serialize(ToDictionary()));
        if (File.Exists(path))
            File.Replace(temp, path, null);
        else
            File.Move(temp, path);
    }

    private static AppSettings LoadRegistry()
    {
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RegistryPath))
        {
            if (key == null)
                return new AppSettings();
            var values = new Dictionary<string, object>();
            foreach (string name in key.GetValueNames())
                values[name] = key.GetValue(name);
            return FromDictionary(values);
        }
    }

    private void SaveRegistry()
    {
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RegistryPath))
        {
            if (!HasPosition)
            {
                key.DeleteValue("X", false);
                key.DeleteValue("Y", false);
            }
            foreach (KeyValuePair<string, object> pair in ToDictionary())
                key.SetValue(pair.Key, (int)pair.Value, RegistryValueKind.DWord);
        }
    }
}

// Start with Windows: the HKCU Run value "DictaPad", pointing at this exe with a switch for the mode.
internal static class AutoStart
{
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DictaPad";

    internal static readonly string[] Switches = { null, "--startup-visible", "--startup-minimized", "--startup" };
    internal static readonly string[] Names = { "Off", "Show keypad", "Show minimized icon", "Keep hidden in tray" };

    // The mode the Run value starts this copy in; Off when it is missing or points at another copy.
    internal static StartupMode Current()
    {
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunPath))
        {
            string value = key == null ? null : key.GetValue(ValueName) as string;
            if (string.IsNullOrEmpty(value) || value.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) < 0)
                return StartupMode.Off;
            // Longest switch first: "--startup" is part of the others.
            for (int mode = Switches.Length - 1; mode >= 1; mode--)
                if (Switches[mode] != "--startup" && value.EndsWith(Switches[mode], StringComparison.OrdinalIgnoreCase))
                    return (StartupMode)mode;
            return value.EndsWith("--startup", StringComparison.OrdinalIgnoreCase) ? StartupMode.TrayOnly : StartupMode.ShowKeypad;
        }
    }

    internal static void Set(StartupMode mode)
    {
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunPath))
        {
            if (mode == StartupMode.Off)
                key.DeleteValue(ValueName, false);
            else
                key.SetValue(ValueName, "\"" + Application.ExecutablePath + "\" " + Switches[(int)mode]);
        }
    }

    // The mode a command line asks for, or null for a plain start.
    internal static StartupMode? FromArgs(string[] args)
    {
        for (int mode = 1; mode < Switches.Length; mode++)
            if (Array.IndexOf(args, Switches[mode]) >= 0)
                return (StartupMode)mode;
        return null;
    }
}

// A small log next to the settings, for diagnosing problems: %LocalAppData%\DictaPad\DictaPad.log,
// or next to the exe for the portable copy. Kept under 256 KB.
internal static class Log
{
    private static string path;

    internal static string Path
    {
        get
        {
            if (path == null)
            {
                string folder = AppSettings.IsPortable
                    ? AppSettings.ExeFolder
                    : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DictaPad");
                path = System.IO.Path.Combine(folder, "DictaPad.log");
            }
            return path;
        }
    }

    internal static void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            var info = new FileInfo(Path);
            if (info.Exists && info.Length > 256 * 1024)
                info.Delete();
            File.AppendAllText(Path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine);
        }
        catch (Exception) { }
    }
}
