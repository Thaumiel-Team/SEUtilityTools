// -----------------------------------------------------------------------
// <copyright file="MainWindow.axaml.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;
using SEUtilityTools.API.Enum;
using SEUtilityTools.API.Helpers;
using SEUtilityTools.API.Interface;
using SEUtilityTools.API.NET;
using SEUtilityTools.Pages;
using Icons = Optris.Icons.Avalonia;

namespace SEUtilityTools
{
    public partial class MainWindow : Window
    {
        private Rectangle? _activeIndicator;
        private API.Interface.Page? _activePage;
        private bool _sidebarVisible = true;
        private bool _isAnimating = false;
        private bool _isUpdating = false;

        private readonly Dictionary<string, bool> _groupOpen = new()
        {
            ["GPS"] = false
        };

        private readonly HashSet<string> _groupAnimating = [];

        private static double GroupExpandedHeight(int itemCount)
            => itemCount * 44.0 + Math.Max(0, itemCount - 1) * 4.0 + 8.0;

        public MainWindow()
        {
            InitializeComponent();
            NavigateTo(new Home(OpenPage), HomeIndicator);
            Opened += async (_, _) => await RefreshUpdateButtonAsync();
        }

        private async Task RefreshUpdateButtonAsync()
        {
            try
            {
                if (VersionRequest.Versions.Count == 0)
                {
                    VersionRequest request = new();
                    await request.SendRequestAsync();
                    updateBtn.IsVisible = VersionRequest.IsUpdateAvailable();
                }
            }
            catch (Exception ex)
            {
                LogManager.Warn($"Could not check for updates: {ex.Message}");
            }
        }

        private async void UpdateButtonClick(object? sender, RoutedEventArgs e)
        {
            if (_isUpdating)
                return;

            VersionInfo? latest = VersionRequest.GetLatestVersion();
            if (latest?.Version == null)
                return;

            bool proceed = await NotificationManager.ShowConfirmBlocking(
                $"Version {latest.Version} is available.\n\nThe application will restart automatically after the update.\n\nProceed?",
                "Update Available",
                yesText: "Yes",
                noText: "No"
            );

            if (!proceed)
                return;

            _isUpdating = true;
            updateBtn.IsEnabled = false;

            try
            {
                Progress<double> progress = new(p => LogManager.Info($"Update progress: {p:P0}"));
                await Updater.ApplyUpdateAsync(latest, progress);
            }
            catch (Exception ex)
            {
                LogManager.Error($"Update failed: {ex}");

                NotificationManager.Show($"Could not apply update:\n\n{ex.Message}", "Update Failed", NotificationSeverity.Warning, TimeSpan.FromSeconds(5));
                _isUpdating = false;
                updateBtn.IsEnabled = true;
            }
        }

