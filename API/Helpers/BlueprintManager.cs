// -----------------------------------------------------------------------
// <copyright file="BlueprintManager.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;
using SEUtilityTools.API.Data;
using System.Collections.Concurrent;
using System.Globalization;
using System.Xml;

namespace SEUtilityTools.API.Helpers
{
    public static class BlueprintManager
    {
        private static string _path = string.Empty;

        // 0 = idle, 1 = loading
        private static int _loading;

        private const int ThumbnailMaxSize = 96;

        private static volatile List<BlueprintData> _blueprints = [];
        public static List<BlueprintData> Blueprints
        {
            get => _blueprints;
            private set => _blueprints = value;
        }

        private static readonly WriteableBitmap _emptyBitmap = CreateEmptyBitmap();

        public static async Task Init(bool promptOnLarge = true, IProgress<int>? progress = null, CancellationToken ct = default)
        {
            _path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceEngineers", "Blueprints", "local");
            if (!Directory.Exists(_path))
            {
                await ShowMessageAsync("Directory Not Found", $"No blueprints found at {_path}", ButtonEnum.Ok, Icon.Error);
                return;
            }

            Blueprints = await Load(promptOnLarge, progress, ct).ConfigureAwait(false);
        }

        public static async Task<List<BlueprintData>> Load(bool promptOnLarge = true, IProgress<int>? progress = null, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(_path))
                throw new InvalidOperationException("BlueprintManager has not been initialized. Call Init() first.");

            if (Interlocked.CompareExchange(ref _loading, 1, 0) != 0)
                throw new InvalidOperationException("A load operation is already in progress.");

            try
            {
                return await LoadInternalAsync(promptOnLarge, progress, ct).ConfigureAwait(false);
            }
            finally
            {
                Volatile.Write(ref _loading, 0);
            }
        }

