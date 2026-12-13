using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Help ▸ Check for updates. Asks GitHub for the latest release of motormaroon/DictaPad only when
// the user chooses it. An installed copy downloads the installer, checks it against the release's
// SHA256SUMS.txt, and runs it; Setup closes DictaPad (DictaPad.exe --exit) and starts the new one.
// A portable copy opens the release page instead.
internal static class Updater
{
    internal const string Repository = "motormaroon/DictaPad";
    internal const string ProjectPage = "https://github.com/" + Repository;
    internal const string ReleasesPage = ProjectPage + "/releases";

    internal sealed class Release
    {
        internal Version Version;
        internal string Tag, Page, SetupName, SetupUrl, SumsUrl;
    }

    // Runs the check off the UI thread; status shows progress (for the menu item's text),
    // done is called on the UI thread when it has finished, whatever happened.
    internal static void Check(Action<string> status, Action done)
    {
        TaskScheduler ui = TaskScheduler.FromCurrentSynchronizationContext();
        status("Checking for updates…");
        Task.Factory.StartNew<Release>(Latest).ContinueWith(task =>
        {
            bool handedOver = false; // Offer calls done itself
            try
            {
                if (task.IsFaulted)
                {
                    Exception error = task.Exception.GetBaseException();
                    Log.Write("Update check failed: " + error.Message);
                    Show("DictaPad could not check for updates.\n\n" + error.Message, MessageBoxIcon.Warning);
                }
                else if (task.Result == null)
                {
                    Show("No DictaPad releases have been published yet.", MessageBoxIcon.Information);
                }
                else if (task.Result.Version <= new Version(DictaPad.Version))
                {
                    Show("DictaPad " + DictaPad.Version + " is the latest version.", MessageBoxIcon.Information);
                }
                else
                {
                    handedOver = true;
                    Offer(task.Result, status, done);
                }
            }
            finally
            {
                if (!handedOver)
                    done();
            }
        }, ui);
    }

    private static void Offer(Release release, Action<string> status, Action done)
    {
        if (AppSettings.IsPortable || release.SetupUrl == null || release.SumsUrl == null)
        {
            if (Ask("DictaPad " + release.Version + " is available (you have " + DictaPad.Version + ").\n\nOpen the release page to download it?"))
                OpenPage(release.Page);
            done();
            return;
        }
        if (!Ask("DictaPad " + release.Version + " is available (you have " + DictaPad.Version + ").\n\nDownload and install it now? DictaPad will close and start again."))
        {
            done();
            return;
        }

        TaskScheduler ui = TaskScheduler.FromCurrentSynchronizationContext();
        status("Downloading update…");
        Task.Factory.StartNew<string>(() => Download(release)).ContinueWith(task =>
        {
            done();
            if (task.IsFaulted)
            {
                Exception error = task.Exception.GetBaseException();
                Log.Write("Update download failed: " + error.Message);
                Show("The update could not be installed.\n\n" + error.Message, MessageBoxIcon.Warning);
                return;
            }
            Log.Write("Running " + task.Result);
            Process.Start(task.Result, "/SILENT /SUPPRESSMSGBOXES /NORESTART /SP-");
        }, ui);
    }

    private static Release Latest()
    {
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
        var request = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + Repository + "/releases/latest");
        request.UserAgent = "DictaPad/" + DictaPad.Version;
        request.Accept = "application/vnd.github+json";
        request.Timeout = 15000;
        string json;
        try
        {
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                json = reader.ReadToEnd();
        }
        catch (WebException ex)
        {
            var response = ex.Response as HttpWebResponse;
            if (response != null && response.StatusCode == HttpStatusCode.NotFound)
                return null; // no releases (or no repository) yet
            throw;
        }
        return Parse(json);
    }

    internal static Release Parse(string json)
    {
        var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
        var release = new Release
        {
            Tag = (string)data["tag_name"],
            Page = data.ContainsKey("html_url") ? (string)data["html_url"] : ReleasesPage,
        };
        release.Version = new Version(release.Tag.TrimStart('v', 'V'));
        object assets;
        if (data.TryGetValue("assets", out assets) && assets is IEnumerable)
        {
            foreach (object item in (IEnumerable)assets)
            {
                var asset = item as Dictionary<string, object>;
                if (asset == null)
                    continue;
                string name = (string)asset["name"], url = (string)asset["browser_download_url"];
                if (name.StartsWith("DictaPad-Setup-", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    release.SetupName = name;
                    release.SetupUrl = url;
                }
                else if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                {
                    release.SumsUrl = url;
                }
            }
        }
        return release;
    }

    private static string Download(Release release)
    {
        string folder = Path.Combine(Path.GetTempPath(), "DictaPad-update-" + release.Version);
        Directory.CreateDirectory(folder);
        string setup = Path.Combine(folder, release.SetupName);
        using (var client = new WebClient())
        {
            client.Headers[HttpRequestHeader.UserAgent] = "DictaPad/" + DictaPad.Version;
            string sums = client.DownloadString(release.SumsUrl);
            client.DownloadFile(release.SetupUrl, setup);
            string expected = ExpectedHash(sums, release.SetupName);
            if (expected == null)
                throw new InvalidOperationException("SHA256SUMS.txt has no entry for " + release.SetupName + ".");
            string actual = Hash(setup);
            if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(setup);
                throw new InvalidOperationException("The downloaded installer does not match the release checksum, so it was deleted.");
            }
        }
        return setup;
    }

    // Lines look like "<64 hex digits>  <file name>" (the sha256sum format).
    internal static string ExpectedHash(string sums, string fileName)
    {
        foreach (string raw in sums.Split('\n'))
        {
            string line = raw.Trim();
            int space = line.IndexOf(' ');
            if (space != 64)
                continue;
            if (line.Substring(space).Trim().TrimStart('*').Equals(fileName, StringComparison.OrdinalIgnoreCase))
                return line.Substring(0, 64);
        }
        return null;
    }

    private static string Hash(string path)
    {
        using (var sha = SHA256.Create())
        using (FileStream stream = File.OpenRead(path))
        {
            var text = new StringBuilder();
            foreach (byte b in sha.ComputeHash(stream))
                text.Append(b.ToString("x2"));
            return text.ToString();
        }
    }

    internal static void OpenPage(string url)
    {
        try { Process.Start(url); }
        catch (Exception ex) { Log.Write("Could not open " + url + ": " + ex.Message); }
    }

    private static void Show(string text, MessageBoxIcon icon)
    {
        MessageBox.Show(text, DictaPad.Name, MessageBoxButtons.OK, icon);
    }

    private static bool Ask(string text)
    {
        return MessageBox.Show(text, DictaPad.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1) == DialogResult.Yes;
    }
}
