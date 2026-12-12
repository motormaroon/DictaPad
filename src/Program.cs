using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// The one place the version is set: the installer and release script will read it from the built exe.
[assembly: AssemblyTitle("DictaPad")]
[assembly: AssemblyProduct("DictaPad")]
[assembly: AssemblyDescription("A floating keypad for fixing and sending dictated text with the mouse")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]
[assembly: AssemblyInformationalVersion("0.1.0")]

internal static class DictaPad
{
    internal const string Name = "DictaPad";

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
    private static void Main()
    {
        bool firstInstance;
        using (var instance = new Mutex(true, @"Local\DictaPad.Instance", out firstInstance))
        {
            // A second copy exits for now; step 6 makes it show the running copy's keypad.
            if (!firstInstance)
                return;

            Native.UsePerMonitorDpi();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Tray());
        }
    }
}