        private static async Task<List<BlueprintData>> LoadInternalAsync(bool promptOnLarge, IProgress<int>? progress, CancellationToken ct)
        {
            string[] folders = Directory.EnumerateDirectories(_path).ToArray();

            if (folders.Length == 0)
            {
                await ShowMessageAsync(string.Empty, "No Blueprints Were Found.", ButtonEnum.Ok, Icon.Info);
                return [];
            }

            if (promptOnLarge && folders.Length > 100)
            {
                bool proceed = await NotificationManager.ShowConfirmBlocking(
                    $"There are {folders.Length} blueprints. Loading them all may take a while.\r\nDo you want to continue?",
                    "Large Blueprint Collection",
                    yesText: "Yes",
                    noText: "No"
                );

                if (!proceed)
                    return [];
            }

            Dictionary<string, BlockData> exactBlocks = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, BlockData> subtypeBlocks = new(StringComparer.OrdinalIgnoreCase);

            if (BlockManager.Blocks is not null)
            {
                foreach (KeyValuePair<string, BlockData> kv in BlockManager.Blocks)
                {
                    exactBlocks[kv.Key] = kv.Value;

                    string key = kv.Key;
                    int dash = key.LastIndexOf('-');
                    string subtype = dash > 0 ? key.Substring(0, dash) : key;
                    subtypeBlocks.TryAdd(subtype, kv.Value);
                }
            }

            string fallbackIcon = Path.Combine(AppContext.BaseDirectory, "Data", "IconsPNG", "no_image.png");
            ConcurrentBag<BlueprintData> results = [];
            int processed = 0;

            await Parallel.ForEachAsync(
                folders,
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount),
                    CancellationToken = ct
                },
                async (folder, token) =>
                {
                    List<BlockData> blockDataList = [];
                    List<PlacedBlock> placedBlocks = [];
                    Bitmap? icon = null;

                    try
                    {
                        token.ThrowIfCancellationRequested();
                        string thumbPath = Path.Combine(folder, "thumb.png");
                        string? imgPath = File.Exists(thumbPath) ? thumbPath : File.Exists(fallbackIcon) ? fallbackIcon : null;

                        if (!string.IsNullOrEmpty(imgPath))
                        {
                            try
                            {
                                icon = LoadThumbnail(imgPath);
                            }
                            catch (Exception ex)
                            {
                                LogManager.Warn($"Failed to load thumbnail for '{folder}': {ex.Message}");
                            }
                        }

                        string bpFile = Path.Combine(folder, "bp.sbc");
                        if (!File.Exists(bpFile))
                        {
                            LogManager.Warn($"Blueprint '{folder}' has no bp.sbc file");
                            return;
                        }

                        await ParseBlueprintSbcAsync(bpFile, blockDataList, placedBlocks, exactBlocks, subtypeBlocks, token).ConfigureAwait(false);

                        results.Add(new BlueprintData
                        {
                            Folder = folder,
                            Name = Path.GetFileName(folder) ?? folder,
                            Icon = icon ?? _emptyBitmap,
                            Blocks = blockDataList,
                            PlacedBlocks = placedBlocks,
                            TotalPCU = blockDataList.Sum(b => b.PCU),
                            BlockCount = blockDataList.Count
                        });
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        LogManager.Warn($"Failed to load blueprint '{folder}': {ex}");
                    }
                    finally
                    {
                        progress?.Report(Interlocked.Increment(ref processed));
                    }
                }).ConfigureAwait(false);

            return results.OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static async Task ParseBlueprintSbcAsync(string bpFile, List<BlockData> blockDataList, List<PlacedBlock> placedBlocks, Dictionary<string, BlockData> exactBlocks, Dictionary<string, BlockData> subtypeBlocks, CancellationToken token)
        {
            await using FileStream xmlFs = new(bpFile, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
            using XmlReader reader = XmlReader.Create(xmlFs, new XmlReaderSettings { Async = true, IgnoreComments = true, IgnoreWhitespace = true });

            string currentGridSize = "Large";
            int gridIndex = -1;
            bool inCubeBlock = false;
            int cubeBlockDepth = 0;
            string? pendingSubtype = null;
            string pendingForward = "Forward";
            string pendingUp = "Up";
            List<InventoryItemData>? pendingItems = null;
            double pendingVolume = 0;

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                token.ThrowIfCancellationRequested();

                if (reader.NodeType == XmlNodeType.Element)
                {
                    string name = reader.LocalName;

                    if (string.Equals(name, "CubeGrid", StringComparison.OrdinalIgnoreCase))
                    {
                        currentGridSize = "Large";
                        gridIndex++;
                    }
                    else if (string.Equals(name, "GridSizeEnum", StringComparison.OrdinalIgnoreCase))
                    {
                        currentGridSize = await reader.ReadElementContentAsStringAsync().ConfigureAwait(false);
                    }
                    else if (string.Equals(name, "MyObjectBuilder_CubeBlock", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "CubeBlock", StringComparison.OrdinalIgnoreCase))
                    {
                        inCubeBlock = true;
                        cubeBlockDepth = reader.Depth;
                        pendingSubtype = null;
                        pendingForward = "Forward";
                        pendingUp = "Up";
                        pendingItems = null;
                        pendingVolume = 0;
                    }
                    else if (inCubeBlock && reader.Depth == cubeBlockDepth + 1)
                    {
                        if (string.Equals(name, "SubtypeName", StringComparison.OrdinalIgnoreCase))
                        {
                            pendingSubtype = await reader.ReadElementContentAsStringAsync().ConfigureAwait(false);
                        }
                        else if (string.Equals(name, "BlockOrientation", StringComparison.OrdinalIgnoreCase))
                        {
                            pendingForward = reader.GetAttribute("Forward") ?? pendingForward;
                            pendingUp = reader.GetAttribute("Up") ?? pendingUp;

                            if (!reader.IsEmptyElement)
                            {
                                using XmlReader orientReader = reader.ReadSubtree();
                                while (await orientReader.ReadAsync().ConfigureAwait(false))
                                {
                                    if (orientReader.NodeType != XmlNodeType.Element)
                                        continue;

                                    if (string.Equals(orientReader.LocalName, "Forward", StringComparison.OrdinalIgnoreCase))
                                    {
                                        pendingForward = await orientReader.ReadElementContentAsStringAsync().ConfigureAwait(false);
                                    }
                                    else if (string.Equals(orientReader.LocalName, "Up", StringComparison.OrdinalIgnoreCase))
                                        pendingUp = await orientReader.ReadElementContentAsStringAsync().ConfigureAwait(false);
                                }
                            }
                        }
                        else if (string.Equals(name, "ComponentContainer", StringComparison.OrdinalIgnoreCase) && !reader.IsEmptyElement)
                        {
                            (pendingItems, pendingVolume) = await ParseInventorySubtreeAsync(reader, token).ConfigureAwait(false);
                        }
                    }
                }
                else if (reader.NodeType == XmlNodeType.EndElement)
                {
                    string name = reader.LocalName;
                    if ((string.Equals(name, "MyObjectBuilder_CubeBlock", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "CubeBlock", StringComparison.OrdinalIgnoreCase)) && inCubeBlock && reader.Depth == cubeBlockDepth)
                    {
                        inCubeBlock = false;

                        if (!string.IsNullOrWhiteSpace(pendingSubtype))
                        {
                            if (!exactBlocks.TryGetValue($"{pendingSubtype}-{currentGridSize}", out BlockData? blockData))
                                subtypeBlocks.TryGetValue(pendingSubtype, out blockData);

                            if (blockData is not null)
                            {
                                blockDataList.Add(blockData);
                                placedBlocks.Add(new PlacedBlock
                                {
                                    Block = blockData,
                                    Forward = NormalizeDirection(pendingForward, "Forward"),
                                    Up = NormalizeDirection(pendingUp, "Up"),
                                    GridIndex = gridIndex,
                                    InventoryItems = pendingItems is { Count: > 0 } ? pendingItems : Array.Empty<InventoryItemData>(),
                                    InventoryVolumeM3 = pendingVolume
                                });
                            }
                        }
                    }
                }
            }
        }

        private static async Task<(List<InventoryItemData>? Items, double VolumeM3)> ParseInventorySubtreeAsync(XmlReader outer, CancellationToken token)
        {
            const string xsiNs = "http://www.w3.org/2001/XMLSchema-instance";
            List<InventoryItemData>? items = null;
            double volume = 0;

            bool inComponentData = false;
            bool isInventory = false;
            int inventoryDepth = -1;
            double pendingAmount = 0;
            using XmlReader reader = outer.ReadSubtree();
            await reader.ReadAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                token.ThrowIfCancellationRequested();

                if (reader.NodeType == XmlNodeType.EndElement)
                {
                    if (string.Equals(reader.LocalName, "ComponentData", StringComparison.OrdinalIgnoreCase))
                    {
                        inComponentData = false;
                        isInventory = false;
                        inventoryDepth = -1;
                    }

                    continue;
                }

                if (reader.NodeType != XmlNodeType.Element)
                    continue;

                string name = reader.LocalName;

                if (string.Equals(name, "ComponentData", StringComparison.OrdinalIgnoreCase))
                {
                    inComponentData = true;
                    isInventory = false;
                    inventoryDepth = -1;
                }
                else if (inComponentData && !isInventory && reader.Depth == 2 && string.Equals(name, "TypeId", StringComparison.OrdinalIgnoreCase))
                {
                    isInventory = string.Equals(await reader.ReadElementContentAsStringAsync().ConfigureAwait(false), "MyInventoryBase", StringComparison.Ordinal);
                }
                else if (inComponentData && isInventory && inventoryDepth < 0 && reader.Depth == 2 && string.Equals(name, "Component", StringComparison.OrdinalIgnoreCase))
                {
                    inventoryDepth = reader.Depth;
                }
                else if (inventoryDepth >= 0 && reader.Depth > inventoryDepth)
                {
                    if (reader.Depth == inventoryDepth + 1 && string.Equals(name, "Volume", StringComparison.OrdinalIgnoreCase))
                    {
                        if (double.TryParse(await reader.ReadElementContentAsStringAsync().ConfigureAwait(false), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0)
                            volume += v;
                    }
                    else if (string.Equals(name, "Amount", StringComparison.OrdinalIgnoreCase))
                    {
                        double.TryParse(await reader.ReadElementContentAsStringAsync().ConfigureAwait(false), NumberStyles.Float, CultureInfo.InvariantCulture, out pendingAmount);
                    }
                    else if (string.Equals(name, "PhysicalContent", StringComparison.OrdinalIgnoreCase))
                    {
                        string? rawKind = reader.GetAttribute("type", xsiNs);
                        string? pendingKind = rawKind?.StartsWith("MyObjectBuilder_", StringComparison.Ordinal) == true ? rawKind["MyObjectBuilder_".Length..] : rawKind;
                        if (!reader.IsEmptyElement)
                        {
                            using XmlReader contentReader = reader.ReadSubtree();
                            await contentReader.ReadAsync().ConfigureAwait(false);
                            while (await contentReader.ReadAsync().ConfigureAwait(false))
                            {
                                if (contentReader.NodeType == XmlNodeType.Element && string.Equals(contentReader.LocalName, "SubtypeName", StringComparison.OrdinalIgnoreCase))
                                {
                                    string subtype = await contentReader.ReadElementContentAsStringAsync().ConfigureAwait(false);
                                    if (!string.IsNullOrWhiteSpace(pendingKind) && !string.IsNullOrWhiteSpace(subtype))
                                        (items ??= []).Add(new InventoryItemData { Kind = pendingKind, SubtypeId = subtype, Amount = pendingAmount });
                                        
                                    break;
                                }
                            }
                        }

                        pendingAmount = 0;
                        pendingKind = null;
                    }
                }
            }

            return (items, volume);
        }

        private static Bitmap LoadThumbnail(string imgPath)
        {
            using FileStream fs = new(imgPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: false);
            return Bitmap.DecodeToHeight(fs, ThumbnailMaxSize, BitmapInterpolationMode.HighQuality);
        }

        private static string NormalizeDirection(string? value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
                return fallback;

            if (value.Equals("Forward", StringComparison.OrdinalIgnoreCase))
                return "Forward";

            if (value.Equals("Backward", StringComparison.OrdinalIgnoreCase))
                return "Backward";

            if (value.Equals("Up", StringComparison.OrdinalIgnoreCase))
                return "Up";

            if (value.Equals("Down", StringComparison.OrdinalIgnoreCase))
                return "Down";

            if (value.Equals("Left", StringComparison.OrdinalIgnoreCase))
                return "Left";

            if (value.Equals("Right", StringComparison.OrdinalIgnoreCase))
                return "Right";

            return value;
        }

        public static void Clear()
        {
            if (Volatile.Read(ref _loading) != 0)
                throw new InvalidOperationException("Cannot clear while a load is in progress.");

            if (Blueprints is null)
                return;

            foreach (BlueprintData bp in Blueprints)
            {
                if (bp.Icon is IDisposable disposable && !ReferenceEquals(bp.Icon, _emptyBitmap))
                    disposable.Dispose();
            }

            Blueprints.Clear();
        }

        private static Task<ButtonResult> ShowMessageAsync(string title, string message, ButtonEnum buttons, Icon icon) =>
            Dispatcher.UIThread.InvokeAsync(() => MessageBoxManager.GetMessageBoxStandard(title, message, buttons, icon).ShowAsync());

        private static WriteableBitmap CreateEmptyBitmap()
        {
            WriteableBitmap bitmap = new(new PixelSize(1, 1), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
            using ILockedFramebuffer fb = bitmap.Lock();
            unsafe
            {
                *(uint*)fb.Address = 0x00000000;
            }

            return bitmap;
        }
    }
}