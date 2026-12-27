using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using PowerLineStatus = System.Windows.Forms.PowerLineStatus;
using System.Text;
using System.Web.Script.Serialization;

// DictaPad.exe --self-test: checks that need no screen, keyboard or network. Writes the results to
// DictaPad.self-test.txt next to the exe and exits 0 when everything passed, 1 otherwise.
internal static class SelfTest
{
    private static readonly StringBuilder report = new StringBuilder();
    private static int passed, failed;

    internal static int Run()
    {
        report.Length = 0;
        passed = failed = 0;
        try
        {
            AwakeTransitions();
            KeysAreComplete();
            LayoutFillsTheGrid();
            ShortcutsLetGo();
            TextIsBalanced();
            ColoursHaveContrast();
            SettingsRoundTrip();
            ChecksumLinesParse();
            ReleaseJsonParses();
        }
        catch (Exception ex)
        {
            Fail("crashed: " + ex);
        }
        report.AppendLine();
        report.AppendLine((failed == 0 ? "PASS" : "FAIL") + ": " + passed + " passed, " + failed + " failed");
        File.WriteAllText(Path.Combine(AppSettings.ExeFolder, "DictaPad.self-test.txt"), report.ToString());
        return failed == 0 ? 0 : 1;
    }

    private static void Expect(bool condition, string what)
    {
        if (condition) { passed++; report.AppendLine("ok    " + what); }
        else Fail(what);
    }

    private static void Fail(string what)
    {
        failed++;
        report.AppendLine("FAIL  " + what);
    }

    private static IEnumerable<KeyDef> AllKeys()
    {
        foreach (KeyLayout layout in KeyLayout.All)
        {
            foreach (KeyDef key in layout.Main) yield return key;
            foreach (KeyDef key in layout.Fold) yield return key;
        }
    }

    private static void AwakeTransitions()
    {
        var mode = new AwakeMode();
        var requests = new List<bool>();
        Func<bool, bool> send = delegate(bool on) { requests.Add(on); return true; };
        mode.Apply(true, PowerLineStatus.Offline, send);
        Expect(mode.Enabled && !mode.Active && requests.Count == 0, "battery never starts an override");
        mode.Apply(true, PowerLineStatus.Online, send);
        mode.Apply(true, PowerLineStatus.Online, send);
        Expect(mode.Active && requests.Count == 1 && requests[0], "AC starts one request");
        mode.Apply(true, PowerLineStatus.Offline, send);
        Expect(!mode.Active && mode.Enabled && !requests[1], "unplug releases request");
        mode.Apply(true, PowerLineStatus.Online, send);
        Expect(mode.Active && requests[2], "plugging back in resumes");
        mode.Apply(true, PowerLineStatus.Unknown, send);
        Expect(!mode.Active && !requests[3], "unknown power releases request");
        mode.Apply(true, PowerLineStatus.Online, delegate { return false; });
        Expect(mode.Failed && !mode.Active, "failed request is not shown as active");
        mode.Apply(true, PowerLineStatus.Online, send);
        mode.Apply(false, PowerLineStatus.Online, delegate { return false; });
        Expect(mode.Failed && mode.Active, "failed release remains pending");
        mode.Apply(false, PowerLineStatus.Online, send);
        Expect(!mode.Enabled && !mode.Active && !mode.Failed && !requests[5], "disable retries release");
    }

    private static void KeysAreComplete()
    {
        foreach (KeyDef key in AllKeys())
        {
            bool ok = !string.IsNullOrEmpty(key.Label) && !string.IsNullOrEmpty(key.Name);
            switch (key.Kind)
            {
                case KeyKind.Text: ok &= !string.IsNullOrEmpty(key.Text); break;
                case KeyKind.Tap:
                case KeyKind.Repeat:
                case KeyKind.Hold:
                case KeyKind.Screenshot: ok &= key.Vk != 0; break;
            }
            Expect(ok, "key \"" + key.Name + "\" has a label and something to send");
        }
        int mics = 0;
        foreach (KeyDef key in AllKeys())
            if (key.IsMic) mics++;
        Expect(mics == KeyLayout.All.Length, "exactly one 🎤 key in each layout");
        foreach (KeyLayout layout in KeyLayout.All)
            Expect(layout.Main.Length + layout.Fold.Length == KeyLayout.TwoRows.Main.Length + KeyLayout.TwoRows.Fold.Length,
                layout.Name + " has every key");
    }

