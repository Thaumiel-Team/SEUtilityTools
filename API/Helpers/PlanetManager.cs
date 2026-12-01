// -----------------------------------------------------------------------
// <copyright file="PlanetManager.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SEUtilityTools.API.Data;

namespace SEUtilityTools.API.Helpers
{   
    public static partial class PlanetManager
    {
        private static readonly SemaphoreSlim _reloadGate = new(1, 1);
        
        public static async Task ReloadAsync(CancellationToken ct = default)
        {
            await _reloadGate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await Task.Run(Reload, ct).ConfigureAwait(false);
            }
            finally
            {
                _reloadGate.Release();
            }
        }

        private const string DefaultWorldName = "Star System";

        private static volatile IReadOnlyList<PlanetData> _planets = [];
        public static IReadOnlyList<PlanetData> Planets
        {
            get => _planets;
            private set => _planets = value;
        }
        
        public static string? LoadedDefinitionFile { get; private set; }
        public static string? LoadError { get; private set; }
        public static bool IsLoaded => Planets.Count > 0;

        public static void Reload()
        {
            string seDir = Program.Config.SpaceEngineersDirectory;
            string defFile = Path.Combine(seDir, "Content", "Data", "PlanetGeneratorDefinitions.sbc");

            LoadedDefinitionFile = defFile;
            LoadError = null;

            if (!File.Exists(defFile))
            {
                Planets = [];
                LoadError = $"Planet definitions not found:\n{defFile}\nCheck Settings -> Space Engineers Directory.";
                LogManager.Warn($"PlanetManager: {LoadError}");
                return;
            }

            try
            {
                XDocument doc = XDocument.Load(defFile);
                List<PlanetData> planets = [];

                foreach (XElement def in doc.Root?.Elements("Definition") ?? [])
                    TryParsePlanetDefinition(def, defFile, planets);

                foreach (XElement container in doc.Root?.Elements("PlanetGeneratorDefinitions") ?? [])
                {
                    foreach (XElement def in container.Elements("PlanetGeneratorDefinition"))
                    {
                        TryParsePlanetDefinition(def, defFile, planets);
                    }                    
                }

                ApplyDefaults(seDir, planets);
                Planets = planets.OrderByDescending(p => p.SurfaceGravity).ThenBy(p => p.SubtypeId, StringComparer.OrdinalIgnoreCase).ToList();
                LogManager.Info($"PlanetManager: loaded {Planets.Count} planets from {defFile}");
            }
            catch (Exception ex)
            {
                Planets = [];
                LoadError = $"Failed to parse planet definitions:\n{ex.Message}";
                LogManager.Error($"PlanetManager: {LoadError}");
            }
        }

        private static void TryParsePlanetDefinition(XElement def, string sourceFile, List<PlanetData> out_)
        {
            try
            {
                string? subtype = def.Element("Id")?.Element("SubtypeId")?.Value.Trim() ?? def.Element("SubtypeId")?.Value.Trim();
                if (string.IsNullOrWhiteSpace(subtype))
                    return;

                string? gravityText = def.Element("SurfaceGravity")?.Value.Trim();
                if (string.IsNullOrWhiteSpace(gravityText))
                    return;

                PlanetData planet = new()
                {
                    SubtypeId = subtype,
                    DisplayName = def.Element("DisplayName")?.Value.Trim() is { Length: > 0 } dn ? dn : subtype,
                    SurfaceGravity = ParseDouble(gravityText, 1.0),
                    GravityFalloffPower = ParseNullableDouble(def.Element("GravityFalloffPower")?.Value ?? def.Element("GravityFalloff")?.Value),
                    HasAtmosphere = ParseBool(def.Element("HasAtmosphere")?.Value, false),
                    HillMin = 0,
                    HillMax = 0,
                    SourceFile = sourceFile,
                };

                XElement? atmo = def.Element("Atmosphere");
                if (atmo is not null)
                {
                    planet.AtmosphereDensity = ParseNullableDouble(atmo.Element("Density")?.Value);
                    planet.OxygenDensity = ParseDouble(atmo.Element("OxygenDensity")?.Value, 0);
                    planet.Breathable = ParseBool(atmo.Element("Breathable")?.Value, false);
                    planet.AtmosphereLimitAltitude = ParseNullableDouble(atmo.Element("LimitAltitude")?.Value);
                    planet.MaxWindSpeed = ParseDouble(atmo.Element("MaxWindSpeed")?.Value, 0);
                }

                XElement? hills = def.Element("HillParams");
                if (hills is not null)
                {
                    planet.HillMin = ParseDouble(hills.Attribute("Min")?.Value, 0);
                    planet.HillMax = ParseDouble(hills.Attribute("Max")?.Value, 0);
                }

                out_.Add(planet);
            }
            catch (Exception ex)
            {
                LogManager.Warn($"PlanetManager: skipping a planet entry: {ex.Message}");
            }
        }

