using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// The tray icon, its menu, and the app's lifetime. Owns the keypad and the settings.
internal sealed class Tray : ApplicationContext
{
    private readonly AppSettings settings;
    private readonly Keypad keypad;
    private readonly NotifyIcon icon;
    private readonly ContextMenuStrip menu;
    private readonly Control invoker;
    private readonly System.Windows.Forms.Timer tuckTimer = new System.Windows.Forms.Timer();
    private readonly List<RegisteredWaitHandle> waits = new List<RegisteredWaitHandle>();
    private DateTime lastUsed = DateTime.UtcNow;
    private DateTime lastBlockedNotice = DateTime.MinValue;
    private Theme theme;
    private AboutWindow about;

    private readonly List<ToolStripMenuItem> sizeItems = new List<ToolStripMenuItem>();
    private readonly List<ToolStripMenuItem> themeItems = new List<ToolStripMenuItem>();
    private readonly List<ToolStripMenuItem> startupItems = new List<ToolStripMenuItem>();
    private readonly List<ToolStripMenuItem> tuckItems = new List<ToolStripMenuItem>();
    private readonly ToolStripMenuItem hideForScreenshotsItem, updateItem;

    internal Tray(StartupMode? startMode, EventWaitHandle showEvent, EventWaitHandle exitEvent)
    {
        settings = AppSettings.Load();
        invoker = new Control();
        invoker.CreateControl(); // also installs the WinForms synchronization context, used by the updater

        keypad = new Keypad(settings);
        keypad.Used += delegate { lastUsed = DateTime.UtcNow; };
        keypad.Blocked += delegate { NoticeBlocked(); };
        keypad.HideRequested += delegate { keypad.Hide(); };
        keypad.PlaceChanged += delegate { SavePlace(); };

        menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Show DictaPad", null, delegate { ShowKeypad(); }) { Font = new Font(menu.Font, FontStyle.Bold) });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Choices("Size", Keypad.SizeNames, sizeItems, SetSize));
        menu.Items.Add(Choices("Theme", Theme.Names, themeItems, SetTheme));
        menu.Items.Add(Choices("Start with Windows", AutoStart.Names, startupItems, SetStartup));
        var tuckNames = new List<string>();
        foreach (int minutes in AppSettings.TuckChoices)
            tuckNames.Add(minutes == 0 ? "Never" : minutes == 60 ? "After 1 hour" : "After " + minutes + " minutes");
        menu.Items.Add(Choices("Tuck away when unused", tuckNames.ToArray(), tuckItems, SetTuck));
        hideForScreenshotsItem = new ToolStripMenuItem("Hide during screenshots", null, delegate { ToggleHideForScreenshots(); });
        menu.Items.Add(hideForScreenshotsItem);
        menu.Items.Add(new ToolStripSeparator());
        var help = new ToolStripMenuItem("Help");
        updateItem = new ToolStripMenuItem("Check for updates", null, delegate { CheckForUpdates(); });
        help.DropDownItems.Add(updateItem);
        help.DropDownItems.Add(new ToolStripMenuItem("Open log", null, delegate { OpenLog(); }));
        help.DropDownItems.Add(new ToolStripSeparator());
        help.DropDownItems.Add(new ToolStripMenuItem("About DictaPad", null, delegate { ShowAbout(); }));
        menu.Items.Add(help);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Exit", null, delegate { ExitThread(); }));
        menu.Opening += delegate { RefreshChecks(); };

        icon = new NotifyIcon
        {
            Icon = IconArt.Create(SystemInformation.SmallIconSize.Width),
            Text = DictaPad.Name + " " + DictaPad.Version,
            ContextMenuStrip = menu,
            Visible = true
        };
        icon.MouseClick += (sender, e) => { if (e.Button == MouseButtons.Left) ToggleKeypad(); };

        ApplyTheme();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;

        tuckTimer.Interval = 15000;
        tuckTimer.Tick += delegate { TuckAway(); };
        tuckTimer.Start();

        // Another copy signals these: started again (show the keypad), or --exit.
        Watch(showEvent, ShowKeypad);
        Watch(exitEvent, ExitThread);

        StartupMode mode = startMode ?? StartupMode.ShowKeypad;
        if (mode == StartupMode.ShowKeypad)
            keypad.ShowExpanded();
        else if (mode == StartupMode.ShowIcon)
            keypad.ShowCollapsed();
        Log.Write("Started " + DictaPad.Version + " (" + mode + ", " + (AppSettings.IsPortable ? "portable" : "installed") + ")");
    }

    // ---- Menu ----

