// -----------------------------------------------------------------------
// <copyright file="Program.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using Avalonia;
using SEUtilityTools.API.Helpers;
using SEUtilityTools.API.Yaml;
using System.Runtime.InteropServices;
using ImageConverter = SEUtilityTools.API.Helpers.ImageConverter;

namespace SEUtilityTools;

static class Program
{
#if WINDOWS
    [DllImport("kernel32.dll")] private static extern bool AllocConsole();
    [DllImport("kernel32.dll")] private static extern bool AttachConsole(int dwProcessId);
    [DllImport("kernel32.dll")] private static extern IntPtr GetConsoleWindow();
    private const int ATTACH_PARENT_PROCESS = -1;
#endif

    public static readonly Version Version = new(1, 2, 0);
    public static event Action? ApplicationStart;
    public static Config Config => ConfigManager.Config;

    [STAThread]
    public static void Main(string[] args)
    {
        if (CrashWatchdog.IsWatchdogArgs(args))
        {
            Environment.ExitCode = CrashWatchdog.RunWatchdogAsync(args).GetAwaiter().GetResult();
            return;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, ev) =>
        {
            Exception ex = ev.ExceptionObject as Exception ?? new Exception("Unknown unhandled exception.");
            CrashWatchdog.HandleFatalException(ex, "AppDomain.UnhandledException");
        };

        TaskScheduler.UnobservedTaskException += (_, ev) =>
        {
            LogManager.Error($"Unobserved task exception: {ev.Exception}");
            ev.SetObserved();
        };

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            CrashWatchdog.MarkCleanShutdown();
            try { LogManager.SaveLogs(); } catch { }
        };

        CrashWatchdog.StartForCurrentProcess();
        LogManager.InitSessionLog();

        if (CrashWatchdog.WatchdogProcessId > 0)
            LogManager.Info($"Crash watchdog started (pid {CrashWatchdog.WatchdogProcessId}).");

        YamlConfig.Init();
        ConfigManager.Init();

        if (args.Contains("--console") || Config.Debug)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
#if WINDOWS
                if (!AttachConsole(ATTACH_PARENT_PROCESS))
                    AllocConsole();
#endif
            }

            LogManager.Info("Console started, showing logs...");
        }


        if (Config.ConvertIconsOnStart)
        {
            Task.WhenAll(
                ImageConverter.ConvertDirectoryAsync(Path.Combine(Config.SpaceEngineersDirectory, "Content", "Textures", "GUI", "Icons", "Cubes")),
                ImageConverter.ConvertDirectoryAsync(Path.Combine(Config.SpaceEngineersDirectory, "Content", "Textures", "GUI", "Icons", "component"), outputDir: "ConvertedComponents"))
                .GetAwaiter()
                .GetResult();
        }

        AppBuilder appBuilder = BuildAvaloniaApp();
        appBuilder.StartWithClassicDesktopLifetime(args);

        ApplicationStart?.Invoke();
        CrashWatchdog.MarkCleanShutdown();
        LogManager.SaveLogs();
    }

    private static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}