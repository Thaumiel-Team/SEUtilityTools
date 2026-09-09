using SEUtilityTools.API.Binary;
using SEUtilityTools.API.Data;
using System.Collections.Concurrent;
using System.Xml;

namespace SEUtilityTools.API.Helpers
{
    public static class BlockManager
    {
        private static string SePath => Path.Combine(Program.Config.SpaceEngineersDirectory, "Content", "Data", "CubeBlocks");
        private static readonly string _cacheDir = Path.Combine(AppContext.BaseDirectory, "BlockData");

        private const string CacheSuffix = "-BlockData2.bin";
        private const string LegacyCacheSuffix = "-BlockData.bin";

        public static IReadOnlyDictionary<string, BlockData> Blocks
        {
            get => _blocks;
            private set => _blocks = value;
        }
        private static volatile IReadOnlyDictionary<string, BlockData> _blocks = new Dictionary<string, BlockData>();

        public static async Task Init()
        {
            string sePath = SePath;

            foreach (string legacy in Directory.Exists(_cacheDir) ? Directory.EnumerateFiles(_cacheDir, $"*{LegacyCacheSuffix}", SearchOption.TopDirectoryOnly) : [])
            {
                if (legacy.EndsWith(CacheSuffix, StringComparison.Ordinal))
                    continue;

                try
                {
                    File.Delete(legacy);
                }
                catch { }
            }

            if (!Directory.Exists(sePath) || !Directory.EnumerateFiles(sePath, "*.sbc").Any())
            {
                if (Directory.Exists(_cacheDir))
                {
                    LogManager.Info("Space Engineers directory not found. Loading cached block data...");
                    Blocks = await LoadFromCacheAsync().ConfigureAwait(false);

                    if (Blocks.Count > 0)
                    {
                        LogManager.Info($"Loaded {Blocks.Count} blocks from cache.");
                        return;
                    }
                }

                LogManager.Warn($"CubeBlocks directory not found at {sePath} and no cache available.");
                Blocks = new Dictionary<string, BlockData>();
                return;
            }

            Blocks = await GetDataFromSeAsync().ConfigureAwait(false);
        }

        private static async Task<IReadOnlyDictionary<string, BlockData>> LoadFromCacheAsync()
        {
            ConcurrentDictionary<string, BlockData> data = new(StringComparer.Ordinal);

            string[] files = Directory.GetFiles(_cacheDir, $"*{CacheSuffix}", SearchOption.TopDirectoryOnly);

            await Parallel.ForEachAsync(files, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, async (file, ct) =>
            {
                try
                {
                    byte[] bytes = await File.ReadAllBytesAsync(file, ct).ConfigureAwait(false);
                    BlockData? block = BinSerializer.Deserialize<BlockData>(bytes) ?? throw new InvalidDataException("Deserialization returned null.");
                    string key = Path.GetFileNameWithoutExtension(file).Replace(CacheSuffix.Replace(".bin", ""), "");
                    data[key] = block;
                }
                catch (Exception ex)
                {
                    LogManager.Warn($"Failed to load cached block data from {Path.GetFileName(file)}: {ex.Message}");
                    try { File.Delete(file); } catch { /* best effort: stale file is regenerated below */ }
                }
            }).ConfigureAwait(false);

            return data;
        }

        private static string ParseSubtypeName(string subtypeId)
        {
            if (string.IsNullOrEmpty(subtypeId))
                return subtypeId;

            ReadOnlySpan<char> span = subtypeId.AsSpan();
            Span<char> buffer = stackalloc char[subtypeId.Length * 2];
            int bufIdx = 0;

            for (int i = 0; i < span.Length; i++)
            {
                char c = span[i];
                if (i > 0 && char.IsUpper(c))
                {
                    buffer[bufIdx++] = ' ';
                }
                buffer[bufIdx++] = c;
            }

            return new string(buffer[..bufIdx]);
        }

        private static async Task<IReadOnlyDictionary<string, BlockData>> GetDataFromSeAsync()
        {
            ConcurrentDictionary<string, BlockData> data = new(StringComparer.Ordinal);
            string iconsDir = Path.Combine(AppContext.BaseDirectory, "ConvertedIcons");
            ConcurrentDictionary<string, string> iconLookup = new(StringComparer.OrdinalIgnoreCase);

            if (Directory.Exists(iconsDir))
            {
                foreach (string file in Directory.EnumerateFiles(iconsDir, "*", SearchOption.AllDirectories))
                {
                    string key = Path.GetFileNameWithoutExtension(file);
                    if (!iconLookup.TryAdd(key, file))
                        LogManager.Warn($"Duplicate icon key '{key}' found. Keeping: {iconLookup[key]}, Ignoring: {file}");
                }
            }

            Directory.CreateDirectory(_cacheDir);

            await Parallel.ForEachAsync(Directory.EnumerateFiles(SePath, "*.sbc"), new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, async (file, ct) => await ProcessFileAsync(file, iconLookup, data, ct).ConfigureAwait(false)).ConfigureAwait(false);
            return data;
        }

