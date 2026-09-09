using System.Globalization;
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

            Dictionary<string, double> masses = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, ItemData> items = new(StringComparer.OrdinalIgnoreCase);
            int filesScanned = 0;

            foreach (string file in Directory.EnumerateFiles(dataDir, "*.sbc"))
            {
                XDocument doc;
                try
                {
                    doc = XDocument.Load(file);
                }
                catch (Exception ex)
                {
                    LogManager.Warn($"ComponentManager: skipping {Path.GetFileName(file)}: {ex.Message}");
                    continue;
                }

                filesScanned++;
                foreach (XElement components in doc.Root?.Elements("Components") ?? [])
                {
                    foreach (XElement def in components.Elements("Component"))
                    {
                        string? subtype = def.Element("Id")?.Element("SubtypeId")?.Value.Trim();
                        if (string.IsNullOrWhiteSpace(subtype))
                            continue;

                        if (double.TryParse(def.Element("Mass")?.Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double mass))
                            masses[subtype] = mass;
                    }
                }

                foreach (XElement physicalItems in doc.Root?.Elements("PhysicalItems") ?? [])
                {
                    foreach (XElement def in physicalItems.Elements("PhysicalItem"))
                    {
                        ParseItem(def, items, masses);
                    }
                }

                foreach (XElement mags in doc.Root?.Elements("AmmoMagazines") ?? [])
                {
                    foreach (XElement def in mags.Elements("AmmoMagazine"))
                    {
                        ParseItem(def, items, masses);
                    }
                }
            }

            MassByComponent = masses;
            Items = items.Values.OrderBy(i => i.Kind, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.SubtypeId, StringComparer.OrdinalIgnoreCase).ToList();

            if (MassByComponent.Count == 0)
                LoadError = $"No component definitions found in:\n{dataDir}";

            LogManager.Info($"ComponentManager: loaded {MassByComponent.Count} masses and {Items.Count} physical items from {filesScanned} files in {dataDir}");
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

        public static double FullCargoMassKg(double volumeM3, ItemData item)
            => item.VolumeLiters > 0 && volumeM3 > 0 ? volumeM3 * 1000 / item.VolumeLiters * item.MassKg : 0;

        private static double ParseDouble(string? text, double fallback)
            => double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;
    }
}
