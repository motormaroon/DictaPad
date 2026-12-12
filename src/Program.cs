using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// The one place the version is set: the installer and release script read it from the built exe.
[assembly: AssemblyTitle("DictaPad")]
[assembly: AssemblyProduct("DictaPad")]
[assembly: AssemblyDescription("A floating keypad for fixing and sending dictated text with the mouse")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]
[assembly: AssemblyInformationalVersion("0.1.0")]

// Command line:
//   DictaPad.exe                       start with the keypad showing, or show the running copy's keypad
//   DictaPad.exe --startup             start with just the tray icon
//   DictaPad.exe --startup-visible     start with the keypad showing
//   DictaPad.exe --startup-minimized   start with the small floating icon
//   DictaPad.exe --exit                close the running copy and wait until it has gone
//   DictaPad.exe --self-test           run the built-in checks, write DictaPad.self-test.txt, exit 0 or 1
internal static class DictaPad
{
    internal const string Name = "DictaPad";
    private const string InstanceName = @"Local\DictaPad.Instance";
    private const string ShowEventName = @"Local\DictaPad.Show";
    private const string ExitEventName = @"Local\DictaPad.Exit";

    internal static string Version
    {
        get
        {
            var attribute = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
                Assembly.GetExecutingAssembly(), typeof(AssemblyInformationalVersionAttribute));
            return attribute != null ? attribute.InformationalVersion : "0.0.0";
        }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (Array.IndexOf(args, "--self-test") >= 0)
            return SelfTest.Run();

        bool exit = Array.IndexOf(args, "--exit") >= 0;
        StartupMode? startMode = AutoStart.FromArgs(args);

        bool firstInstance;
        using (var instance = new Mutex(true, InstanceName, out firstInstance))
        using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
        using (var exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ExitEventName))
        {
            if (!firstInstance)
            {
                if (exit)
                {
                    exitEvent.Set();
                    return WaitForExit(instance) ? 0 : 1;
                }
                if (startMode == null) // started again by hand: bring up the keypad
                    showEvent.Set();
                return 0;
            }
            if (exit)
            {
                instance.ReleaseMutex();
                return 0; // nothing running
            }

            Native.UsePerMonitorDpi();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (sender, e) => Log.Write("Error: " + e.Exception);
            Application.Run(new Tray(startMode, showEvent, exitEvent));
            KeySender.ReleaseAll();
            instance.ReleaseMutex(); // lets a waiting --exit know this copy has finished
            return 0;
        }
    }

    private static bool WaitForExit(Mutex instance)
    {
        try
        {
            if (!instance.WaitOne(10000))
                return false;
        }
        catch (AbandonedMutexException) { }
        instance.ReleaseMutex();
        return true;
    }
}