    // Every cell of the two main rows is covered exactly once; the fold-out row has no overlaps.
    private static void LayoutFillsTheGrid()
    {
        foreach (KeyLayout layout in KeyLayout.All)
            LayoutFillsTheGrid(layout);
    }

    private static void LayoutFillsTheGrid(KeyLayout layout)
    {
        foreach (bool open in new[] { false, true })
        {
            var occupied = new HashSet<int>();
            var names = new HashSet<string>();
            bool valid = true;
            foreach (KeyDef key in layout.VisibleKeys(open))
            {
                valid &= names.Add(key.Name);
                for (int row = key.Row; row < key.Row + key.RowSpan; row++)
                    for (int col = key.Column; col < key.Column + key.ColumnSpan; col++)
                        valid &= row < layout.MainRows + (open ? 1 : 0) && col < layout.Columns
                            && occupied.Add(row * layout.Columns + col);
            }
            foreach (KeyDef key in layout.Main) valid &= names.Contains(key.Name);
            foreach (KeyDef key in layout.Fold) valid &= names.Contains(key.Name) == open;
            Expect(valid && names.Contains(Keys.Awake.Name), layout.Name + " visible keys, fold open = " + open);
        }
        var main = new int[layout.MainRows, layout.Columns];
        bool inside = true;
        foreach (KeyDef key in layout.Main)
            for (int r = key.Row; r < key.Row + key.RowSpan; r++)
                for (int c = key.Column; c < key.Column + key.ColumnSpan; c++)
                {
                    if (r >= layout.MainRows || c >= layout.Columns) { inside = false; continue; }
                    main[r, c]++;
                }
        bool exact = true;
        foreach (int count in main)
            exact &= count == 1;
        Expect(inside, layout.Name + ": main keys stay inside the grid");
        Expect(exact, layout.Name + ": main rows covered exactly once, no gaps or overlaps");

        var fold = new int[layout.Columns];
        bool foldOk = true;
        foreach (KeyDef key in layout.Fold)
        {
            foldOk &= key.Row == 0 && key.RowSpan == 1 && key.Column + key.ColumnSpan <= layout.Columns;
            for (int c = key.Column; c < Math.Min(layout.Columns, key.Column + key.ColumnSpan); c++)
                fold[c]++;
        }
        foreach (int count in fold)
            foldOk &= count <= 1;
        Expect(foldOk, layout.Name + ": fold-out row is one row, inside the grid, without overlaps");
    }

    // Every key pressed by a shortcut comes back up, modifiers last, in the same input list.
    private static void ShortcutsLetGo()
    {
        foreach (KeyDef key in AllKeys())
        {
            if (key.Kind != KeyKind.Tap && key.Kind != KeyKind.Repeat && key.Kind != KeyKind.Screenshot)
                continue;
            Native.Input[] inputs = KeySender.BuildTap(key.Mods, key.Vk);
            Expect(Balanced(inputs) && inputs[inputs.Length / 2 - 1].U.Keyboard.Vk == key.Vk
                    && inputs[inputs.Length / 2].U.Keyboard.Vk == key.Vk,
                "\"" + key.Name + "\" releases every key it presses, main key innermost");
        }
    }

    private static void TextIsBalanced()
    {
        foreach (KeyDef key in AllKeys())
            if (key.Kind == KeyKind.Text)
                Expect(Balanced(KeySender.BuildText(key.Text)), "\"" + key.Name + "\" sends matching down and up");
    }

