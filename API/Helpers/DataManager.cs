// -----------------------------------------------------------------------
// <copyright file="DataManager.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Collections.Concurrent;
using SEUtilityTools.API.Binary;
using SEUtilityTools.API.Interface;

namespace SEUtilityTools.API.Helpers
{
    internal class DataManager
    {
        /// <summary>
        /// The dictionary that holds the data for each page. The key is the page, and the value is the binary data for that page.
        /// </summary>
        public static ConcurrentDictionary<string, PageData> DataByPage { get; private set; } = [];

        /// <summary>
        /// This will overwrite any existing data for the page. The data must be a class that inherits from PageData, and it will be serialized to binary before being saved in the dictionary.
        /// </summary>
        /// <typeparam name="T">The PageData derived type to serialize into binary</typeparam>
        /// <param name="page">The <see cref="Page"/> to be added to the <see cref="DataByPage"/> dictionary as the key.</param>
        /// <param name="data">The <see cref="PageData"/> to be added to the <see cref="DataByPage"/> dictionary as the value.</param>
        public static void SaveData<T>(Page page, T data) where T : PageData
        {
            if (!DataByPage.TryAdd(page.PageName, data))
                DataByPage[page.PageName] = data;
        }

        /// <summary>
        /// Loads the data associated with the specified page into an instance of the given PageData derived type.
        /// </summary>
        /// <typeparam name="T">The PageData derived type to deserialize the binary data into.</typeparam>
        /// <param name="page">The page whose associated binary content is loaded and deserialized.</param>
        /// <returns>An instance of T if data exists and deserialization succeeds otherwise, null.</returns>
        public static T? LoadData<T>(Page page) where T : PageData
        {
            T? data = null;
            if (DataByPage.TryGetValue(page.PageName, out PageData? pageData))
                data = pageData as T;

            return data;
        }

        /// <summary>
        /// Saves the Page´s PageData to a binary file asynchronously.
        /// </summary>
        /// <param name="page">The page that will be saved to a file.</param>
        /// <param name="filename">The name of the file to be saved.</param>
        /// <param name="path">The directory the file will be saved in.</param>
        /// <returns>True if saved successfully otherwise false.</returns>
        public static async Task<bool> SaveToFileAsync(Page page, string filename, string path)
        {

            if (!DataByPage.TryGetValue(page.PageName, out var data))
                return false;

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            await File.WriteAllBytesAsync(Path.Combine(path, filename), data.ToBytes());
            return true;
        }

        /// <summary>
        /// Saves the Page´s PageData to a binary file asynchronously.
        /// </summary>
        /// <param name="page">The page that will be saved to a file.</param>
        /// <param name="filename">The name of the file to be saved.</param>
        /// <returns>True if saved successfully otherwise false.</returns>
        public static async Task<bool> SaveToFileAsync(Page page, string filename)
            => await SaveToFileAsync(page, filename, AppContext.BaseDirectory);

        /// <summary>
        /// Saves the Page´s PageData to a binary file asynchronously.
        /// </summary>
        /// <param name="page">The page that will be saved to a file.</param>
        /// <returns>True if saved successfully otherwise false.</returns>
        public static async Task<bool> SaveToFileAsync(Page page)
            => await SaveToFileAsync(page, $"{page.PageName}-Data.bin", AppContext.BaseDirectory);

        /// <summary>
        /// Saves the Page´s PageData to a binary file synchronously.
        /// </summary>
        /// <param name="page">The page that will be saved to a file.</param>
        /// <param name="filename">The name of the file to be saved.</param>
        /// <param name="path">The directory the file will be saved in.</param>
        /// <returns>True if saved successfully otherwise false.</returns>
        public static bool SaveToFile(Page page, string filename, string path)
        {
            if (!DataByPage.TryGetValue(page.PageName, out var data))
                return false;

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            File.WriteAllBytes(Path.Combine(path, filename), data.ToBytes());
            return true;
        }

        /// <summary>
        /// Saves the Page´s PageData to a binary file synchronously.
        /// </summary>
        /// <param name="page">The page that will be saved to a file.</param>
        /// <param name="filename">The name of the file to be saved.</param>
        /// <returns>True if saved successfully otherwise false.</returns>
        public static bool SaveToFile(Page page, string filename)
            => SaveToFile(page, filename, AppContext.BaseDirectory);

        /// <summary>
        /// Saves the Page´s PageData to a binary file synchronously.
        /// </summary>
        /// <param name="page">The page that will be saved to a file.</param>
        /// <returns>True if saved successfully otherwise false.</returns>
        public static bool SaveToFile(Page page)
            => SaveToFile(page, $"{page.PageName}-Data.bin", AppContext.BaseDirectory);

        /// <summary>
        /// Loads a PageData derived type from a binary file asynchronously.
        /// </summary>
        /// <typeparam name="T">The PageData derived type to deserialize the binary file into.</typeparam>
        /// <param name="filename">The name of the file to load.</param>
        /// <param name="path">The directory the file will be loaded from.</param>
        /// <returns>An instance of T if the file exists and deserialization succeeds, otherwise null.</returns>
        public static async Task<T?> LoadFromFileAsync<T>(string filename, string path) where T : PageData, IBinSerializable<T>, ILegacyBinSerializable<T>, new()
        {
            string fullPath = Path.Combine(path, filename);
            if (!File.Exists(fullPath))
                return null;

            try
            {
                byte[] bytes = await File.ReadAllBytesAsync(fullPath);
                return PageData.FromBytes<T>(bytes);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Loads a PageData derived type from a binary file asynchronously.
        /// </summary>
        public static Task<T?> LoadFromFileAsync<T>(string filename) where T : PageData, IBinSerializable<T>, ILegacyBinSerializable<T>, new()
            => LoadFromFileAsync<T>(filename, AppContext.BaseDirectory);

        /// <summary>
        /// Loads a PageData derived type from a binary file asynchronously.
        /// </summary>
        public static Task<T?> LoadFromFileAsync<T>(Page page) where T : PageData, IBinSerializable<T>, ILegacyBinSerializable<T>, new()
            => LoadFromFileAsync<T>($"{page.PageName}-Data.bin", AppContext.BaseDirectory);

        /// <summary>
        /// Loads a PageData derived type from a binary file synchronously.
        /// </summary>
        public static T? LoadFromFile<T>(string filename, string path) where T : PageData, IBinSerializable<T>, ILegacyBinSerializable<T>, new()
        {
            string fullPath = Path.Combine(path, filename);
            if (!File.Exists(fullPath))
                return null;

            try
            {
                return PageData.FromBytes<T>(File.ReadAllBytes(fullPath));
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Loads a PageData derived type from a binary file synchronously.
        /// </summary>
        public static T? LoadFromFile<T>(string filename) where T : PageData, IBinSerializable<T>, ILegacyBinSerializable<T>, new()
            => LoadFromFile<T>(filename, AppContext.BaseDirectory);

        /// <summary>
        /// Loads a PageData derived type from a binary file synchronously.
        /// </summary>
        public static T? LoadFromFile<T>(Page page) where T : PageData, IBinSerializable<T>, ILegacyBinSerializable<T>, new()
            => LoadFromFile<T>($"{page.PageName}-Data.bin", AppContext.BaseDirectory);
    }
}