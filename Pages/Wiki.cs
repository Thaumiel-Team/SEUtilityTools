// -----------------------------------------------------------------------
// <copyright file="Wiki.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SEUtilityTools.API.Binary;
using SEUtilityTools.API.Helpers;
using SEUtilityTools.API.Interface;
using Icons = Optris.Icons.Avalonia;

namespace SEUtilityTools.Pages
{
    public class Wiki : API.Interface.Page
    {
        private static readonly Uri DefaultPage = new("https://spaceengineers.wiki.gg/wiki/Space_Engineers");
        private static readonly IBrush BackgroundBrush = new SolidColorBrush(Color.Parse("#0f0f0f"));
        private static readonly IBrush ToolbarBorderBrush = new SolidColorBrush(Color.Parse("#1e1e1e"));

        public class WikiData : PageData, IBinSerializable<WikiData>
        {
            public string Url { get; set; } = DefaultPage.AbsoluteUri;

            public override void Write(ref BinWriter writer) => writer.WriteString(Url);

            public static WikiData Read(ref BinReader reader) => new()
            {
                Url = reader.ReadString(),
            };
        }

        public WikiData Data { get; set; } = new();

        public override string PageName => nameof(Wiki);

        public override string Description => "Displays the Space Engineers wiki in an embedded web browser.";

        private NativeWebView? _web;
        private Window? _hostWindow;
        private Button? _backButton;
        private Button? _forwardButton;
        private string _persistedUrl = string.Empty;

        public override void OnClicked()
        {
            LogManager.Debug("Opened Wiki");

            WikiData? cached = DataManager.LoadData<WikiData>(this);
            if (cached is not null)
            {
                Data = cached;
                _persistedUrl = cached.Url;
                return;
            }

            WikiData? saved = LoadFromDisk();
            Data = saved ?? new WikiData();
            _persistedUrl = saved?.Url ?? string.Empty;
        }

        public override Control CreateContent()
        {
            _web = new NativeWebView
            {
                Source = GetSourceUri(Data.Url),
                Background = BackgroundBrush,
                UserAgent = "SEUtilityTools/1.0.0"
            };

            _web.NavigationCompleted += OnNavigationCompleted;
            _web.NewWindowRequested += OnNewWindowRequested;
            _web.AttachedToVisualTree += OnWebAttached;
            _web.DetachedFromVisualTree += OnWebDetached;

            Button backButton = CreateToolbarButton("fa-solid fa-arrow-left", "Back", GoBack);
            Button forwardButton = CreateToolbarButton("fa-solid fa-arrow-right", "Forward", GoForward);
            Button homeButton = CreateToolbarButton("fa-solid fa-house", "Wiki home", GoHome);
            _backButton = backButton;
            _forwardButton = forwardButton;

            Border toolbar = new()
            {
                Height = 44,
                Padding = new Thickness(10, 0),
                Background = BackgroundBrush,
                BorderBrush = ToolbarBorderBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 4,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        backButton,
                        forwardButton,
                        homeButton,
                    },
                },
            };

            Panel webHost = new()
            {
                Background = BackgroundBrush,
                Children =
                {
                    _web,
                },
            };

            Grid root = new()
            {
                RowDefinitions = new RowDefinitions("Auto,*"),
            };

            Grid.SetRow(toolbar, 0);
            Grid.SetRow(webHost, 1);
            root.Children.Add(toolbar);
            root.Children.Add(webHost);

            UpdateNavigationButtons();
            return root;
        }

        public override void OnClosed()
        {
            LogManager.Debug("Closed Wiki");

            _web?.Stop();
            Persist();
        }

        private void OnNavigationCompleted(object? sender, WebViewNavigationCompletedEventArgs e)
        {
            if (e.Request is not null && IsBrowsable(e.Request))
                Data.Url = e.Request.AbsoluteUri;

            UpdateNavigationButtons();
        }

        private static Button CreateToolbarButton(string icon, string toolTip, Action onClick)
        {
            Button button = new()
            {
                Width = 34,
                Height = 34,
                Padding = new Thickness(0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(6),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = new Cursor(StandardCursorType.Hand),
                Content = new Icons.Icon
                {
                    Value = icon,
                    FontSize = 14,
                    Foreground = new SolidColorBrush(Color.Parse("#a0a0a0")),
                },
            };

            ToolTip.SetTip(button, toolTip);
            AutomationProperties.SetName(button, toolTip);
            button.Click += (_, _) => onClick();
            return button;
        }

        private void GoBack()
        {
            if (_web?.GoBack() == true)
                UpdateNavigationButtons();
        }

        private void GoForward()
        {
            if (_web?.GoForward() == true)
                UpdateNavigationButtons();
        }

        private void GoHome() => _web?.Navigate(DefaultPage);

        private void UpdateNavigationButtons()
        {
            bool canGoBack = _web?.CanGoBack == true;
            bool canGoForward = _web?.CanGoForward == true;

            if (_backButton is not null)
            {
                _backButton.IsEnabled = canGoBack;
                _backButton.Opacity = canGoBack ? 1 : 0.35;
            }

            if (_forwardButton is not null)
            {
                _forwardButton.IsEnabled = canGoForward;
                _forwardButton.Opacity = canGoForward ? 1 : 0.35;
            }
        }

        private void OnNewWindowRequested(object? sender, WebViewNewWindowRequestedEventArgs e)
        {
            if (e.Request is null || !IsBrowsable(e.Request))
                return;

            e.Handled = true;
            _web?.Navigate(e.Request);
        }

        private void OnWebAttached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            _hostWindow?.Closing -= OnHostWindowClosing;
            _hostWindow = GetTopLevel(_web) as Window;
            _hostWindow?.Closing += OnHostWindowClosing;
        }

        private void OnWebDetached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            Persist();

            if (_hostWindow is null)
                return;

            _hostWindow.Closing -= OnHostWindowClosing;
            _hostWindow = null;
        }

        private void OnHostWindowClosing(object? sender, WindowClosingEventArgs e) => Persist();

        private void Persist()
        {
            if (_web?.Source is Uri source && IsBrowsable(source))
                Data.Url = source.AbsoluteUri;

            DataManager.SaveData(this, Data);

            if (string.Equals(Data.Url, _persistedUrl, StringComparison.Ordinal))
                return;

            try
            {
                BinSerializer.SerializeToFile(DataFilePath, Data);
                _persistedUrl = Data.Url;
            }
            catch (Exception ex)
            {
                LogManager.Warn($"Wiki: could not save the last visited page: {ex.Message}");
            }
        }

        private string DataFilePath => Path.Combine(AppContext.BaseDirectory, $"{PageName}-Data.bin");

        private WikiData? LoadFromDisk()
        {
            try
            {
                return BinSerializer.TryDeserializeFromFile<WikiData>(DataFilePath, out WikiData data) ? data : null;
            }
            catch (Exception ex)
            {
                LogManager.Warn($"Wiki: could not load the last visited page: {ex.Message}");
                return null;
            }
        }

        private static Uri GetSourceUri(string? url)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && IsBrowsable(uri))
                return uri;

            return DefaultPage;
        }

        private static bool IsBrowsable(Uri uri) =>
            uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
    }
}