        private static async Task ProcessFileAsync(string file, ConcurrentDictionary<string, string> iconLookup, ConcurrentDictionary<string, BlockData> data, CancellationToken ct)
        {
            string blockName = string.Empty;
            try
            {
                await using FileStream fs = new(file, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
                using XmlReader reader = XmlReader.Create(fs, new XmlReaderSettings
                {
                    Async = true,
                    IgnoreWhitespace = true,
                    IgnoreComments = true
                });

                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    ct.ThrowIfCancellationRequested();

                    if (reader.NodeType == XmlNodeType.Element && string.Equals(reader.LocalName, "Definition", StringComparison.OrdinalIgnoreCase))
                    {
                        string kind = reader.GetAttribute("type", "http://www.w3.org/2001/XMLSchema-instance") ?? string.Empty;
                        await ProcessDefinitionElementAsync(reader, kind, iconLookup, data, ct).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogManager.Error($"Error processing file {Path.GetFileName(file)} (block '{blockName}'): {ex.Message}");
            }
        }

        private static async Task ProcessDefinitionElementAsync(XmlReader reader, string kind, ConcurrentDictionary<string, string> iconLookup, ConcurrentDictionary<string, BlockData> data, CancellationToken ct)
        {
            string subtypeId = string.Empty;
            string dlc = string.Empty;
            string gridSize = string.Empty;
            string icon = string.Empty;
            int pcu = 0;
            int sizeX = 0, sizeY = 0, sizeZ = 0;
            double invX = 0, invY = 0, invZ = 0;
            Dictionary<string, int> components = [];

            using XmlReader defReader = reader.ReadSubtree();
            while (await defReader.ReadAsync().ConfigureAwait(false))
            {
                ct.ThrowIfCancellationRequested();

                if (defReader.NodeType == XmlNodeType.Element)
                {
                    switch (defReader.LocalName)
                    {
                        case "SubtypeId":
                            subtypeId = await defReader.ReadElementContentAsStringAsync().ConfigureAwait(false);
                            break;

                        case "DLC":
                            dlc = await defReader.ReadElementContentAsStringAsync().ConfigureAwait(false);
                            break;

                        case "CubeSize":
                            gridSize = await defReader.ReadElementContentAsStringAsync().ConfigureAwait(false);
                            break;

                        case "Icon":
                            icon = await defReader.ReadElementContentAsStringAsync().ConfigureAwait(false);
                            break;

                        case "PCU":
                            if (int.TryParse(await defReader.ReadElementContentAsStringAsync().ConfigureAwait(false), out int pcuValue))
                                pcu = pcuValue;
                            break;

                        case "Size":
                            int.TryParse(defReader.GetAttribute("x"), out sizeX);
                            int.TryParse(defReader.GetAttribute("y"), out sizeY);
                            int.TryParse(defReader.GetAttribute("z"), out sizeZ);
                            break;

                        case "InventorySize":
                            using (XmlReader invReader = defReader.ReadSubtree())
                            {
                                await invReader.ReadAsync().ConfigureAwait(false);
                                while (await invReader.ReadAsync().ConfigureAwait(false))
                                {
                                    if (invReader.NodeType != XmlNodeType.Element || invReader.Depth == 0)
                                        continue;

                                    string? val = await invReader.ReadElementContentAsStringAsync().ConfigureAwait(false);
                                    _ = double.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double parsed);
                                    switch (invReader.LocalName)
                                    {
                                        case "X": invX = parsed; break;
                                        case "Y": invY = parsed; break;
                                        case "Z": invZ = parsed; break;
                                    }
                                }
                            }
                            break;

                        case "Component":
                            string? subtype = defReader.GetAttribute("Subtype");
                            string? countStr = defReader.GetAttribute("Count");
                            if (subtype is not null && int.TryParse(countStr, out int count))
                                components[subtype] = components.TryGetValue(subtype, out int existing) ? existing + count : count;
                            break;
                    }
                }
            }

            if (string.IsNullOrEmpty(subtypeId))
                return;

            string iconPath = string.Empty;
            if (!string.IsNullOrEmpty(icon))
            {
                string iconName = Path.GetFileNameWithoutExtension(icon.Replace('\\', '/'));
                iconName = Path.GetFileNameWithoutExtension(iconName);

                if (iconLookup.TryGetValue(iconName, out string? found))
                {
                    iconPath = found;
                }
                else
                {
                    LogManager.Debug($"Icon not found for block '{subtypeId}': '{icon}' (searched for '{iconName}')");
                }
            }

            BlockData blockData = new()
            {
                Name = ParseSubtypeName(subtypeId),
                SubtypeId = subtypeId,
                DefinitionKind = kind,
                DLCType = dlc,
                Material = components,
                PCU = pcu,
                GridSize = gridSize,
                IconPath = iconPath,
                SizeX = sizeX,
                SizeY = sizeY,
                SizeZ = sizeZ,
                InvSizeX = invX,
                InvSizeY = invY,
                InvSizeZ = invZ
            };

            string key = $"{subtypeId}-{gridSize}";
            string cachePath = Path.Combine(_cacheDir, $"{key}{CacheSuffix}");
            byte[] bytes = BinSerializer.Serialize(blockData);

            await File.WriteAllBytesAsync(cachePath, bytes, ct).ConfigureAwait(false);
            data[key] = blockData;
        }
    }
}