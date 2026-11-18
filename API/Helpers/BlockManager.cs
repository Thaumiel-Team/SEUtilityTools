using SEUtilityTools.API.Binary;
using SEUtilityTools.API.Data;
using System.Collections.Concurrent;
using System.Xml;
using System.Xml.Linq;

namespace SEUtilityTools.API.Helpers
{
    public static class BlockManager
    {
        private static string SePath => Path.Combine(Program.Config.SpaceEngineersDirectory, "Content", "Data", "CubeBlocks");
        private static readonly string _cacheDir = Path.Combine(AppContext.BaseDirectory, "BlockData");

        private const string CacheSuffix = "-BlockData3.bin";   

        public static IReadOnlyDictionary<string, BlockData> Blocks
        {
            get => _blocks;
            private set => _blocks = value;
        }
        
        private static volatile IReadOnlyDictionary<string, BlockData> _blocks = new Dictionary<string, BlockData>();
        private static readonly SemaphoreSlim _initGate = new(1, 1);
        private static int _missingIconCount;

        public static async Task Init()
        {
            if (Blocks.Count > 0)
                return;

            await _initGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (Blocks.Count > 0)
                    return;

                string sePath = SePath;

                foreach (string legacy in Directory.Exists(_cacheDir) ? Directory.EnumerateFiles(_cacheDir, "*BlockData*.bin", SearchOption.TopDirectoryOnly) : [])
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
            finally
            {
                _initGate.Release();
            }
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
                    buffer[bufIdx++] = ' ';
                    
                buffer[bufIdx++] = c;
            }

            return new string(buffer[..bufIdx]);
        }

        private static double ParsePower(string? text)
            => double.TryParse(text?.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) && v > 0 ? v : 0;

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
            Interlocked.Exchange(ref _missingIconCount, 0);

            await Parallel.ForEachAsync(Directory.EnumerateFiles(SePath, "*.sbc"), new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, async (file, ct) => await ProcessFileAsync(file, iconLookup, data, ct).ConfigureAwait(false)).ConfigureAwait(false);

            int missingIcons = Volatile.Read(ref _missingIconCount);
            if (missingIcons > 0)
                LogManager.Debug($"{missingIcons} block definition(s) had no matching converted icon.");

            return data;
        }

        private static async Task ProcessFileAsync(string file, ConcurrentDictionary<string, string> iconLookup, ConcurrentDictionary<string, BlockData> data, CancellationToken ct)
        {
            try
            {
                XDocument doc = await Task.Run(() => XDocument.Load(file, LoadOptions.None), ct).ConfigureAwait(false);
                XName typeAttr = XName.Get("type", "http://www.w3.org/2001/XMLSchema-instance");

                foreach (XElement def in doc.Descendants("Definition"))
                {
                    ct.ThrowIfCancellationRequested();

                    if (!string.Equals(def.Parent?.Name.LocalName, "CubeBlocks", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string kind = def.Attribute(typeAttr)?.Value ?? string.Empty;
                    ProcessDefinition(def, kind, iconLookup, data);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogManager.Error($"Error processing file {Path.GetFileName(file)}: {ex.Message}");
            }
        }

        private static void ProcessDefinition(XElement def, string kind, ConcurrentDictionary<string, string> iconLookup, ConcurrentDictionary<string, BlockData> data)
        {
            string subtypeId = def.Element("Id")?.Element("SubtypeId")?.Value.Trim() ?? def.Element("SubtypeId")?.Value.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(subtypeId))
                return;

            string dlc = def.Element("DLC")?.Value.Trim() ?? string.Empty;
            string gridSize = def.Element("CubeSize")?.Value.Trim() ?? string.Empty;
            string icon = def.Element("Icon")?.Value.Trim() ?? string.Empty;
            if (!int.TryParse(def.Element("PCU")?.Value.Trim(), out int pcu))
            {
                LogManager.Error($"Failed to get pcu element from {subtypeId}");
                pcu = 0;
            }

            XElement? size = def.Element("Size");
            if (!int.TryParse(size?.Attribute("x")?.Value, out int sizeX))
            {
                LogManager.Error($"Failed to get X size for {subtypeId}");
                sizeX = 0;
            }

            if (!int.TryParse(size?.Attribute("y")?.Value, out int sizeY))
            {
                LogManager.Error($"Failed to get Y size for {subtypeId}");
                sizeY = 0;
            }

            if (!int.TryParse(size?.Attribute("z")?.Value, out int sizeZ))
            {
                LogManager.Error($"Failed to get Z size for {subtypeId}");
                sizeZ = 0;
            }

            XElement? inv = def.Element("InventorySize");
            double invX = ParsePower(inv?.Element("X")?.Value);
            double invY = ParsePower(inv?.Element("Y")?.Value);
            double invZ = ParsePower(inv?.Element("Z")?.Value);

            double requiredPower = ParsePower(def.Element("RequiredPowerInput")?.Value);
            double operationalPower = ParsePower(def.Element("OperationalPowerConsumption")?.Value);
            double maxOutput = ParsePower(def.Element("MaxPowerOutput")?.Value);
            double maxStored = ParsePower(def.Element("MaxStoredPower")?.Value);
            double thrusterMax = ParsePower(def.Element("MaxPowerConsumption")?.Value);
            double thrusterMin = ParsePower(def.Element("MinPowerConsumption")?.Value);

            Dictionary<string, int> components = [];
            foreach (XElement comp in def.Descendants("Component"))
            {
                string? subtype = (string?)comp.Attribute("Subtype");
                if (subtype is null || !int.TryParse((string?)comp.Attribute("Count"), out int count))
                    continue;

                components[subtype] = components.TryGetValue(subtype, out int existing) ? existing + count : count;
            }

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
                    Interlocked.Increment(ref _missingIconCount);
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
                InvSizeZ = invZ,
                RequiredPowerInput = requiredPower,
                OperationalPowerConsumption = operationalPower,
                MaxPowerOutput = maxOutput,
                MaxStoredPower = maxStored,
                ThrusterMaxPowerConsumption = thrusterMax,
                ThrusterMinPowerConsumption = thrusterMin
            };

            string key = $"{subtypeId}-{gridSize}";
            string cachePath = Path.Combine(_cacheDir, $"{key}{CacheSuffix}");

            try
            {
                byte[] bytes = BinSerializer.Serialize(blockData);
                File.WriteAllBytes(cachePath, bytes);
            }
            catch (Exception ex)
            {
                LogManager.Debug($"Block cache write skipped for '{key}': {ex.Message}");
            }

            data[key] = blockData;
        }
    }
}