        private static void ApplyDefaults(string seDir, List<PlanetData> planets)
        {
            string sbsPath = Path.Combine(seDir, "Content", "CustomWorlds", DefaultWorldName, "SANDBOX_0_0_0_.sbs");
            HashSet<string> covered = new(StringComparer.OrdinalIgnoreCase);

            if (File.Exists(sbsPath))
            {
                try
                {
                    XDocument doc = XDocument.Load(sbsPath);
                    XName typeAttr = XName.Get("type", "http://www.w3.org/2001/XMLSchema-instance");

                    foreach (XElement entity in doc.Root?.Element("SectorObjects")?.Elements("MyObjectBuilder_EntityBase") ?? [])
                    {
                        if (!string.Equals(entity.Attribute(typeAttr)?.Value, "MyObjectBuilder_Planet", StringComparison.Ordinal))
                            continue;

                        string? generator = entity.Element("PlanetGenerator")?.Value.Trim();
                        if (string.IsNullOrWhiteSpace(generator))
                            continue;

                        PlanetData? planet = planets.FirstOrDefault(p => p.SubtypeId.Equals(generator, StringComparison.OrdinalIgnoreCase));
                        if (planet is null)
                            continue;

                        if (double.TryParse(entity.Element("Radius")?.Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double radius) && radius > 0)
                        {
                            planet.SuggestedDiameterMeters = radius * 2;
                            covered.Add(planet.SubtypeId);
                        }

                        double? falloff = ParseNullableDouble(entity.Element("GravityFalloffPower")?.Value ?? entity.Element("GravityFalloff")?.Value);
                        if (falloff.HasValue)
                            planet.WorldGravityFalloff = falloff.Value;
                    }

                    LogManager.Info($"PlanetManager: applied {covered.Count} planet sizes from {sbsPath}");
                }
                catch (Exception ex)
                {
                    LogManager.Warn($"PlanetManager: could not read {sbsPath}: {ex.Message}");
                }
            }
            else
                LogManager.Warn($"PlanetManager: default world save not found: {sbsPath}");

            if (covered.Count < planets.Count)
                ApplyVoxelDiameterFallback(seDir, planets, covered);
        }

        private static void ApplyVoxelDiameterFallback(string seDir, List<PlanetData> planets, HashSet<string> covered)
        {
            string worldsDir = Path.Combine(seDir, "Content", "CustomWorlds");
            if (!Directory.Exists(worldsDir))
                return;

            Dictionary<string, List<double>> diametersByPlanet = new(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.EnumerateFiles(worldsDir, "*.vx2", SearchOption.AllDirectories))
            {
                Match m = VoxelDiameterRegex().Match(Path.GetFileNameWithoutExtension(file));
                if (!m.Success || !double.TryParse(m.Groups["diameter"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) || d <= 0)
                    continue;

                string key = m.Groups["planet"].Value;
                if (!diametersByPlanet.TryGetValue(key, out List<double>? list))
                    diametersByPlanet[key] = list = [];
                    
                list.Add(d);
            }

            foreach (PlanetData planet in planets)
            {
                if (covered.Contains(planet.SubtypeId))
                    continue;

                if (diametersByPlanet.TryGetValue(planet.SubtypeId, out List<double>? list) && list.Count > 0)
                    planet.SuggestedDiameterMeters = list.Max();
            }
        }

        [GeneratedRegex(@"^(?<planet>[A-Za-z]+)-.*d(?<diameter>\d+)$", RegexOptions.IgnoreCase)]
        private static partial Regex VoxelDiameterRegex();

        private static double ParseDouble(string? text, double fallback)
            => double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;

        private static double? ParseNullableDouble(string? text)
            => double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : null;

        private static bool ParseBool(string? text, bool fallback)
            => bool.TryParse(text?.Trim(), out bool v) ? v : fallback;
    }
}