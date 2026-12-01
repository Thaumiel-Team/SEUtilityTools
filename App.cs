// -----------------------------------------------------------------------
// <copyright file="App.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Optris.Icons.Avalonia;
using Optris.Icons.Avalonia.FontAwesome;
using SEUtilityTools.API.Helpers;

namespace SEUtilityTools
{
    public partial class App : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            IconProvider.Current.Register<FontAwesomeIconProvider>();

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                desktop.MainWindow = new MainWindow();

            base.OnFrameworkInitializationCompleted();
            _ = InitializeAsync();
        }

        private static async Task InitializeAsync()
        {
            try
            {
                await Task.WhenAll(BlockManager.Init()).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogManager.Error($"Initialization failed: {ex.Message}");
            }
        }
    }
}