    private static bool Balanced(Native.Input[] inputs)
    {
        var down = new Stack<ushort>();
        foreach (Native.Input input in inputs)
        {
            ushort id = (input.U.Keyboard.Flags & Native.UnicodeFlag) != 0 ? input.U.Keyboard.Scan : input.U.Keyboard.Vk;
            if ((input.U.Keyboard.Flags & Native.KeyUpFlag) == 0)
                down.Push(id);
            else if (down.Count == 0 || down.Pop() != id)
                return false;
        }
        return down.Count == 0;
    }

    private static void ColoursHaveContrast()
    {
        foreach (Theme t in new[] { Theme.Dark, Theme.Light })
        {
            string name = t.IsDark ? "Dark" : "Light";
            Expect(Theme.Contrast(t.Text, t.Key) >= 7, name + ": key text 7:1");
            Expect(Theme.Contrast(t.HoverText, t.Hover) >= 7, name + ": hovered key text 7:1");
            Expect(Theme.Contrast(t.PressedText, t.Pressed) >= 7, name + ": pressed key text 7:1");
            Expect(Theme.Contrast(t.AccentText, t.Accent) >= 7, name + ": highlighted key text 7:1");
            Expect(Theme.Contrast(t.StripText, t.Back) >= 7, name + ": top strip marks 7:1");
            Expect(Theme.Contrast(t.Link, t.Key) >= 7, name + ": About link 7:1");
        }
    }

    private static void SettingsRoundTrip()
    {
        var original = new AppSettings
        {
            Size = 2, Layout = 1, Theme = Theme.SystemChoice, TuckMinutes = 30, HideForScreenshots = false,
            FoldOpen = true, HasPosition = true, X = -1200, Y = 340
        };
        var json = new JavaScriptSerializer();
        AppSettings copy = AppSettings.FromDictionary(
            json.Deserialize<Dictionary<string, object>>(json.Serialize(original.ToDictionary())));
        Expect(copy.Size == 2 && copy.Layout == 1 && copy.Theme == Theme.SystemChoice && copy.TuckMinutes == 30 && !copy.HideForScreenshots
            && copy.FoldOpen && copy.HasPosition && copy.X == -1200 && copy.Y == 340, "settings survive saving and loading");

        var bad = new Dictionary<string, object>();
        bad["Size"] = 9; bad["Layout"] = 5; bad["Theme"] = -1; bad["TuckMinutes"] = 7; bad["X"] = "nonsense";
        AppSettings defaults = AppSettings.FromDictionary(bad);
        Expect(defaults.Size == 1 && defaults.Layout == 0 && defaults.Theme == Theme.DarkChoice && defaults.TuckMinutes == 10 && !defaults.HasPosition,
            "out-of-range settings fall back to defaults");
    }

    private static void ChecksumLinesParse()
    {
        string hash = new string('a', 64);
        string sums = new string('b', 64) + "  DictaPad-0.1.0-portable.zip\r\n" + hash + "  DictaPad-Setup-0.1.0.exe\n";
        Expect(Updater.ExpectedHash(sums, "DictaPad-Setup-0.1.0.exe") == hash, "checksum file lines are read");
        Expect(Updater.ExpectedHash(sums, "Other.exe") == null, "a file missing from the checksums is noticed");
    }

    private static void ReleaseJsonParses()
    {
        string json = "{\"tag_name\":\"v1.2.3\",\"html_url\":\"https://example.invalid/r\",\"assets\":["
            + "{\"name\":\"DictaPad-Setup-1.2.3.exe\",\"browser_download_url\":\"https://example.invalid/s\"},"
            + "{\"name\":\"SHA256SUMS.txt\",\"browser_download_url\":\"https://example.invalid/h\"}]}";
        Updater.Release release = Updater.Parse(json);
        Expect(release.Version == new Version(1, 2, 3) && release.SetupName == "DictaPad-Setup-1.2.3.exe"
            && release.SetupUrl == "https://example.invalid/s" && release.SumsUrl == "https://example.invalid/h",
            "GitHub release details are read");
    }
}