    private static ToolStripMenuItem Choices(string title, string[] names, List<ToolStripMenuItem> items, Action<int> choose)
    {
        var parent = new ToolStripMenuItem(title);
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var item = new ToolStripMenuItem(names[i], null, delegate { choose(index); });
            items.Add(item);
            parent.DropDownItems.Add(item);
        }
        return parent;
    }

    private void RefreshChecks()
    {
        Check(sizeItems, settings.Size);
        Check(themeItems, settings.Theme);
        StartupMode startup = StartupMode.Off;
        try { startup = AutoStart.Current(); }
        catch (Exception ex) { Log.Write("Could not read Start with Windows: " + ex.Message); }
        Check(startupItems, (int)startup);
        Check(tuckItems, Array.IndexOf(AppSettings.TuckChoices, settings.TuckMinutes));
        hideForScreenshotsItem.Checked = settings.HideForScreenshots;
    }

    private static void Check(List<ToolStripMenuItem> items, int chosen)
    {
        for (int i = 0; i < items.Count; i++)
            items[i].Checked = i == chosen;
    }

    private void SetSize(int index)
    {
        settings.Size = index;
        keypad.SetSize(index);
        SavePlace();
    }

    private void SetTheme(int choice)
    {
        settings.Theme = choice;
        settings.Save();
        ApplyTheme();
    }

    private void SetStartup(int mode)
    {
        try
        {
            AutoStart.Set((StartupMode)mode);
        }
        catch (Exception ex)
        {
            Log.Write("Could not change Start with Windows: " + ex.Message);
            MessageBox.Show("DictaPad could not change Start with Windows.\n\n" + ex.Message, DictaPad.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void SetTuck(int index)
    {
        settings.TuckMinutes = AppSettings.TuckChoices[index];
        settings.Save();
        lastUsed = DateTime.UtcNow;
    }

    private void ToggleHideForScreenshots()
    {
        settings.HideForScreenshots = !settings.HideForScreenshots;
        keypad.HideForScreenshots = settings.HideForScreenshots;
        settings.Save();
    }

    private void CheckForUpdates()
    {
        updateItem.Enabled = false;
        Updater.Check(
            text => { updateItem.Text = text; },
            () => { updateItem.Text = "Check for updates"; updateItem.Enabled = true; });
    }

    private void OpenLog()
    {
        try
        {
            if (!System.IO.File.Exists(Log.Path))
                Log.Write("Log opened.");
            System.Diagnostics.Process.Start("notepad.exe", "\"" + Log.Path + "\"");
        }
        catch (Exception ex) { Log.Write("Could not open the log: " + ex.Message); }
    }

    // One About window at a time; asking again brings the open one forward.
    private void ShowAbout()
    {
        if (about == null || about.IsDisposed)
        {
            about = new AboutWindow(theme);
            about.FormClosed += delegate { about.Dispose(); about = null; };
        }
        about.Show();
        about.Activate();
    }

    // ---- Keypad ----

    // Left-clicking the tray icon: hide the keypad (or its collapsed icon) when it's on screen, else bring it back.
    private void ToggleKeypad()
    {
        if (keypad.Visible)
        {
            KeySender.ReleaseAll();
            keypad.Hide();
        }
        else
            ShowKeypad();
    }

    private void ShowKeypad()
    {
        lastUsed = DateTime.UtcNow;
        keypad.ShowExpanded();
        if (keypad.IsCollapsed)
            keypad.Expand();
    }

    // After the chosen time without use the keypad collapses to its icon; after the same time
    // again it hides in the tray. Keeps a lit keypad from sitting in one place on an OLED screen.
    private void TuckAway()
    {
        if (settings.TuckMinutes == 0 || !keypad.Visible || KeySender.IsHolding)
            return;
        double idle = (DateTime.UtcNow - lastUsed).TotalMinutes;
        if (!keypad.IsCollapsed && idle >= settings.TuckMinutes)
            keypad.Collapse(true);
        else if (keypad.IsCollapsed && idle >= 2 * settings.TuckMinutes)
            keypad.Hide();
    }

    private void SavePlace()
    {
        settings.HasPosition = true;
        settings.X = keypad.ExpandedLocation.X;
        settings.Y = keypad.ExpandedLocation.Y;
        settings.FoldOpen = keypad.FoldOpen;
        settings.Layout = keypad.LayoutIndex;
        settings.Size = keypad.SizeIndex;
        settings.Save();
    }

    private void NoticeBlocked()
    {
        if ((DateTime.UtcNow - lastBlockedNotice).TotalSeconds < 10)
            return;
        lastBlockedNotice = DateTime.UtcNow;
        Log.Write("Keys blocked: the window in front runs as administrator.");
        icon.ShowBalloonTip(5000, DictaPad.Name,
            "Windows doesn't let DictaPad press keys in a window that runs as administrator.", ToolTipIcon.Warning);
    }

    // ---- Theme, displays, locking ----

    private void ApplyTheme()
    {
        theme = Theme.Resolve(settings.Theme);
        keypad.SetTheme(theme);
        menu.Renderer = new ThemedMenuRenderer(theme);
        if (about != null)
            about.SetTheme(theme);
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        // Light/dark mode and high contrast arrive as General and Accessibility changes.
        if (e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Accessibility
            || e.Category == UserPreferenceCategory.Color || e.Category == UserPreferenceCategory.VisualStyle)
            OnUi(ApplyTheme);
    }

    private void OnDisplaySettingsChanged(object sender, EventArgs e)
    {
        OnUi(keypad.KeepOnScreen);
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.ConsoleDisconnect)
            OnUi(keypad.LetGo);
    }

    private void OnUi(Action action)
    {
        if (invoker.IsDisposed)
            return;
        if (invoker.InvokeRequired)
            invoker.BeginInvoke(action);
        else
            action();
    }

    private void Watch(EventWaitHandle signal, Action action)
    {
        waits.Add(ThreadPool.RegisterWaitForSingleObject(signal, (state, timedOut) => OnUi(action), null, Timeout.Infinite, false));
    }

    // ---- Exit ----

    protected override void ExitThreadCore()
    {
        foreach (RegisteredWaitHandle wait in waits)
            wait.Unregister(null);
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        tuckTimer.Dispose();
        keypad.LetGo();
        if (keypad.Visible || keypad.IsCollapsed)
            SavePlace();
        keypad.Dispose();
        icon.Visible = false; // otherwise the icon lingers in the tray until the pointer passes over it
        icon.Icon.Dispose();
        icon.Dispose();
        menu.Dispose();
        invoker.Dispose();
        KeySender.ReleaseAll();
        Log.Write("Exited");
        base.ExitThreadCore();
    }
}
