// -----------------------------------------------------------------------
// <copyright file="ConfigManager.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using SEUtilityTools.API.Yaml;

namespace SEUtilityTools.API.Helpers
{
    public static class ConfigManager
    {
        private static readonly string ConfigPath = Path.Combine(AppContext.BaseDirectory, "config.yml");
        
        private static readonly Lock _configLock = new();

        public static Config Config { get; set; } = new();

        public static void Init()
        {
            if (!File.Exists(ConfigPath))
            {
                SaveDefaultConfig();
            }
            else
            {
                LoadConfig();
            }

            if (MergeDefaults())
                SaveConfig();
        }

        public static void LoadConfig()
        {
            lock (_configLock)
            {
                if (!File.Exists(ConfigPath))
                {
                    SaveDefaultConfigCore();
                    return;
                }

                string text = File.ReadAllText(ConfigPath);
                if (string.IsNullOrWhiteSpace(text))
                {
                    SaveDefaultConfigCore();
                    return;
                }

                try
                {
                    Config = YamlConfig.Deserializer.Deserialize<Config>(text) ?? new();
                }
                catch (Exception ex)
                {
                    LogManager.Warn($"Failed to read config: {ex}");
                    SaveConfigLocked();
                }
            }
        }

        public static void SaveConfig()
        {
            lock (_configLock)
            {
                SaveConfigLocked();
            }
        }

        private static void SaveConfigLocked()
        {
            try
            {
                File.WriteAllText(ConfigPath, YamlConfig.Serializer.Serialize(Config));
            }
            catch (Exception ex)
            {
                LogManager.Warn($"Failed to save config: {ex}");
            }
        }

        public static void SaveDefaultConfig()
        {
            lock (_configLock)
            {
                SaveDefaultConfigCore();
            }
        }

        private static void SaveDefaultConfigCore()
        {
            if (!Directory.Exists(Config.SpaceEngineersDirectory))
            {
                Console.WriteLine("--------------------------------------------------");
                Console.WriteLine("The Space Engineers steam directory wasn't found!");
                Console.WriteLine($"Default: {Config.SpaceEngineersDirectory}");
                Console.Write("Please input the full directory (or press Enter to keep default): ");
                
                string? input = Console.ReadLine();
                
                if (!string.IsNullOrWhiteSpace(input))
                    Config.SpaceEngineersDirectory = input;
            }

            SaveConfigLocked();
        }

        public static bool MergeDefaults()
        {
            bool changed = false;
            Config defaults = new();

            foreach (PropertyInfo prop in typeof(Config).GetProperties())
            {
                if (!prop.CanRead || !prop.CanWrite)
                    continue;
                    
                object? current = prop.GetValue(Config);
                object? fallback = prop.GetValue(defaults);
                
                if (current == null && fallback != null)
                {
                    prop.SetValue(Config, fallback);
                    changed = true;
                }
            }

            return changed;
        }

        public static bool EnsureKey(string key, object defaultValue)
        {
            lock (_configLock)
            {
                PropertyInfo? prop = typeof(Config).GetProperty(key);
                if (prop == null || !prop.CanRead || !prop.CanWrite)
                    return false;

                if (prop.GetValue(Config) == null)
                {
                    prop.SetValue(Config, defaultValue);
                    SaveConfigLocked();
                    return true;
                }

                return false;
            }
        }
    }
}