// -----------------------------------------------------------------------
// <copyright file="VersionRequest.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using MsBox.Avalonia.Enums;
using SEUtilityTools.API.Enum;
using SEUtilityTools.API.Helpers;

namespace SEUtilityTools.API.NET
{
    public class VersionRequest : NetworkRequest
    {
        private static volatile Dictionary<Version, VersionInfo> _versions = [];
        public static IReadOnlyDictionary<Version, VersionInfo> Versions => _versions;

        public override string Name => nameof(VersionRequest);

        public override RequestType Method => RequestType.Get;

        public override bool UseCustomUrl => true;

        public override string CustomUrl => "https://seversionmanager.thaumiel-servers.workers.dev/";

        public override void OnRequestCompleted(NetworkResponse response)
        {
            try
            {
                List<VersionInfo>? versionList = JsonSerializer.Deserialize<List<VersionInfo>>(response.Text);
                if (versionList == null || versionList.Count == 0)
                {
                    LogManager.Warn("Version API returned empty or null response");
                    ShowMessageBox("Failed to get versions", "Version API returned empty or null response", Icon.Error);
                    return;
                }
                
                Dictionary<Version, VersionInfo> fresh = versionList.Where(v => v.Version != null).ToDictionary(v => v.Version, v => v);
                _versions = fresh;
                LogManager.Info($"Successfully loaded {fresh.Count} version(s) from API");
            }
            catch (JsonException ex)
            {
                LogManager.Error($"Failed to parse version data: {ex.Message}");
                ShowMessageBox("JSON Parse Error", $"Failed to parse version data: {ex.Message}", Icon.Error);
            }
        }

        public override void OnRequestFailed(NetworkResponse response) =>
            ShowMessageBox("Version Request Error", response.Error ?? "Unknown", Icon.Error);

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