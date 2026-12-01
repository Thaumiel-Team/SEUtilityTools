// -----------------------------------------------------------------------
// <copyright file="ImageConverter.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Collections.Concurrent;
using System.IO.Enumeration;
using System.Runtime.InteropServices;
using BCnEncoder.Decoder;
using BCnEncoder.Shared.ImageFiles;
using SkiaSharp;

namespace SEUtilityTools.API.Helpers
{
    public static class ImageConverter
    {
        private static readonly ConcurrentDictionary<string, string> _convertedImagePaths = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, Lazy<Task<bool>>> _pendingConversions = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ThreadLocal<BcDecoder> _decoder = new(() => new BcDecoder(), trackAllValues: true);
        private static readonly SemaphoreSlim _conversionGate = new(Math.Max(1, Environment.ProcessorCount));

        public static IReadOnlyDictionary<string, string> ConvertedImagePaths => _convertedImagePaths;

        public static async Task<bool> ConvertDdsToPngAsync(string ddsFilePath, string outputDir = "ConvertedIcons", CancellationToken ct = default)
        {
            try
            {
                if (!File.Exists(ddsFilePath))
                {
                    LogManager.Error($"DDS file not found: {ddsFilePath}");
                    return false;
                }

                string fileName = Path.GetFileNameWithoutExtension(ddsFilePath);
                string outputPath = Path.Combine(outputDir, $"{fileName}.png");

                if (IsUpToDate(ddsFilePath, outputPath))
                {
                    _convertedImagePaths[fileName] = outputPath;
                    return true;
                }

                Lazy<Task<bool>> lazyTask = _pendingConversions.GetOrAdd(ddsFilePath, _ => new Lazy<Task<bool>>(() => ConvertCoreAsync(fileName, ddsFilePath, outputDir, ct)));

                try
                {
                    return await lazyTask.Value.ConfigureAwait(false);
                }
                finally
                {
                    if (_pendingConversions.TryGetValue(ddsFilePath, out Lazy<Task<bool>>? current) && ReferenceEquals(current, lazyTask))
                        _pendingConversions.TryRemove(ddsFilePath, out _);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogManager.Error($"Failed to convert DDS file {ddsFilePath}: {ex.Message}");
                return false;
            }
        }

        private static async Task<bool> ConvertCoreAsync(string fileName, string ddsFilePath, string outputDir, CancellationToken ct)
        {
            Directory.CreateDirectory(outputDir);
            string outputPath = Path.Combine(outputDir, $"{fileName}.png");

            if (IsUpToDate(ddsFilePath, outputPath))
            {
                _convertedImagePaths[fileName] = outputPath;
                return true;
            }

            ct.ThrowIfCancellationRequested();

            await _conversionGate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await Task.Run(() =>
                {
                    using FileStream ddsStream = new(ddsFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: false);
                    DdsFile ddsFile = DdsFile.Load(ddsStream);
                    BCnEncoder.Shared.ColorRgba32[] pixels = _decoder.Value!.Decode(ddsFile);

                    int width = (int)ddsFile.header.dwWidth;
                    int height = (int)ddsFile.header.dwHeight;

                    ReadOnlySpan<byte> pixelBytes = MemoryMarshal.AsBytes(pixels.AsSpan());

                    SKImageInfo info = new(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);

                    using SKImage skImage = SKImage.FromPixelCopy(info, pixelBytes) ?? throw new InvalidOperationException("Failed to create SKImage from decoded pixels.");
                    using SKData encoded = skImage.Encode(SKEncodedImageFormat.Png, 100) ?? throw new InvalidOperationException("Failed to encode image to PNG.");

                    using FileStream outStream = new(outputPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: false);
                    encoded.SaveTo(outStream);
                }, ct).ConfigureAwait(false);
            }
            finally
            {
                _conversionGate.Release();
            }

            _convertedImagePaths[fileName] = outputPath;
            LogManager.Info($"Successfully converted '{fileName}' from DDS to PNG");
            return true;
        }

