// -----------------------------------------------------------------------
// <copyright file="ComponentManager.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Buffers;
using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using SEUtilityTools.API.Data;

namespace SEUtilityTools.API.Helpers
{
    public static class ComponentManager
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

        private static volatile IReadOnlyDictionary<string, double> _massByComponent = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public static IReadOnlyDictionary<string, double> MassByComponent
        {
            get => _massByComponent;
            private set => _massByComponent = value;
        }

        private static volatile IReadOnlyList<ItemData> _items = [];
        public static IReadOnlyList<ItemData> Items
        {
            get => _items;
            private set => _items = value;
        }

        public static string? LoadedDirectory { get; private set; }
        public static string? LoadError { get; private set; }
        public static bool IsLoaded => MassByComponent.Count > 0;

        private sealed record FileScanResult(Dictionary<string, double> Masses, Dictionary<string, ItemData> Items);

        private static readonly byte[] ComponentsMarker = "<Components"u8.ToArray();
        private static readonly byte[] PhysicalItemsMarker = "<PhysicalItems"u8.ToArray();
        private static readonly byte[] AmmoMagazinesMarker = "<AmmoMagazines"u8.ToArray();

        public static void Reload()
        {
            string seDir = Program.Config.SpaceEngineersDirectory;
            string dataDir = Path.Combine(seDir, "Content", "Data");

            LoadedDirectory = dataDir;
            LoadError = null;

            if (!Directory.Exists(dataDir))
            {
                MassByComponent = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                LoadError = $"Component definitions not found:\n{dataDir}\nCheck Settings -> Space Engineers Directory.";
                LogManager.Warn($"ComponentManager: {LoadError}");
                return;
            }

            string[] files = Directory.GetFiles(dataDir, "*.sbc", SearchOption.TopDirectoryOnly);
            FileScanResult?[] results = new FileScanResult?[files.Length];

            Parallel.For(0, files.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) }, i =>
            {
                results[i] = ScanFile(files[i]);
            });

            Dictionary<string, double> masses = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, ItemData> items = new(StringComparer.OrdinalIgnoreCase);
            int filesScanned = 0;

            foreach (FileScanResult? result in results)
            {
                if (result is null)
                    continue;

                filesScanned++;
                foreach ((string subtype, double mass) in result.Masses)
                {
                    masses[subtype] = mass;
                }

                foreach ((string key, ItemData item) in result.Items)
                {
                    items[key] = item;
                }
            }

            MassByComponent = masses;
            Items = items.Values.OrderBy(i => i.Kind, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.SubtypeId, StringComparer.OrdinalIgnoreCase).ToList();

            if (MassByComponent.Count == 0)
                LoadError = $"No component definitions found in:\n{dataDir}";

            LogManager.Info($"ComponentManager: loaded {MassByComponent.Count} masses and {Items.Count} physical items from {filesScanned} files in {dataDir}");
        }

        private static FileScanResult? ScanFile(string file)
        {
            Dictionary<string, double> masses = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, ItemData> items = new(StringComparer.OrdinalIgnoreCase);

            try
            {
                if (!ContainsComponentMarkers(file))
                    return new FileScanResult(masses, items);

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

                    string name = reader.LocalName;
                    if (name.Equals("Components", StringComparison.OrdinalIgnoreCase) || name.Equals("PhysicalItems", StringComparison.OrdinalIgnoreCase) || name.Equals("AmmoMagazines", StringComparison.OrdinalIgnoreCase))
                    {
                        ScanContainer(reader, name, masses, items);
                    }
                    else
                        SkipElement(reader);
                }

                return new FileScanResult(masses, items);
            }
            catch (Exception ex)
            {
                LogManager.Warn($"ComponentManager: skipping {Path.GetFileName(file)}: {ex.Message}");
                return null;
            }
        }

        private static void ScanContainer(XmlReader outer, string container, Dictionary<string, double> masses, Dictionary<string, ItemData> items)
        {
            using XmlReader reader = outer.ReadSubtree();
            bool hasNode = reader.Read();

            while (hasNode)
            {
                if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == 0)
                    return;

                if (reader.NodeType == XmlNodeType.Element && reader.Depth == 1)
                {
                    string name = reader.LocalName;
                    bool matches =
                        (container.Equals("Components", StringComparison.OrdinalIgnoreCase) && name.Equals("Component", StringComparison.OrdinalIgnoreCase)) ||
                        (container.Equals("PhysicalItems", StringComparison.OrdinalIgnoreCase) && name.Equals("PhysicalItem", StringComparison.OrdinalIgnoreCase)) ||
                        (container.Equals("AmmoMagazines", StringComparison.OrdinalIgnoreCase) && name.Equals("AmmoMagazine", StringComparison.OrdinalIgnoreCase));

                    if (matches)
                    {
                        XElement def = XElement.Load(reader.ReadSubtree(), LoadOptions.None);
                        ApplyItem(container, def, masses, items);
                        hasNode = reader.ReadState != ReadState.EndOfFile;
                        continue;
                    }
                }

                hasNode = reader.Read();
            }
        }

        private static void ApplyItem(string container, XElement def, Dictionary<string, double> masses, Dictionary<string, ItemData> items)
        {
            if (container.Equals("Components", StringComparison.OrdinalIgnoreCase))
            {
                string? subtype = def.Element("Id")?.Element("SubtypeId")?.Value.Trim();
                if (string.IsNullOrWhiteSpace(subtype))
                    return;

                if (double.TryParse(def.Element("Mass")?.Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double mass))
                    masses[subtype] = mass;

                return;
            }

            ParseItem(def, items, masses);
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

        private static bool ContainsComponentMarkers(string file)
        {
            const int maxMarkerLength = 14;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);

            try
            {
                using FileStream fs = new(file, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan);
                int carry = 0;

                while (true)
                {
                    int read = fs.Read(buffer, carry, buffer.Length - carry);
                    if (read <= 0)
                        return false;

                    int total = carry + read;
                    ReadOnlySpan<byte> span = buffer.AsSpan(0, total);

                    if (carry == 0 && total >= 2 && ((buffer[0] == 0xFF && buffer[1] == 0xFE) || (buffer[0] == 0xFE && buffer[1] == 0xFF)))
                        return true;

                    if (span.IndexOf(ComponentsMarker) >= 0 || span.IndexOf(PhysicalItemsMarker) >= 0 || span.IndexOf(AmmoMagazinesMarker) >= 0)
                        return true;

                    carry = Math.Min(maxMarkerLength - 1, total);
                    span[^carry..].CopyTo(buffer);
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        private static void ParseItem(XElement def, Dictionary<string, ItemData> items, Dictionary<string, double> masses)
        {
            string? subtype = def.Element("Id")?.Element("SubtypeId")?.Value.Trim();
            if (string.IsNullOrWhiteSpace(subtype))
                return;

            string kind = def.Element("Id")?.Element("TypeId")?.Value.Trim() ?? string.Empty;
            double mass = ParseDouble(def.Element("Mass")?.Value, 0);
            double volume = ParseDouble(def.Element("Volume")?.Value, 0);

            if (mass > 0)
                masses[subtype] = mass;

            if (volume > 0)
            {
                ItemData item = new()
                {
                    SubtypeId = subtype,
                    Kind = kind,
                    MassKg = mass,
                    VolumeLiters = volume
                };
                items[item.Key] = item;
            }
        }

        public static double BlockMass(BlockData block, out int unknownComponents)
        {
            unknownComponents = 0;
            double total = 0;

            foreach ((string component, int count) in block.Material)
            {
                if (MassByComponent.TryGetValue(component, out double unit))
                {
                    total += unit * count;
                }
                else
                    unknownComponents++;
            }

            return total;
        }

        public static double BlueprintMass(BlueprintData blueprint, out int unknownComponents)
        {
            unknownComponents = 0;
            double total = 0;

            foreach (BlockData block in blueprint.Blocks)
            {
                total += BlockMass(block, out _);

                foreach (string component in block.Material.Keys)
                {
                    if (!MassByComponent.ContainsKey(component))
                        unknownComponents++;
                }
            }

            return total;
        }

        private const double LargeGridCellMeters = 2.5;
        private const double SmallGridCellMeters = 0.5;

        public static double ContainerVolumeM3(BlockData block)
        {
            if (!block.DefinitionKind.Contains("CargoContainer", StringComparison.OrdinalIgnoreCase))
                return 0;

            if (block.InvSizeX > 0 && block.InvSizeY > 0 && block.InvSizeZ > 0)
                return block.InvSizeX * block.InvSizeY * block.InvSizeZ;

            if (block.SizeX > 0 && block.SizeY > 0 && block.SizeZ > 0)
            {
                double cell = string.Equals(block.GridSize, "Small", StringComparison.OrdinalIgnoreCase) ? SmallGridCellMeters : LargeGridCellMeters;
                return block.SizeX * cell * (block.SizeY * cell) * (block.SizeZ * cell);
            }

            return 0;
        }

        public static double FullCargoMassKg(double volumeM3, ItemData item) =>
            item.VolumeLiters > 0 && volumeM3 > 0 ? volumeM3 * 1000 / item.VolumeLiters * item.MassKg : 0;

        private static double ParseDouble(string? text, double fallback) =>
            double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;
    }
}