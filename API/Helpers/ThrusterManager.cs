// -----------------------------------------------------------------------
// <copyright file="ThrusterManager.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using SEUtilityTools.API.Data;

namespace SEUtilityTools.API.Helpers
{
    public static class ThrusterManager
    {
        private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";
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

        private static volatile IReadOnlyList<ThrusterSpec> _thrusters = [];
        public static IReadOnlyList<ThrusterSpec> Thrusters
        {
            get => _thrusters;
            private set => _thrusters = value;
        }

        public static string? LoadedDirectory { get; private set; }
        public static string? LoadError { get; private set; }
        public static bool IsLoaded => Thrusters.Count > 0;

        public static void Reload()
        {
            string seDir = Program.Config.SpaceEngineersDirectory;
            string cubeBlocksDir = Path.Combine(seDir, "Content", "Data", "CubeBlocks");

            LoadedDirectory = cubeBlocksDir;
            LoadError = null;

            if (!Directory.Exists(cubeBlocksDir))
            {
                Thrusters = [];
                LoadError = $"Thruster definitions not found:\n{cubeBlocksDir}\nCheck Settings -> Space Engineers Directory.";
                LogManager.Warn($"ThrusterManager: {LoadError}");
                return;
            }

            List<ThrusterSpec> specs = [];
            int filesScanned = 0;

            string[] files = Directory.GetFiles(cubeBlocksDir, "*.sbc", SearchOption.TopDirectoryOnly);
            List<ThrusterSpec>?[] results = new List<ThrusterSpec>?[files.Length];

            Parallel.For(0, files.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) }, i =>
            {
                results[i] = ScanFile(files[i]);
            });

            foreach (List<ThrusterSpec>? fileSpecs in results)
            {
                if (fileSpecs is null)
                    continue;

                filesScanned++;
                specs.AddRange(fileSpecs);
            }

            Thrusters = specs
                .OrderBy(t => t.CubeSize, StringComparer.OrdinalIgnoreCase)
                .ThenBy(t => t.ThrusterType, StringComparer.OrdinalIgnoreCase)
                .ThenBy(t => t.ForceMagnitude)
                .ThenBy(t => t.SubtypeId, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (Thrusters.Count == 0)
                LoadError = $"No thruster definitions found in:\n{cubeBlocksDir}";

            LogManager.Info($"ThrusterManager: loaded {Thrusters.Count} thrusters from {filesScanned} files in {cubeBlocksDir}");
        }

        private static List<ThrusterSpec>? ScanFile(string file)
        {
            try
            {
                List<ThrusterSpec> specs = [];

                using FileStream fs = new(file, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan);
                using XmlReader reader = XmlReader.Create(fs, new XmlReaderSettings
                {
                    IgnoreComments = true,
                    IgnoreWhitespace = true,
                    DtdProcessing = DtdProcessing.Prohibit
                });

                while (reader.Read())
                {
                    if (reader.NodeType != XmlNodeType.Element || reader.Depth != 1 || reader.IsEmptyElement)
                        continue;

                    if (reader.LocalName.Equals("CubeBlocks", StringComparison.OrdinalIgnoreCase))
                    {
                        ScanCubeBlocks(reader, file, specs);
                    }
                    else
                        SkipElement(reader);
                }

                return specs;
            }
            catch (Exception ex)
            {
                LogManager.Warn($"ThrusterManager: skipping {Path.GetFileName(file)}: {ex.Message}");
                return null;
            }
        }

        private static void ScanCubeBlocks(XmlReader outer, string file, List<ThrusterSpec> specs)
        {
            using XmlReader reader = outer.ReadSubtree();
            bool hasNode = reader.Read();

            while (hasNode)
            {
                if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == 0)
                    return;

                if (reader.NodeType == XmlNodeType.Element && reader.Depth == 1 && reader.LocalName.Equals("Definition", StringComparison.OrdinalIgnoreCase))
                {
                    string? kind = reader.GetAttribute("type", XsiNamespace);
                    if (kind is not null && kind.Contains("Thrust", StringComparison.OrdinalIgnoreCase))
                    {
                        XElement def = XElement.Load(reader.ReadSubtree(), LoadOptions.None);
                        ThrusterSpec? spec = TryParseThruster(def, file);
                        if (spec is not null)
                            specs.Add(spec);

                        hasNode = reader.ReadState != ReadState.EndOfFile;
                        continue;
                    }

                    SkipElement(reader);
                }

                hasNode = reader.Read();
            }
        }

        private static void SkipElement(XmlReader reader)
        {
            int depth = reader.Depth;
            if (reader.IsEmptyElement)
                return;

            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
                    return;
            }
        }

        private static ThrusterSpec? TryParseThruster(XElement def, string sourceFile)
        {
            string? subtype = def.Element("Id")?.Element("SubtypeId")?.Value.Trim();
            if (string.IsNullOrWhiteSpace(subtype))
                return null;

            string? forceText = def.Element("ForceMagnitude")?.Value.Trim();
            if (!double.TryParse(forceText, NumberStyles.Float, CultureInfo.InvariantCulture, out double force) || force <= 0)
                return null;

            return new ThrusterSpec
            {
                SubtypeId = subtype,
                DisplayNameKey = def.Element("DisplayName")?.Value.Trim() ?? string.Empty,
                CubeSize = def.Element("CubeSize")?.Value.Trim() ?? "Unknown",
                ThrusterType = def.Element("ThrusterType")?.Value.Trim() is { Length: > 0 } t ? t : "Unknown",
                ForceMagnitude = force,
                MaxPowerConsumption = ParseDouble(def.Element("MaxPowerConsumption")?.Value, 0),
                MinPowerConsumption = ParseDouble(def.Element("MinPowerConsumption")?.Value, 0),
                MinPlanetaryInfluence = ParseNullableDouble(def.Element("MinPlanetaryInfluence")?.Value),
                MaxPlanetaryInfluence = ParseNullableDouble(def.Element("MaxPlanetaryInfluence")?.Value),
                EffectivenessAtMinInfluence = ParseNullableDouble(def.Element("EffectivenessAtMinInfluence")?.Value),
                EffectivenessAtMaxInfluence = ParseNullableDouble(def.Element("EffectivenessAtMaxInfluence")?.Value),
                NeedsAtmosphereForInfluence = ParseBool(def.Element("NeedsAtmosphereForInfluence")?.Value, false),
                SourceFile = sourceFile,
            };
        }

        public static double EffectivenessAt(ThrusterSpec spec, double airDensity)
        {
            if (spec.MinPlanetaryInfluence is null || spec.MaxPlanetaryInfluence is null)
                return 1.0;

            double min = spec.MinPlanetaryInfluence.Value;
            double max = spec.MaxPlanetaryInfluence.Value;
            double effMin = spec.EffectivenessAtMinInfluence ?? 1.0;
            double effMax = spec.EffectivenessAtMaxInfluence ?? 1.0;

            if (max <= min)
                return airDensity >= max ? effMax : effMin;

            double t = Math.Clamp((airDensity - min) / (max - min), 0, 1);
            return effMin + (effMax - effMin) * t;
        }

        private static double ParseDouble(string? text, double fallback)
            => double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;

        private static double? ParseNullableDouble(string? text)
            => double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : null;

        private static bool ParseBool(string? text, bool fallback)
            => bool.TryParse(text?.Trim(), out bool v) ? v : fallback;
    }
}