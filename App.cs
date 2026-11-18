using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Optris.Icons.Avalonia;
using Optris.Icons.Avalonia.FontAwesome;
using SEUtilityTools.API.Helpers;
using SEUtilityTools.API.NET;

namespace SEUtilityTools
{
    public partial class App : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            IconProvider.Current.Register<FontAwesomeIconProvider>();

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.MainWindow = new MainWindow();
            }

            base.OnFrameworkInitializationCompleted();
            _ = InitializeAsync();
        }

        private static async Task InitializeAsync()
        {
            try
            {
                VersionRequest request = new();
                await Task.WhenAll(BlockManager.Init(), request.SendAsync()).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogManager.Error($"Initialization failed: {ex.Message}");
            }
        }
    }
}