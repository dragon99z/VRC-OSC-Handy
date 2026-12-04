using Newtonsoft.Json.Linq;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using VRC_OSC_Handy.Logger;

namespace VRC_OSC_Handy.Func
{
    // Startup update check against the latest GitHub release. On "Yes" it downloads
    // the release's setup, runs it silently (same folder and install mode as before,
    // see installer/VRC-OSC-Handy.iss) and closes the app; setup relaunches it.
    public static class AppUpdater
    {
        private const string LatestReleaseApi = "https://api.github.com/repos/dragon99z/VRC-OSC-Handy/releases/latest";

        // Only copies installed by the setup update themselves: a zip copy or a dev
        // build has no uninstaller, and the setup would install a second copy elsewhere.
        public static bool IsInstalled => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

        public static Version CurrentVersion => Assembly.GetExecutingAssembly().GetName().Version;

        // Called on the UI thread; awaits resume there, so the message box and Close are safe.
        public static async Task CheckAsync()
        {
            if (!IsInstalled)
                return;
            try
            {
                using var http = new HttpClient();
                http.DefaultRequestHeaders.UserAgent.ParseAdd("VRC-OSC-Handy"); // GitHub's API rejects requests without one

                JObject release = JObject.Parse(await http.GetStringAsync(LatestReleaseApi));
                string tag = (string)release["tag_name"];
                if (!IsNewer(tag, CurrentVersion))
                    return;

                JToken setup = release["assets"]?.FirstOrDefault(a => ((string)a["name"]).EndsWith("-Setup.exe", StringComparison.OrdinalIgnoreCase));
                if (setup == null)
                    return;

                var answer = MessageBox.Show(
                    $"VRC OSC Handy {tag} is available (you have {CurrentVersion.ToString(3)}).\n\nUpdate now? The app closes, installs the update and starts again.",
                    "Update available", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (answer != MessageBoxResult.Yes)
                    return;

                string file = Path.Combine(Path.GetTempPath(), (string)setup["name"]);
                DebugLogger.Log($"Downloading update {tag} to {file}");
                using (var download = await http.GetStreamAsync((string)setup["browser_download_url"]))
                using (var target = File.Create(file))
                    await download.CopyToAsync(target);

                // /UPDATE=1 makes setup start the app again when it's done.
                Process.Start(file, "/SILENT /SUPPRESSMSGBOXES /NORESTART /UPDATE=1");
                Application.Current.MainWindow.Close(); // runs Window_Closing: stopAll + saveAll
            }
            catch (Exception ex)
            {
                // Offline, rate-limited or GitHub down: try again next start.
                DebugLogger.LogWarning($"Update check failed: {ex.Message}");
            }
        }

        // Compares "vX.Y.Z" with the exe's X.Y.Z (its 4th part is always 0).
        public static bool IsNewer(string tag, Version current)
        {
            if (!Version.TryParse(tag?.TrimStart('v'), out Version latest))
                return false;
            return new Version(latest.Major, latest.Minor, Math.Max(latest.Build, 0))
                 > new Version(current.Major, current.Minor, Math.Max(current.Build, 0));
        }
    }
}
