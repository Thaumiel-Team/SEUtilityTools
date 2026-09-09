using System.Text.Json;
using MsBox.Avalonia.Enums;
using SEUtilityTools.API.Enum;
using SEUtilityTools.API.Helpers;

namespace SEUtilityTools.API.NET
{
    public static class VersionManager
    {
        private const string API = "https://seversionmanager.thaumiel-servers.workers.dev";

        private static readonly HttpClient HttpClient = new();
        private static volatile Dictionary<Version, VersionInfo> _versions = [];
        public static IReadOnlyDictionary<Version, VersionInfo> Versions => _versions;

        public static async Task Init()
        {
            await GetVersions();
        }

        public static async Task GetVersions()
        {
            try
            {
                List<VersionInfo>? versionList = JsonSerializer.Deserialize<List<VersionInfo>>(await HttpClient.GetStringAsync($"{API}/versions"));
                if (versionList == null || versionList.Count == 0)
                {
                    LogManager.Warn("Version API returned empty or null response");
                    return;
                }

                Dictionary<Version, VersionInfo> fresh = versionList.Where(v => v.Version != null).ToDictionary(v => v.Version, v => v);
                _versions = fresh;
                LogManager.Info($"Successfully loaded {fresh.Count} version(s) from API");
            }
            catch (HttpRequestException ex)
            {
                LogManager.Error($"Network error while fetching versions: {ex.Message}");
                ShowError($"Network error: {ex.Message}", "Connection Error");
            }
            catch (JsonException ex)
            {
                LogManager.Error($"Failed to parse version data: {ex.Message}");
                ShowError($"Failed to parse version data: {ex.Message}", "Parse Error");
            }
            catch (Exception ex)
            {
                LogManager.Error($"Unexpected error while fetching versions: {ex}");
                ShowError($"Unexpected error: {ex.Message}", "Error");
            }
        }

        private static void ShowMessageBox(string title, string message, Icon icon)
        {
            try
            {
                NotificationManager.Show(message, title, NotificationSeverity.Info, TimeSpan.FromSeconds(5));
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("IAssetLoader") || ex.Message.Contains("Unable to locate"))
            {
                Console.WriteLine($"[{icon}] {title}: {message}");
            }
        }

        private static void ShowError(string message, string title) =>
            ShowMessageBox(title, message, Icon.Error);

        public static VersionInfo? GetVersionInfo(Version version) =>
            _versions.TryGetValue(version, out VersionInfo? info) ? info : null;

        public static VersionInfo? GetLatestVersion() =>
            _versions.Values.OrderByDescending(v => v.Version).FirstOrDefault();

        public static bool IsUpdateAvailable()
        {
            VersionInfo? latest = GetLatestVersion();
            return latest != null && latest.Version > Program.Version;
        }
    }
}