        private async void HamburgerClick(object? sender, RoutedEventArgs e)
        {
            if (_isAnimating)
                return;
                
            _isAnimating = true;
            _sidebarVisible = !_sidebarVisible;

            double targetWidth = _sidebarVisible ? 240 : 0;

            Animation animation = new()
            {
                Duration = TimeSpan.FromMilliseconds(200),
                Easing = new CubicEaseInOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0d),
                        Setters =
                        {
                            new Setter(WidthProperty, sideBar.Width)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1d),
                        Setters =
                        {
                            new Setter(WidthProperty, targetWidth)
                        }
                    }
                }
            };

            await animation.RunAsync(sideBar);
            sideBar.Width = targetWidth;
            _isAnimating= false;
        }

        private async void GPSGroupClick(object? sender, RoutedEventArgs e) =>
            await ToggleGroupAsync("GPS", GPSContent, GPSChevron, itemCount: 1);

        private async Task ToggleGroupAsync(string key, Border content, Icons.Icon chevron, int itemCount)
        {
            if (_groupAnimating.Contains(key))
                return;

            _groupAnimating.Add(key);
            bool opening = !_groupOpen[key];
            _groupOpen[key] = opening;

            double expandedHeight = GroupExpandedHeight(itemCount);
            double fromHeight = opening ? 0.0 : expandedHeight;
            double toHeight = opening ? expandedHeight : 0.0;
            double fromAngle = opening ? 0.0 : 90.0;
            double toAngle = opening ? 90.0 : 0.0;

            Animation heightAnim = new()
            {
                Duration = TimeSpan.FromMilliseconds(220),
                Easing = new CubicEaseInOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0d),
                        Setters =
                        {
                            new Setter(HeightProperty, fromHeight)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1d),
                        Setters =
                        {
                            new Setter(HeightProperty, toHeight)
                        }
                    }
                }
            };

            RotateTransform rotateTransform = (RotateTransform)chevron.RenderTransform!;
            DateTime start = DateTime.UtcNow;
            TimeSpan duration = TimeSpan.FromMilliseconds(220);
            DispatcherTimer timer = new()
            {
                Interval = TimeSpan.FromMilliseconds(8)
            };

            timer.Tick += (s, _) =>
            {
                double t = Math.Clamp((DateTime.UtcNow - start).TotalMilliseconds / duration.TotalMilliseconds, 0, 1);
                rotateTransform.Angle = fromAngle + (toAngle - fromAngle) * (1 - Math.Pow(1 - t, 3));
                if (t >= 1)
                {
                    rotateTransform.Angle = toAngle;
                    ((DispatcherTimer)s!).Stop();
                }
            };

            timer.Start();
            await heightAnim.RunAsync(content);
            content.Height = toHeight;
            _groupAnimating.Remove(key);
        }

        private void NavigateTo(API.Interface.Page page, Rectangle indicator)
        {
            _activePage?.OnClosed();
            _activeIndicator?.IsVisible = false;
            indicator.IsVisible = true;
            _activeIndicator = indicator;
            _activePage = page;
            _activePage.OnClicked();
            _activePage.FillContent(contentArea);
        }

        private void HomeButtonClick(object? sender, RoutedEventArgs e) => OpenPage("Home");
        private void SettingsButtonClick(object? sender, RoutedEventArgs e) => OpenPage("Settings");
        private void BlueprintCalculatorButtonClick(object? sender, RoutedEventArgs e) => OpenPage("BlueprintCalculator");
        private void BlueprintCompareButtonClick(object? sender, RoutedEventArgs e) => OpenPage("BlueprintCompare");
        private void PowerCalculatorButtonClick(object? sender, RoutedEventArgs e) => OpenPage("PowerCalculator");
        private void ThrusterCalculatorButtonClick(object? sender, RoutedEventArgs e) => OpenPage("ThrusterCalculator");
        private void ServerQueryButtonClick(object? sender, RoutedEventArgs e) => OpenPage("ServerQuery");
        private void GPSTriangulatorButtonClick(object? sender, RoutedEventArgs e) => OpenPage("GPSTriangulator");
        private void WikiButtonClick(object? sender, RoutedEventArgs e) => OpenPage("Wiki");

        private void OpenPage(string pageName)
        {
            switch (pageName)
            {
                case "Home":
                    NavigateTo(new Home(OpenPage), HomeIndicator);
                    break;
                    
                case "BlueprintCalculator":
                    NavigateTo(new BlueprintCalculator(), BlueprintIndicator);
                    break;

                case "BlueprintCompare":
                    NavigateTo(new BlueprintCompare(), CompareIndicator);
                    break;

                case "PowerCalculator":
                    NavigateTo(new PowerCalculator(), PowerIndicator);
                    break;

                case "ThrusterCalculator":
                    NavigateTo(new ThrusterCalculator(), ThrusterIndicator);
                    break;

                case "ServerQuery":
                    NavigateTo(new ServerQuery(), ServerIndicator);
                    break;

                case "GPSTriangulator":
                    NavigateTo(new GPSTriangulator(), GpsIndicator);
                    break;

                case "Settings":
                    NavigateTo(new Settings(), SettingsIndicator);
                    break;

                case "Wiki":
                    NavigateTo(new Wiki(), WikiIndicator);
                    break;

                default:
                    throw new Exception($"No page with name '{pageName}' was found.");
            }
        }
    }
}