        public static async Task<int> ConvertDirectoryAsync(string directoryPath, string searchPattern = "*.dds", bool recursive = false, string outputDir = "ConvertedIcons", IProgress<int>? progress = null, CancellationToken ct = default)
        {
            try
            {
                if (!Directory.Exists(directoryPath))
                {
                    LogManager.Info($"DDS directory not found: {directoryPath}. Indexing existing PNGs from '{outputDir}'...");
                    return await IndexExistingPngsAsync(outputDir, ct).ConfigureAwait(false);
                }

                SearchOption searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                string[] ddsFiles = Directory.EnumerateFiles(directoryPath, "*", searchOption)
                    .Where(f => FileSystemName.MatchesSimpleExpression(searchPattern, Path.GetFileName(f), ignoreCase: true))
                    .ToArray();

                LogManager.Info($"Found {ddsFiles.Length} DDS files in '{directoryPath}'");

                if (ddsFiles.Length == 0)
                    return await IndexExistingPngsAsync(outputDir, ct).ConfigureAwait(false);

                Directory.CreateDirectory(outputDir);

                string[] toConvert = ddsFiles.Where(f =>
                {
                    string name = Path.GetFileNameWithoutExtension(f);
                    return !IsUpToDate(f, Path.Combine(outputDir, $"{name}.png"));
                }).ToArray();

                if (toConvert.Length == 0)
                {
                    LogManager.Info($"Skipping conversion: all {ddsFiles.Length} PNG(s) are up to date in '{outputDir}'.");
                    await IndexExistingPngsAsync(outputDir, ct).ConfigureAwait(false);
                    return 0;
                }

                int converted = 0;
                await Parallel.ForEachAsync(
                    toConvert,
                    new ParallelOptions
                    {
                        MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount),
                        CancellationToken = ct
                    },
                    async (ddsPath, token) =>
                    {
                        if (await ConvertDdsToPngAsync(ddsPath, outputDir, token).ConfigureAwait(false))
                            Interlocked.Increment(ref converted);

                        progress?.Report(converted);
                    }
                ).ConfigureAwait(false);

                LogManager.Info($"Converted {converted}/{toConvert.Length} DDS files.");
                return converted;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogManager.Error($"Failed to convert directory '{directoryPath}': {ex.Message}");
                return 0;
            }
        }

        private static bool IsUpToDate(string ddsFilePath, string outputPath)
        {
            if (!File.Exists(outputPath))
                return false;

            try
            {
                return File.GetLastWriteTimeUtc(outputPath) >= File.GetLastWriteTimeUtc(ddsFilePath);
            }
            catch
            {
                return false;
            }
        }

        private static Task<int> IndexExistingPngsAsync(string outputDir, CancellationToken ct)
        {
            if (!Directory.Exists(outputDir))
                return Task.FromResult(0);

            string[] pngFiles = Directory.GetFiles(outputDir, "*.png", SearchOption.TopDirectoryOnly);
            int count = 0;

            foreach (string pngPath in pngFiles)
            {
                ct.ThrowIfCancellationRequested();
                string fileName = Path.GetFileNameWithoutExtension(pngPath);
                if (_convertedImagePaths.TryAdd(fileName, pngPath))
                    count++;
            }

            if (count > 0)
                LogManager.Info($"Indexed {count} existing PNG(s) from '{outputDir}'.");

            return Task.FromResult(count);
        }

        public static byte[]? GetConvertedImage(string fileName)
        {
            if (_convertedImagePaths.TryGetValue(fileName, out string? path) && File.Exists(path))
            {
                try
                {
                    return File.ReadAllBytes(path);
                }
                catch (Exception ex)
                {
                    LogManager.Warn($"Failed to read image from disk '{path}': {ex.Message}");
                }
            }

            LogManager.Warn($"Converted image not found on disk: {fileName}");
            return null;
        }

        public static void ClearCache()
        {
            int count = _convertedImagePaths.Count;
            _convertedImagePaths.Clear();
            _pendingConversions.Clear();
            LogManager.Debug($"Cleared {count} image paths from index");
        }
    }
}