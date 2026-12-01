// -----------------------------------------------------------------------
// <copyright file="Home.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Icons = Optris.Icons.Avalonia;

namespace SEUtilityTools.Pages
{
    public class Home : API.Interface.Page
    {
        private readonly Action<string> _openPage;

        public Home(Action<string> openPage)
        {
            _openPage = openPage;
        }

        public override string PageName => "Home";
        public override string Description => "Landing page";

        public override Control CreateContent()
        {
            StackPanel header = new()
            {
                Margin = new Thickness(32, 32, 32, 0),
                Spacing = 6
            };

            header.Children.Add(new TextBlock
            {
                Text = "Welcome to SE Utility Tools",
                Foreground = Brushes.White,
                FontSize = 24,
                FontWeight = FontWeight.Bold
            });

            header.Children.Add(new TextBlock
            {
                Text = "A desktop utility suite for Space Engineers players.",
                Foreground = new SolidColorBrush(Color.Parse("#909090")),
                FontSize = 14
            });

            TextBlock sectionLabel = new()
            {
                Text = "QUICK ACCESS",
                Foreground = new SolidColorBrush(Color.Parse("#505050")),
                FontSize = 11,
                FontWeight = FontWeight.SemiBold,
                LetterSpacing = 0.5,
                Margin = new Thickness(32, 32, 32, 12)
            };

            WrapPanel cards = new()
            {
                Margin = new Thickness(24, 0, 24, 24),
                Orientation = Orientation.Horizontal
            };

            cards.Children.Add(BuildCard(
                "fa-cubes",
                "Blueprint Calculator",
                "Browse local blueprints and inspect PCU, block counts, and required materials.",
                "BlueprintCalculator"
            ));

            cards.Children.Add(BuildCard(
                "fa-code-compare",
                "Blueprint Compare",
                "Compare two blueprints side by side: PCU, blocks, mass and material cost deltas.",
                "BlueprintCompare"
            ));

            cards.Children.Add(BuildCard(
                "fa-bolt",
                "Power Calculator",
                "Balance reactors, batteries, solar and wind against idle and peak demand.",
                "PowerCalculator"
            ));

            cards.Children.Add(BuildCard(
                "fa-rocket",
                "Thruster Calculator",
                "Compute lift and hover capability from live planet gravity, atmosphere, and thruster data.",
                "ThrusterCalculator"
            ));

            cards.Children.Add(BuildCard(
                "fa-server",
                "Server Query",
                "Query any Space Engineers server for live players, slots, and session times.",
                "ServerQuery"
            ));

            cards.Children.Add(BuildCard(
                "fa-location-crosshairs",
                "GPS Triangulator",
                "Calculate a position from multiple GPS coordinates.",
                "GPSTriangulator"
            ));

            cards.Children.Add(BuildCard(
                "fa-gear",
                "Settings",
                "Configure your Space Engineers directory and app behavior.",
                "Settings"
            ));

            return new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = new StackPanel
                {
                    Children =
                    {
                        header,
                        sectionLabel,
                        cards
                    }
                }
            };
        }

        private Border BuildCard(string icon, string title, string description, string page)
        {
            Border card = new()
            {
                Width = 360,
                Margin = new Thickness(8),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(20, 18),
                Background = new SolidColorBrush(Color.Parse("#161616")),
                BorderBrush = new SolidColorBrush(Color.Parse("#252525")),
                BorderThickness = new Thickness(1),
                Cursor = new Cursor(StandardCursorType.Hand)
            };

            Grid headerRow = new()
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto")
            };

            Border iconBox = new()
            {
                Width = 44,
                Height = 44,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.Parse("#1a1a1a")),
                BorderBrush = new SolidColorBrush(Color.Parse("#2e2e2e")),
                BorderThickness = new Thickness(1),
                Child = new Icons.Icon
                {
                    Value = $"fa-solid {icon}",
                    FontSize = 18,
                    Foreground = new SolidColorBrush(Color.Parse("#4a9eff")),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };

            headerRow.Children.Add(iconBox);

            TextBlock titleTb = new()
            {
                Text = title,
                Foreground = Brushes.White,
                FontSize = 15,
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };

            Grid.SetColumn(titleTb, 1);
            headerRow.Children.Add(titleTb);

            Icons.Icon arrow = new()
            {
                Value = "fa-solid fa-chevron-right",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.Parse("#555555")),
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid.SetColumn(arrow, 2);
            headerRow.Children.Add(arrow);

            TextBlock descTb = new()
            {
                Text = description,
                Foreground = new SolidColorBrush(Color.Parse("#909090")),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18,
                Margin = new Thickness(0, 12, 0, 0)
            };

            card.Child = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    headerRow,
                    descTb
                }
            };

            card.PointerEntered += (_, _) => card.Background = new SolidColorBrush(Color.Parse("#1e1e1e"));
            card.PointerExited += (_, _) => card.Background = new SolidColorBrush(Color.Parse("#161616"));
            card.PointerPressed += (_, _) => _openPage(page);

            return card;
        }
    }
}