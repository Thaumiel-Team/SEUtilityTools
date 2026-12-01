// -----------------------------------------------------------------------
// <copyright file="ThrusterCalculator.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SEUtilityTools.API.Binary;
using SEUtilityTools.API.Data;
using SEUtilityTools.API.Helpers;
using SEUtilityTools.API.Interface;
using SkiaSharp;

namespace SEUtilityTools.Pages
{
    public class ThrusterCalculator : API.Interface.Page
    {
        public class CalculatorData : PageData, IBinSerializable<CalculatorData>, ILegacyBinSerializable<CalculatorData>
        {
            public string ShipMassKg { get; set; } = "100000";
            public string SelectedPlanet { get; set; } = string.Empty;
            public string AltitudeMeters { get; set; } = "0";
            public string DiameterMeters { get; set; } = string.Empty;
            public string FalloffPower { get; set; } = string.Empty;
            public string SelectedBlueprint { get; set; } = string.Empty;
            public int CargoMode { get; set; }
            public string CargoManualKg { get; set; } = string.Empty;
            public string CargoItem { get; set; } = string.Empty;
            public Dictionary<string, string> ThrusterCounts { get; set; } = [];

            public override void Write(ref BinWriter writer)
            {
                writer.WriteString(ShipMassKg);
                writer.WriteString(SelectedPlanet);
                writer.WriteString(AltitudeMeters);
                writer.WriteString(DiameterMeters);
                writer.WriteString(FalloffPower);
                writer.WriteString(SelectedBlueprint);
                writer.WriteInt32(CargoMode);
                writer.WriteString(CargoManualKg);
                writer.WriteString(CargoItem);

                writer.WriteInt32(ThrusterCounts.Count);
                foreach ((string key, string value) in ThrusterCounts)
                {
                    writer.WriteString(key);
                    writer.WriteString(value);
                }
            }

            public static CalculatorData Read(ref BinReader reader)
            {
                string shipMassKg = reader.ReadString();
                string selectedPlanet = reader.ReadString();
                string altitudeMeters = reader.ReadString();
                string diameterMeters = reader.ReadString();
                string falloffPower = reader.ReadString();
                string selectedBlueprint = reader.ReadString();
                int cargoMode = reader.ReadInt32();
                string cargoManualKg = reader.ReadString();
                string cargoItem = reader.ReadString();

                return new CalculatorData
                {
                    ShipMassKg = shipMassKg,
                    SelectedPlanet = selectedPlanet,
                    AltitudeMeters = altitudeMeters,
                    DiameterMeters = diameterMeters,
                    FalloffPower = falloffPower,
                    SelectedBlueprint = selectedBlueprint,
                    CargoMode = cargoMode,
                    CargoManualKg = cargoManualKg,
                    CargoItem = cargoItem,
                    ThrusterCounts = BinCollections.ReadStringDictionary(ref reader),
                };
            }

            public static CalculatorData ReadLegacy(Dictionary<string, object?> members) => new()
            {
                ShipMassKg = LegacyValues.GetString(members, "ShipMassKg", "100000"),
                SelectedPlanet = LegacyValues.GetString(members, "SelectedPlanet"),
                AltitudeMeters = LegacyValues.GetString(members, "AltitudeMeters", "0"),
                DiameterMeters = LegacyValues.GetString(members, "DiameterMeters"),
                FalloffPower = LegacyValues.GetString(members, "FalloffPower"),
                SelectedBlueprint = LegacyValues.GetString(members, "SelectedBlueprint"),
                CargoMode = LegacyValues.GetInt32(members, "CargoMode"),
                CargoManualKg = LegacyValues.GetString(members, "CargoManualKg"),
                CargoItem = LegacyValues.GetString(members, "CargoItem"),
                ThrusterCounts = LegacyValues.GetStringDictionary(members, "ThrusterCounts"),
            };
        }

        public CalculatorData Data { get; set; } = new();

        public override string PageName => nameof(ThrusterCalculator);
        public override string Description => "Thruster calculator page";

        private const double G = 9.81;

        private ComboBox? _planetBox;
        private ComboBox? _blueprintBox;
        private Button? _blueprintLoadBtn;
        private TextBlock? _blueprintInfo;
        private ComboBox? _cargoModeBox;
        private TextBox? _cargoManualBox;
        private ComboBox? _cargoItemBox;
        private Border? _cargoManualRow;
        private Border? _cargoItemRow;
        private TextBlock? _cargoInfo;
        private double _hullKg = double.NaN;
        private double _containerM3;
        private double _storedM3;
        private int _bpUpThrusters;
        private int _bpThrusters;
        private int _bpGrids;
        private bool _bpCountsFilled;
        private TextBox? _massBox;
        private TextBox? _altitudeBox;
        private TextBox? _diameterBox;
        private Button? _diameterDefaultBtn;
        private TextBox? _falloffBox;
        private WrapPanel? _atmoPills;
        private TextBlock? _atmoResult;
        private TextBlock? _atmoFormula;
        private WrapPanel? _gravityPills;
        private TextBlock? _gravityResult;
        private TextBlock? _gravityFormula;
        private StackPanel? _thrusterRows;
        private WrapPanel? _resultPills;
        private TextBlock? _verdict;
        private Image? _hoverChart;
        private Image? _densityChart;
        private TextBlock? _hoverCaption;
        private TextBlock? _densityCaption;
        private bool _updating;
        private bool _rebuildingRows;
        private CancellationTokenSource? _loadCts;
        private CancellationTokenSource? _chartsCts;
        private Border? _heroCard;
        private Border? _heroBadge;
        private TextBlock? _heroGlyph;
        private ProgressBar? _twrBar;
        private TextBlock? _twrText;
        private TextBlock? _thrusterSummary;
        private TextBox? _thrusterSearchBox;
        private ComboBox? _thrusterTypeBox;
        private ComboBox? _thrusterGridBox;
        private CheckBox? _thrusterOnlyUsedBox;
        private readonly Dictionary<string, TextBlock> _rowDetailBoxes = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TextBlock> _rowTotalBoxes = new(StringComparer.OrdinalIgnoreCase);

        private record ThrusterGroup(string Key, string CubeSize, string ThrusterType, double Force, ThrusterSpec Representative, int Variants);

        public override Control CreateContent()
        {
            StackPanel body = new()
            {
                Margin = new Thickness(28, 24, 28, 24),
                Spacing = 0
            };

            StackPanel headerPanel = new() { Margin = new Thickness(0, 0, 0, 16) };
            headerPanel.Children.Add(new TextBlock
            {
                Text = "Thruster Calculator",
                Foreground = Brushes.White,
                FontSize = 22,
                FontWeight = FontWeight.Bold
            });
            headerPanel.Children.Add(new TextBlock
            {
                Text = "1. Select the vessel    2. Select the environment    3. Enter the downward thrusters",
                Foreground = new SolidColorBrush(Color.Parse("#707070")),
                FontSize = 13,
                Margin = new Thickness(0, 4, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            body.Children.Add(headerPanel);

            body.Children.Add(BuildHeroCard());

            Grid inputs = new()
            {
                ColumnDefinitions = new ColumnDefinitions("*,*")
            };
            StackPanel left = new() { Spacing = 0, Margin = new Thickness(0, 0, 8, 0) };
            left.Children.Add(BuildShipSection());
            StackPanel right = new() { Spacing = 0, Margin = new Thickness(8, 0, 0, 0) };
            right.Children.Add(BuildEnvironmentSection());
            Grid.SetColumn(left, 0);
            Grid.SetColumn(right, 1);
            inputs.Children.Add(left);
            inputs.Children.Add(right);
            body.Children.Add(inputs);

            body.Children.Add(BuildThrustersSection());
            body.Children.Add(BuildGraphsSection());

            RefreshPlanetBox();
            RefreshBlueprintBox();
            RefreshCargoItems();
            RefreshBlueprintBasis();
            RebuildThrusterRows();
            UpdateAll();
            _ = LoadDataAsync();

            return new Panel
            {
                Background = new SolidColorBrush(Color.Parse("#0f0f0f")),
                Children =
                {
                    new ScrollViewer
                    {
                        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                        Content = body
                    }
                }
            };
        }

        private static void EnsureLoaded()
        {
            if (!PlanetManager.IsLoaded)
                PlanetManager.Reload();

            if (!ThrusterManager.IsLoaded)
                ThrusterManager.Reload();

            if (!ComponentManager.IsLoaded)
                ComponentManager.Reload();
        }

        private async Task LoadDataAsync()
        {
            _loadCts?.Cancel();
            _loadCts?.Dispose();
            CancellationTokenSource cts = new();
            _loadCts = cts;
            CancellationToken ct = cts.Token;

            try
            {
                if (!PlanetManager.IsLoaded || !ThrusterManager.IsLoaded || !ComponentManager.IsLoaded)
                {
                    await Task.WhenAll(
                        PlanetManager.ReloadAsync(ct),
                        ThrusterManager.ReloadAsync(ct),
                        ComponentManager.ReloadAsync(ct)).ConfigureAwait(false);
                }

                ct.ThrowIfCancellationRequested();

                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (ct.IsCancellationRequested)
                        return;

                    RefreshPlanetBox();
                    RefreshBlueprintBox();
                    RefreshCargoItems();
                    RefreshBlueprintBasis();
                    RebuildThrusterRows();
                    UpdateAll();
                }, DispatcherPriority.Background);
            }
            catch (OperationCanceledException) { /* superseded or page closed */ }
            catch (Exception ex)
            {
                LogManager.Warn($"ThrusterCalculator: background load failed: {ex.Message}");
            }
        }

        private static TextBlock FieldLabel(string text) => new()
        {
            Text = text,
            Foreground = new SolidColorBrush(Color.Parse("#909090")),
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 6)
        };

        private static TextBlock HintText(string text) => new()
        {
            Text = text,
            Foreground = new SolidColorBrush(Color.Parse("#505050")),
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0)
        };

        private static Border FieldBlock(string label, Control editor, string? hint = null)
        {
            StackPanel stack = new()
            {
                Spacing = 0,
                Margin = new Thickness(0, 0, 0, 12),
                Children = { FieldLabel(label), editor }
            };

            if (hint is not null)
                stack.Children.Add(HintText(hint));

            return new Border { Child = stack };
        }

        private static Border SectionCard(string title, string subtitle, Control content)
        {
            StackPanel inner = new() { Spacing = 0 };
            inner.Children.Add(new TextBlock
            {
                Text = title,
                Foreground = Brushes.White,
                FontSize = 14,
                FontWeight = FontWeight.SemiBold
            });
            inner.Children.Add(new TextBlock
            {
                Text = subtitle,
                Foreground = new SolidColorBrush(Color.Parse("#707070")),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 14)
            });
            inner.Children.Add(content);
            return new Border
            {
                Background = new SolidColorBrush(Color.Parse("#161616")),
                BorderBrush = new SolidColorBrush(Color.Parse("#252525")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(18),
                Margin = new Thickness(0, 0, 0, 16),
                Child = inner
            };
        }

        private Border BuildHeroCard()
        {
            _heroBadge = new Border
            {
                Width = 44,
                Height = 44,
                CornerRadius = new CornerRadius(22),
                Background = new SolidColorBrush(Color.Parse("#252525")),
                VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock
                {
                    Text = "?",
                    Foreground = new SolidColorBrush(Color.Parse("#909090")),
                    FontSize = 20,
                    FontWeight = FontWeight.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            _heroGlyph = (_heroBadge.Child as TextBlock)!;

            _verdict = new TextBlock
            {
                Text = "Enter the vessel mass and thruster counts to calculate hover capability.",
                Foreground = Brushes.White,
                FontSize = 16,
                FontWeight = FontWeight.SemiBold,
                TextWrapping = TextWrapping.Wrap
            };
            _resultPills = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };

            _twrBar = new ProgressBar
            {
                Minimum = 0,
                Maximum = 2,
                Value = 0,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = new SolidColorBrush(Color.Parse("#2a2a2a")),
                Foreground = new SolidColorBrush(Color.Parse("#4a9eff")),
                Margin = new Thickness(0, 10, 0, 0)
            };
            _twrText = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.Parse("#909090")),
                FontSize = 12,
                Margin = new Thickness(0, 6, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };

            StackPanel middle = new() { Spacing = 0 };
            middle.Children.Add(_verdict);
            middle.Children.Add(_resultPills);
            middle.Children.Add(_twrBar);
            middle.Children.Add(_twrText);

            Grid grid = new() { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            Grid.SetColumn(_heroBadge, 0);
            Grid.SetColumn(middle, 1);
            middle.Margin = new Thickness(14, 0, 0, 0);
            grid.Children.Add(_heroBadge);
            grid.Children.Add(middle);

            _heroCard = new Border
            {
                Background = new SolidColorBrush(Color.Parse("#161616")),
                BorderBrush = new SolidColorBrush(Color.Parse("#2e2e2e")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(18),
                Margin = new Thickness(0, 0, 0, 16),
                Child = grid
            };
            return _heroCard;
        }

        private void SetHero(bool? canHover, string verdict, string twrLine, double twr, string badgeGlyph)
        {
            _verdict?.Text = verdict;
            _twrText?.Text = twrLine;
            _twrBar?.Value = Math.Clamp(double.IsNaN(twr) ? 0 : twr, 0, 2);
            _heroGlyph?.Text = badgeGlyph;
            if (_heroCard is null || _heroBadge is null || _heroGlyph is null || _twrBar is null || _verdict is null)
                return;

            string border, badgeBg, glyphFg, barFg;
            if (canHover is null)
            {
                border = "#2e2e2e"; badgeBg = "#252525"; glyphFg = "#909090"; barFg = "#4a9eff";
            }
            else if (canHover.Value)
            {
                border = "#1f5c38"; badgeBg = "#12351f"; glyphFg = "#4ade80"; barFg = "#4ade80";
            }
            else
            {
                border = "#6b2530"; badgeBg = "#3b141b"; glyphFg = "#f87171"; barFg = "#f87171";
            }

            _heroCard.BorderBrush = new SolidColorBrush(Color.Parse(border));
            _heroBadge.Background = new SolidColorBrush(Color.Parse(badgeBg));
            _heroGlyph.Foreground = new SolidColorBrush(Color.Parse(glyphFg));
            _twrBar.Foreground = new SolidColorBrush(Color.Parse(barFg));
            _verdict.Foreground = canHover is null ? new SolidColorBrush(Color.Parse("#c0c0c0")) : Brushes.White;
        }

        private Border BuildShipSection()
        {
            _massBox = NumberBox(Data.ShipMassKg, "e.g. 100000");

            _blueprintBox = StyledComboBox();
            _blueprintBox.SelectionChanged += (_, _) =>
            {
                if (_updating)
                    return;

                ApplyBlueprintMass();
                UpdateAll();
            };

            _blueprintLoadBtn = SecondaryButton("Load");
            _blueprintLoadBtn.Click += async (_, _) => await LoadBlueprintsAsync();

            Grid blueprintEditor = new()
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto")
            };

            Grid.SetColumn(_blueprintBox, 0);
            Grid.SetColumn(_blueprintLoadBtn, 1);
            _blueprintLoadBtn.Margin = new Thickness(8, 0, 0, 0);
            blueprintEditor.Children.Add(_blueprintBox);
            blueprintEditor.Children.Add(_blueprintLoadBtn);

            _blueprintInfo = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.Parse("#909090")),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0)
            };

            _cargoModeBox = StyledComboBox();
            _cargoModeBox.ItemsSource = new List<string> { "No cargo - hull mass only", "Use cargo stored in the blueprint", "Enter cargo mass manually", "Simulate full cargo holds" };
            _cargoModeBox.SelectedIndex = Data.CargoMode is >= 0 and <= 3 ? Data.CargoMode : 0;
            _cargoModeBox.SelectionChanged += (_, _) =>
            {
                if (_updating)
                    return;

                UpdateCargoVisibility();
                RecomputeTotal();
                UpdateAll();
            };

            _cargoManualBox = NumberBox(Data.CargoManualKg, "cargo mass in kg");
            _cargoManualBox.TextChanged += (_, _) =>
            {
                if (_updating)
                    return;

                RecomputeTotal();
            };

            _cargoItemBox = StyledComboBox();
            _cargoItemBox.SelectionChanged += (_, _) =>
            {
                if (_updating)
                    return;

                RecomputeTotal();
                UpdateAll();
            };

            _cargoManualRow = new Border
            {
                Child = FieldBlock("Cargo mass (kg)", _cargoManualBox)
            };

            _cargoItemRow = new Border
            {
                Child = FieldBlock("Fill all cargo holds with", _cargoItemBox)
            };

            _cargoInfo = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.Parse("#909090")),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0)
            };

            UpdateCargoVisibility();

            StackPanel content = new() { Spacing = 0 };
            content.Children.Add(FieldBlock("Blueprint - completes mass and thrusters automatically", blueprintEditor, "Optional. Alternatively, enter the mass manually."));
            content.Children.Add(_blueprintInfo);
            content.Children.Add(new Border { Height = 6 });
            content.Children.Add(FieldBlock("Vessel mass (kg), including cargo", _massBox, "In Space Engineers: pilot the vessel and open the Info tab to view its mass."));
            content.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#1e1e1e")),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 4, 0, 0),
                Child = new StackPanel
                {
                    Spacing = 0,
                    Children =
                    {
                        FieldLabel("Cargo"),
                        _cargoModeBox,
                        _cargoManualRow,
                        _cargoItemRow,
                        _cargoInfo
                    }
                }
            });
            return SectionCard("1. Vessel", "Specify the vessel mass.", content);
        }

        private void UpdateCargoVisibility()
        {
            if (_cargoManualRow is null || _cargoItemRow is null)
                return;

            int mode = _cargoModeBox?.SelectedIndex ?? 0;
            _cargoManualRow.IsVisible = mode == 2;
            _cargoItemRow.IsVisible = mode == 3;
        }

        private Border BuildEnvironmentSection()
        {
            _planetBox = StyledComboBox();
            _planetBox.SelectionChanged += (_, _) =>
            {
                if (_updating)
                    return;

                ApplyPlanetDefaults();
                UpdateAll();
            };

            _altitudeBox = NumberBox(Data.AltitudeMeters, "0 = surface");
            _diameterBox = NumberBox(Data.DiameterMeters, "Meters (for example 120000)");
            _falloffBox = NumberBox(Data.FalloffPower, "Empty = value from game data");

            _diameterDefaultBtn = SecondaryButton("Restore Default", small: true);
            _diameterDefaultBtn.Click += (_, _) => ApplyDefaultDiameter();

            Grid diameterEditor = new()
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto")
            };

            Grid.SetColumn(_diameterBox, 0);
            Grid.SetColumn(_diameterDefaultBtn, 1);
            _diameterDefaultBtn.Margin = new Thickness(8, 0, 0, 0);
            diameterEditor.Children.Add(_diameterBox);
            diameterEditor.Children.Add(_diameterDefaultBtn);

            StackPanel altitudePresets = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Margin = new Thickness(0, 8, 0, 0)
            };
            foreach ((string label, string value) in new[] { ("Surface", "0"), ("1 km", "1000"), ("5 km", "5000"), ("10 km", "10000") })
            {
                Button preset = SecondaryButton(label, small: true);
                preset.Click += (_, _) =>
                {
                    _altitudeBox?.Text = value;
                };
                altitudePresets.Children.Add(preset);
            }

            StackPanel altitudeBlock = new() { Spacing = 0, Margin = new Thickness(0, 0, 0, 12) };
            altitudeBlock.Children.Add(FieldLabel("Altitude above the surface (m)"));
            if (_altitudeBox is not null)
                altitudeBlock.Children.Add(_altitudeBox);
            altitudeBlock.Children.Add(altitudePresets);
            altitudeBlock.Children.Add(HintText("0 m corresponds to the surface. Air density and gravity decrease with altitude."));

            Expander advanced = new()
            {
                Header = "Advanced planetary settings",
                IsExpanded = false,
                Background = Brushes.Transparent,
                Foreground = new SolidColorBrush(Color.Parse("#909090")),
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            StackPanel advancedContent = new() { Spacing = 0, Margin = new Thickness(0, 8, 0, 0) };
            advancedContent.Children.Add(FieldBlock("Planetary diameter (m)", diameterEditor, "Completed automatically from game data. Modify only for custom planets."));
            advancedContent.Children.Add(FieldBlock("Gravity falloff power", _falloffBox, "Empty = value from game data."));
            advanced.Content = advancedContent;

            _atmoPills = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            _atmoResult = new TextBlock
            {
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                TextWrapping = TextWrapping.Wrap
            };
            _atmoFormula = HintText(string.Empty);

            _gravityPills = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            _gravityResult = new TextBlock
            {
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                TextWrapping = TextWrapping.Wrap
            };
            _gravityFormula = HintText(string.Empty);

            StackPanel content = new() { Spacing = 0 };
            content.Children.Add(FieldBlock("Planet", _planetBox));
            content.Children.Add(altitudeBlock);
            content.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#1e1e1e")),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 4, 0, 0),
                Child = new StackPanel
                {
                    Spacing = 0,
                    Children =
                    {
                        FieldLabel("Atmosphere"),
                        _atmoPills,
                        _atmoResult,
                        new Border { Height = 10 },
                        FieldLabel("Gravity"),
                        _gravityPills,
                        _gravityResult
                    }
                }
            });
            content.Children.Add(advanced);
            return SectionCard("2. Environment", "Atmospheric and gravity conditions at the flight location.", content);
        }

        private Border BuildThrustersSection()
        {
            _thrusterRows = new StackPanel { Spacing = 8 };

            Button fillBtn = AccentButton("Fill from Blueprint");
            fillBtn.Click += (_, _) =>
            {
                BlueprintData? bp = SelectedBlueprint();
                if (bp is null)
                    return;

                FillUpwardThrusters(bp);
                RefreshThrusterList();
            };

            Button clearBtn = SecondaryButton("Clear", small: true);
            clearBtn.Click += (_, _) =>
            {
                _updating = true;
                try
                {
                    foreach (KeyValuePair<string, TextBox> kv in _countBoxes)
                    {
                        kv.Value.Text = "0";
                        Data.ThrusterCounts[kv.Key] = "0";
                    }
                }
                finally
                {
                    _updating = false;
                }
                RefreshThrusterList();
            };

            _thrusterSearchBox = new TextBox
            {
                PlaceholderText = "Search thrusters",
                Background = new SolidColorBrush(Color.Parse("#1a1a1a")),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.Parse("#333333")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8),
                FontSize = 13,
                MinWidth = 180,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            _thrusterSearchBox.TextChanged += (_, _) => RefreshThrusterList();

            _thrusterTypeBox = StyledComboBox();
            _thrusterTypeBox.ItemsSource = new List<string> { "All types", "Atmospheric", "Hydrogen", "Ion" };
            _thrusterTypeBox.SelectedIndex = 0;
            _thrusterTypeBox.SelectionChanged += (_, _) => RefreshThrusterList();
            _thrusterTypeBox.MinWidth = 140;

            _thrusterGridBox = StyledComboBox();
            _thrusterGridBox.ItemsSource = new List<string> { "All grid sizes", "Large grid only", "Small grid only" };
            _thrusterGridBox.SelectedIndex = 0;
            _thrusterGridBox.SelectionChanged += (_, _) => RefreshThrusterList();
            _thrusterGridBox.MinWidth = 130;

            _thrusterOnlyUsedBox = new CheckBox
            {
                Content = "Configured only",
                Foreground = new SolidColorBrush(Color.Parse("#909090")),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            _thrusterOnlyUsedBox.IsCheckedChanged += (_, _) => RefreshThrusterList();

            _thrusterSummary = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.Parse("#707070")),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };

            WrapPanel filters = new()
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new Border { Child = _thrusterSearchBox, MinWidth = 180, Margin = new Thickness(0, 0, 8, 8) },
                    new Border { Child = _thrusterTypeBox, Margin = new Thickness(0, 0, 8, 8) },
                    new Border { Child = _thrusterGridBox, Margin = new Thickness(0, 0, 8, 8) },
                    new Border { Child = _thrusterOnlyUsedBox, Padding = new Thickness(4, 6, 0, 0), Margin = new Thickness(0, 0, 8, 8) }
                }
            };

            StackPanel actions = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Margin = new Thickness(0, 4, 0, 4),
                Children = { fillBtn, clearBtn, _thrusterSummary }
            };

            StackPanel content = new() { Spacing = 0 };
            content.Children.Add(filters);
            content.Children.Add(actions);
            content.Children.Add(new Border { Height = 8 });
            content.Children.Add(_thrusterRows);
            return SectionCard("3. Thrusters", "Enter the number of thrusters oriented downward (producing upward lift). Fill copies the upward-oriented thrusters from the blueprint.", content);
        }

        private Border BuildGraphsSection()
        {
            _hoverChart = ChartImage();
            _hoverCaption = ChartCaption();
            _densityChart = ChartImage();
            _densityCaption = ChartCaption();

            TextBlock hoverTitle = new()
            {
                Text = "Hover Envelope",
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeight.SemiBold
            };
            TextBlock hoverSub = new()
            {
                Text = "Downward thrust versus vessel weight by altitude",
                Foreground = new SolidColorBrush(Color.Parse("#707070")),
                FontSize = 12,
                Margin = new Thickness(0, 2, 0, 8)
            };
            TextBlock densityTitle = new()
            {
                Text = "Atmospheric Density",
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeight.SemiBold
            };
            TextBlock densitySub = new()
            {
                Text = "Air density and thruster effectiveness by altitude",
                Foreground = new SolidColorBrush(Color.Parse("#707070")),
                FontSize = 12,
                Margin = new Thickness(0, 2, 0, 8)
            };

            StackPanel leftChart = new() { Spacing = 0 };
            leftChart.Children.Add(hoverTitle);
            leftChart.Children.Add(hoverSub);
            leftChart.Children.Add(_hoverChart);
            leftChart.Children.Add(_hoverCaption);

            StackPanel rightChart = new() { Spacing = 0 };
            rightChart.Children.Add(densityTitle);
            rightChart.Children.Add(densitySub);
            rightChart.Children.Add(_densityChart);
            rightChart.Children.Add(_densityCaption);

            Grid charts = new()
            {
                ColumnDefinitions = new ColumnDefinitions("*,*")
            };
            Grid.SetColumn(leftChart, 0);
            Grid.SetColumn(rightChart, 1);
            leftChart.Margin = new Thickness(0, 0, 10, 0);
            rightChart.Margin = new Thickness(10, 0, 0, 0);
            charts.Children.Add(leftChart);
            charts.Children.Add(rightChart);
            return SectionCard("Altitude Analysis", "Hover capability and atmospheric density as functions of altitude.", charts);
        }

        private static Image ChartImage() => new()
        {
            Height = 240,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        private static TextBlock ChartCaption() => new()
        {
            Foreground = new SolidColorBrush(Color.Parse("#707070")),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0)
        };

        private TextBox NumberBox(string text, string watermark)
        {
            TextBox tb = new()
            {
                Text = text,
                PlaceholderText = watermark,
                Background = new SolidColorBrush(Color.Parse("#1a1a1a")),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.Parse("#333333")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8),
                FontSize = 13,
                FontFamily = new FontFamily("Consolas,Menlo,monospace"),
                CaretBrush = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            tb.TextChanged += (_, _) =>
            {
                if (_updating)
                    return;

                UpdateAll();
            };
            return tb;
        }

        private static ComboBox StyledComboBox() => new()
        {
            Background = new SolidColorBrush(Color.Parse("#1a1a1a")),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.Parse("#333333")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8),
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        private static Button AccentButton(string text) => new()
        {
            Content = new TextBlock
            {
                Text = text,
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            },
            Background = new SolidColorBrush(Color.Parse("#00d084")),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(16, 10),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };

        private static Button SecondaryButton(string text, bool small = false) => new()
        {
            Content = new TextBlock
            {
                Text = text,
                Foreground = new SolidColorBrush(Color.Parse("#c0c0c0")),
                FontSize = small ? 12 : 13,
                VerticalAlignment = VerticalAlignment.Center
            },
            Background = new SolidColorBrush(Color.Parse("#252525")),
            BorderBrush = new SolidColorBrush(Color.Parse("#333333")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = small ? new Thickness(12, 8) : new Thickness(16, 10),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };

        private static void AddPill(Panel parent, string label, string value, string? valueColor = null)
        {
            parent.Children.Add(new Border
            {
                Margin = new Thickness(0, 0, 8, 8),
                Background = new SolidColorBrush(Color.Parse("#1a1a1a")),
                BorderBrush = new SolidColorBrush(Color.Parse("#2e2e2e")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 6),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = label,
                            Foreground = new SolidColorBrush(Color.Parse("#707070")),
                            FontSize = 12
                        },
                        new TextBlock
                        {
                            Text = value,
                            Foreground = valueColor is null ? Brushes.White : new SolidColorBrush(Color.Parse(valueColor)),
                            FontSize = 12,
                            FontWeight = FontWeight.SemiBold
                        }
                    }
                }
            });
        }

        private void RefreshPlanetBox()
        {
            if (_planetBox is null)
                return;

            _updating = true;
            try
            {
                _planetBox.ItemsSource = PlanetManager.Planets.Select(p => p.DisplayName).ToList();
                int index = PlanetManager.Planets.ToList().FindIndex(p => p.SubtypeId.Equals(Data.SelectedPlanet, StringComparison.OrdinalIgnoreCase) || p.DisplayName.Equals(Data.SelectedPlanet, StringComparison.OrdinalIgnoreCase));
                _planetBox.SelectedIndex = index >= 0 ? index : PlanetManager.Planets.Count > 0 ? 0 : -1;
                ApplyPlanetDefaults();
            }
            finally
            {
                _updating = false;
            }
        }

        private PlanetData? SelectedPlanet()
        {
            if (_planetBox is null || PlanetManager.Planets.Count == 0)
                return null;

            int i = _planetBox.SelectedIndex;
            return i >= 0 && i < PlanetManager.Planets.Count ? PlanetManager.Planets[i] : null;
        }

        private void ApplyPlanetDefaults()
        {
            PlanetData? planet = SelectedPlanet();
            if (planet is null || _diameterBox is null || _falloffBox is null)
                return;

            Data.SelectedPlanet = planet.SubtypeId;

            ApplyDefaultDiameter();

            string currentFalloff = _falloffBox.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(currentFalloff) || currentFalloff == FormatNumber(7))
            {
                double? fileFalloff = planet.GravityFalloffPower ?? planet.WorldGravityFalloff;
                _falloffBox.Text = fileFalloff.HasValue ? FormatNumber(fileFalloff.Value) : string.Empty;
            }
        }

        private void ApplyDefaultDiameter()
        {
            if (_diameterBox is null)
                return;

            double? suggested = SelectedPlanet()?.SuggestedDiameterMeters;
            if (suggested.HasValue)
                _diameterBox.Text = FormatNumber(suggested.Value);
        }

        private void RefreshBlueprintBox()
        {
            if (_blueprintBox is null)
                return;

            _updating = true;
            try
            {
                _blueprintBox.ItemsSource = BlueprintManager.Blueprints.Select(b => b.Name).ToList();
                int index = BlueprintManager.Blueprints.FindIndex(b => b.Name.Equals(Data.SelectedBlueprint, StringComparison.OrdinalIgnoreCase));
                _blueprintBox.SelectedIndex = index;
            }
            finally
            {
                _updating = false;
            }

            UpdateBlueprintInfo();
        }

        private BlueprintData? SelectedBlueprint()
        {
            if (_blueprintBox is null)
                return null;
                
            int i = _blueprintBox.SelectedIndex;
            return i >= 0 && i < BlueprintManager.Blueprints.Count ? BlueprintManager.Blueprints[i] : null;
        }

        private async Task LoadBlueprintsAsync()
        {
            if (_blueprintLoadBtn is null)
                return;

            _blueprintLoadBtn.IsEnabled = false;
            try
            {
                if (BlockManager.Blocks.Count == 0)
                    await BlockManager.Init().ConfigureAwait(false);

                if (!ComponentManager.IsLoaded)
                    await ComponentManager.ReloadAsync().ConfigureAwait(false);

                await BlueprintManager.Init(promptOnLarge: false).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogManager.Warn($"ThrusterCalculator: blueprint load failed: {ex.Message}");
            }

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _blueprintLoadBtn?.IsEnabled = true;
                RefreshBlueprintBox();
                RefreshCargoItems();
                RefreshBlueprintBasis();
                UpdateAll();
            });
        }

        private void ApplyBlueprintMass()
        {
            BlueprintData? bp = SelectedBlueprint();
            if (bp is null || _massBox is null)
                return;

            Data.SelectedBlueprint = bp.Name;

            if (!ComponentManager.IsLoaded)
            {
                _ = LoadDataAsync();
                return;
            }

            _hullKg = ComponentManager.BlueprintMass(bp, out int unknown);
            _containerM3 = bp.PlacedBlocks.Sum(pb => ComponentManager.ContainerVolumeM3(pb.Block));
            _storedM3 = bp.PlacedBlocks.Sum(pb => pb.InventoryVolumeM3);

            FillUpwardThrusters(bp);
            RebuildThrusterRows();
            UpdateBlueprintInfo(bp, _hullKg, unknown);
            RecomputeTotal();
            UpdateAll();
        }

        private void FillUpwardThrusters(BlueprintData bp)
        {
            List<ThrusterGroup> groups = BuildGroups();
            Dictionary<string, string> groupBySubtype = GroupKeyBySubtype(groups);

            Dictionary<string, int> up = groups.ToDictionary(g => g.Key, _ => 0);
            (_bpUpThrusters, _bpThrusters, _bpGrids) = CountUpward(bp, groupBySubtype, up);
            _bpCountsFilled = true;

            _updating = true;
            try
            {
                foreach ((string key, int count) in up)
                {
                    Data.ThrusterCounts[key] = count.ToString(CultureInfo.InvariantCulture);
                    if (_countBoxes.TryGetValue(key, out TextBox? box))
                        box.Text = Data.ThrusterCounts[key];
                }
            }
            finally
            {
                _updating = false;
            }
        }

        private static Dictionary<string, string> GroupKeyBySubtype(List<ThrusterGroup> groups)
        {
            Dictionary<string, string> groupBySubtype = new(StringComparer.OrdinalIgnoreCase);
            foreach (ThrusterGroup g in groups)
            {
                foreach (ThrusterSpec spec in ThrusterManager.Thrusters)
                {
                    if (GroupKey(spec) == g.Key)
                        groupBySubtype.TryAdd(spec.SubtypeId, g.Key);
                }
            }

            return groupBySubtype;
        }

        private static (int Up, int Total, int Grids) CountUpward(BlueprintData bp, Dictionary<string, string> groupBySubtype, Dictionary<string, int> up)
        {
            int upTotal = 0;
            int total = 0;

            foreach (PlacedBlock pb in bp.PlacedBlocks)
            {
                if (string.IsNullOrWhiteSpace(pb.Block.SubtypeId))
                    continue;

                if (!groupBySubtype.TryGetValue(pb.Block.SubtypeId, out string? key))
                    continue;

                total++;
                if (pb.PushesUp)
                {
                    up[key]++;
                    upTotal++;
                }
            }

            return (upTotal, total, bp.PlacedBlocks.Select(pb => pb.GridIndex).Distinct().Count());
        }

        private void RefreshCargoItems()
        {
            if (_cargoItemBox is null)
                return;

            _updating = true;
            try
            {
                _cargoItemBox.ItemsSource = ComponentManager.Items.Select(i => i.Display).ToList();

                int index = ComponentManager.Items.ToList().FindIndex(i => i.Key.Equals(Data.CargoItem, StringComparison.OrdinalIgnoreCase));
                if (index < 0)
                {
                    index = ComponentManager.Items.ToList().FindIndex(i => i.Kind.Equals("Ore", StringComparison.OrdinalIgnoreCase) && i.SubtypeId.Equals("Iron", StringComparison.OrdinalIgnoreCase));
                    if (index < 0)
                        index = ComponentManager.Items.ToList().FindIndex(i => i.Kind.Equals("Ore", StringComparison.OrdinalIgnoreCase));
                }

                _cargoItemBox.SelectedIndex = ComponentManager.Items.Count > 0 ? Math.Max(index, 0) : -1;
            }
            finally
            {
                _updating = false;
            }
        }

        private ItemData? SelectedCargoItem()
        {
            if (_cargoItemBox is null || ComponentManager.Items.Count == 0)
                return null;
                
            int i = _cargoItemBox.SelectedIndex;
            return i >= 0 && i < ComponentManager.Items.Count ? ComponentManager.Items[i] : null;
        }

        private double CurrentCargoKg()
        {
            int mode = _cargoModeBox?.SelectedIndex ?? 0;
            return mode switch
            {
                1 => BlueprintCargoKg(out _, out _),
                2 => Math.Max(0, ParseDouble(_cargoManualBox?.Text, 0)),
                3 => SelectedCargoItem() is { } item ? ComponentManager.FullCargoMassKg(_containerM3, item) : 0,
                _ => 0
            };
        }

        private double BlueprintCargoKg(out int stacks, out int unknown)
        {
            stacks = 0;
            unknown = 0;
            double total = 0;

            BlueprintData? bp = SelectedBlueprint();
            if (bp is null)
                return 0;

            Dictionary<string, ItemData> byKey = ComponentManager.Items.ToDictionary(i => i.Key, StringComparer.OrdinalIgnoreCase);

            foreach (PlacedBlock pb in bp.PlacedBlocks)
            {
                foreach (InventoryItemData item in pb.InventoryItems)
                {
                    stacks++;
                    double unit;
                    if (byKey.TryGetValue(item.Key, out ItemData? def))
                        unit = def.MassKg;

                    else if (!ComponentManager.MassByComponent.TryGetValue(item.SubtypeId, out unit))
                    {
                        unknown++;
                        continue;
                    }

                    total += unit * item.Amount;
                }
            }

            return total;
        }
        
        private void RecomputeTotal()
        {
            if (_massBox is null)
                return;

            UpdateCargoInfo();

            if (double.IsNaN(_hullKg))
                return;

            _massBox.Text = (_hullKg + CurrentCargoKg()).ToString("F0", CultureInfo.InvariantCulture);
        }

        private void UpdateCargoInfo()
        {
            if (_cargoInfo is null)
                return;

            if (double.IsNaN(_hullKg))
            {
                _cargoInfo.Text = "Select a blueprint above to enable cargo calculation.";
                return;
            }

            double cargo = CurrentCargoKg();
            int mode = _cargoModeBox?.SelectedIndex ?? 0;

            if (mode == 1 && SelectedBlueprint() is not null)
            {
                double current = BlueprintCargoKg(out int stacks, out int unknown);
                string stacksText = stacks > 0 ? $"{stacks} stacks{(unknown > 0 ? $", {unknown} unknown" : "")}" : "no stored cargo detected; to account for cargo, enter its mass manually";
                _cargoInfo.Text = $"Hull mass {FormatMass(_hullKg)} + cargo mass {FormatMass(current)} ({stacksText}) = {FormatMass(_hullKg + current)} total";
                return;
            }

            _cargoInfo.Text = mode switch
            {
                2 => $"Hull mass {FormatMass(_hullKg)} + cargo mass {FormatMass(cargo)} = {FormatMass(_hullKg + cargo)} total",
                3 => SelectedCargoItem() is { } item ? $"Hull mass {FormatMass(_hullKg)} + full holds of {item.SubtypeId} ({FormatMass(cargo)}) = {FormatMass(_hullKg + cargo)} total" : "Select an item to simulate full cargo holds.",
                _ => $"Hull mass {FormatMass(_hullKg)} only - no cargo added."
            };
        }

        private void UpdateBlueprintInfo(BlueprintData? bp = null, double mass = double.NaN, int unknown = 0)
        {
            if (_blueprintInfo is null)
                return;

            bp ??= SelectedBlueprint();
            if (bp is null)
            {
                _blueprintInfo.Text = BlueprintManager.Blueprints.Count == 0 ? "No blueprints loaded. Select Load to search for blueprints." : "Select a blueprint to complete the mass and thrusters automatically.";
                return;
            }

            if (double.IsNaN(mass))
                mass = ComponentManager.IsLoaded ? ComponentManager.BlueprintMass(bp, out unknown) : double.NaN;

            string massText = double.IsNaN(mass) ? "mass unknown" : $"empty mass approximately {FormatMass(mass)}";
            string thrustText = _bpThrusters > 0 ? $" - {_bpUpThrusters} of {_bpThrusters} thrusters oriented upward" + (_bpCountsFilled ? " - values entered below" : "") : " - no thrusters detected";
            string holdsText = _containerM3 > 0 ? $" - cargo capacity {_containerM3:N0} m³" : string.Empty;
            _blueprintInfo.Text = $"{bp.BlockCount:N0} blocks - {massText}{holdsText}{thrustText}";
        }

        private void RefreshBlueprintBasis()
        {
            BlueprintData? bp = SelectedBlueprint();
            if (bp is null)
            {
                _hullKg = double.NaN;
                _containerM3 = 0;
                _storedM3 = 0;
                return;
            }

            if (!ComponentManager.IsLoaded)
            {
                _hullKg = double.NaN;
                _containerM3 = 0;
                _storedM3 = 0;
                UpdateBlueprintInfo(bp, double.NaN, 0);
                UpdateCargoInfo();
                return;
            }

            _hullKg = ComponentManager.BlueprintMass(bp, out _);
            _containerM3 = bp.PlacedBlocks.Sum(pb => ComponentManager.ContainerVolumeM3(pb.Block));
            _storedM3 = bp.PlacedBlocks.Sum(pb => pb.InventoryVolumeM3);

            List<ThrusterGroup> basisGroups = BuildGroups();
            (_bpUpThrusters, _bpThrusters, _bpGrids) = CountUpward(bp, GroupKeyBySubtype(basisGroups), basisGroups.ToDictionary(g => g.Key, _ => 0));
            _bpCountsFilled = false;
            UpdateBlueprintInfo(bp, _hullKg, 0);
            UpdateCargoInfo();
        }

        private static IReadOnlyList<ThrusterSpec>? _groupsSource;
        private static List<ThrusterGroup>? _groupsCache;

        private static List<ThrusterGroup> BuildGroups()
        {
            IReadOnlyList<ThrusterSpec> source = ThrusterManager.Thrusters;
            List<ThrusterGroup>? cached = _groupsCache;
            if (cached is not null && ReferenceEquals(_groupsSource, source))
                return cached;

            Dictionary<string, List<ThrusterSpec>> byKey = [];
            foreach (ThrusterSpec spec in source)
            {
                string key = $"{spec.CubeSize}|{spec.ThrusterType}|{spec.ForceMagnitude.ToString(CultureInfo.InvariantCulture)}";
                if (!byKey.TryGetValue(key, out List<ThrusterSpec>? list))
                    byKey[key] = list = [];

                list.Add(spec);
            }

            List<ThrusterGroup> groups = byKey
                .Select(kvp =>
                {
                    ThrusterSpec rep = kvp.Value
                        .OrderBy(s => s.VariantLabel.Length)
                        .ThenBy(s => s.SubtypeId, StringComparer.OrdinalIgnoreCase)
                        .First();

                    return new ThrusterGroup(kvp.Key, rep.CubeSize, rep.ThrusterType, rep.ForceMagnitude, rep, kvp.Value.Count);
                })
                .OrderBy(g => g.CubeSize, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.ThrusterType, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.Force)
                .ToList();

            _groupsSource = source;
            _groupsCache = groups;
            return groups;
        }

        private readonly Dictionary<string, TextBox> _countBoxes = [];

        private void RefreshThrusterList()
        {
            RebuildThrusterRows();
            UpdateAll();
        }

        private void RebuildThrusterRows()
        {
            if (_thrusterRows is null || _rebuildingRows)
                return;

            _rebuildingRows = true;
            try
            {
                RebuildThrusterRowsCore();
            }
            finally
            {
                _rebuildingRows = false;
            }
        }

        private void RebuildThrusterRowsCore()
        {
            if (_thrusterRows is null)
                return;

            bool preserveUpdating = _updating;
            _updating = true;
            try
            {
                foreach ((string key, TextBox box) in _countBoxes)
                    Data.ThrusterCounts[key] = box.Text ?? "0";
            }
            finally
            {
                _updating = preserveUpdating;
            }

            _thrusterRows.Children.Clear();
            _countBoxes.Clear();
            _rowDetailBoxes.Clear();
            _rowTotalBoxes.Clear();

            List<ThrusterGroup> groups = BuildGroups();
            List<ThrusterGroup> visible = ApplyThrusterFilter(groups);

            int totalCounted = groups.Sum(g => ParseCount(Data.ThrusterCounts.TryGetValue(g.Key, out string? s) ? s : "0"));
            int typesCounted = groups.Count(g => ParseCount(Data.ThrusterCounts.TryGetValue(g.Key, out string? s) ? s : "0") > 0);
            _thrusterSummary?.Text = groups.Count == 0 ? string.Empty : $"{totalCounted:N0} downward thrusters - {typesCounted} types";

            if (groups.Count == 0)
            {
                _thrusterRows.Children.Add(new TextBlock
                {
                    Text = "No thruster data loaded. Verify the Space Engineers directory in Settings.",
                    Foreground = new SolidColorBrush(Color.Parse("#707070")),
                    FontSize = 13,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(4, 12)
                });
                
                return;
            }

            if (visible.Count == 0)
            {
                _thrusterRows.Children.Add(new TextBlock
                {
                    Text = "No thrusters match the current filters.",
                    Foreground = new SolidColorBrush(Color.Parse("#707070")),
                    FontSize = 13,
                    Margin = new Thickness(4, 12)
                });

                return;
            }

            string? lastType = null;
            foreach (ThrusterGroup group in visible.OrderBy(g => g.ThrusterType).ThenBy(g => g.CubeSize).ThenBy(g => g.Force))
            {
                if (!string.Equals(lastType, group.ThrusterType, StringComparison.OrdinalIgnoreCase))
                {
                    lastType = group.ThrusterType;
                    _thrusterRows.Children.Add(new TextBlock
                    {
                        Text = $"{lastType} - {ThrusterHint(lastType)}",
                        Foreground = new SolidColorBrush(Color.Parse("#909090")),
                        FontSize = 12,
                        FontWeight = FontWeight.SemiBold,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(4, 12, 4, 2)
                    });
                }

                _thrusterRows.Children.Add(BuildThrusterRow(group));
            }
        }

        private List<ThrusterGroup> ApplyThrusterFilter(List<ThrusterGroup> groups)
        {
            string search = _thrusterSearchBox?.Text?.Trim() ?? string.Empty;
            string type = (_thrusterTypeBox?.SelectedItem as string) ?? "All types";
            string grid = (_thrusterGridBox?.SelectedItem as string) ?? "All grid sizes";
            bool onlyUsed = _thrusterOnlyUsedBox?.IsChecked == true;

            return groups.Where(g =>
            {
                if (type != "All types" && !string.Equals(g.ThrusterType, type, StringComparison.OrdinalIgnoreCase))
                    return false;

                if (grid == "Large grid only" && !string.Equals(g.CubeSize, "Large", StringComparison.OrdinalIgnoreCase))
                    return false;

                if (grid == "Small grid only" && !string.Equals(g.CubeSize, "Small", StringComparison.OrdinalIgnoreCase))
                    return false;

                if (onlyUsed && ParseCount(Data.ThrusterCounts.TryGetValue(g.Key, out string? s) ? s : "0") <= 0)
                    return false;

                if (!string.IsNullOrEmpty(search))
                {
                    string hay = $"{g.Representative.FriendlyName} {g.Representative.SubtypeId} {g.ThrusterType} {g.CubeSize}";
                    if (!hay.Contains(search, StringComparison.OrdinalIgnoreCase))
                        return false;
                }
                
                return true;
            }).ToList();
        }

        private static string ThrusterHint(string type) => type.ToLowerInvariant() switch
        {
            "atmospheric" => "requires atmosphere; effectiveness decreases with altitude",
            "hydrogen" => "operates in all environments; consumes hydrogen",
            "ion" => "reduced effectiveness in atmosphere; optimal in vacuum",
            _ => "no additional information"
        };

        private Border BuildThrusterRow(ThrusterGroup group)
        {
            TextBlock nameTb = new()
            {
                Text = group.Representative.FriendlyName,
                Foreground = new SolidColorBrush(Color.Parse("#e0e0e0")),
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            ToolTip.SetTip(nameTb, string.Join("\n", ThrusterManager.Thrusters.Where(t => GroupKey(t) == group.Key).Select(t => t.SubtypeId).OrderBy(s => s)));

            TextBlock metaTb = new()
            {
                Text = $"{FormatForce(group.Force)} rated output each{(group.Variants > 1 ? $" - {group.Variants} variants" : string.Empty)}",
                Foreground = new SolidColorBrush(Color.Parse("#707070")),
                FontSize = 12
            };

            TextBlock detailTb = new()
            {
                Foreground = new SolidColorBrush(Color.Parse("#909090")),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            };
            _rowDetailBoxes[group.Key] = detailTb;

            StackPanel left = new()
            {
                Spacing = 2,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { nameTb, metaTb, detailTb }
            };

            Data.ThrusterCounts.TryGetValue(group.Key, out string? saved);
            TextBox countBox = new()
            {
                Text = saved ?? "0",
                Background = new SolidColorBrush(Color.Parse("#1a1a1a")),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.Parse("#333333")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(4, 8),
                FontSize = 14,
                FontFamily = new FontFamily("Consolas,Menlo,monospace"),
                Width = 56,
                HorizontalAlignment = HorizontalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                CaretBrush = Brushes.White,
                Tag = group.Key
            };
            countBox.TextChanged += (_, _) =>
            {
                if (_updating)
                    return;

                Data.ThrusterCounts[group.Key] = countBox.Text ?? "0";
                if (_thrusterOnlyUsedBox?.IsChecked == true)
                {
                    RefreshThrusterList();
                }
                else
                    UpdateAll();
            };
            _countBoxes[group.Key] = countBox;

            Button minusBtn = StepperButton("−");
            minusBtn.Click += (_, _) => AdjustCount(group.Key, -1);
            Button plusBtn = StepperButton("+");
            plusBtn.Click += (_, _) => AdjustCount(group.Key, +1);

            TextBlock totalTb = new()
            {
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right,
                FontFamily = new FontFamily("Consolas,Menlo,monospace")
            };
            _rowTotalBoxes[group.Key] = totalTb;

            StackPanel stepper = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Children = { minusBtn, countBox, plusBtn }
            };

            StackPanel right = new()
            {
                Spacing = 4,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { totalTb, stepper }
            };

            Grid row = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            Grid.SetColumn(left, 0);
            Grid.SetColumn(right, 1);
            right.Margin = new Thickness(12, 0, 0, 0);
            row.Children.Add(left);
            row.Children.Add(right);

            return new Border
            {
                Background = new SolidColorBrush(Color.Parse("#1e1e1e")),
                BorderBrush = new SolidColorBrush(Color.Parse("#2a2a2a")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 10),
                Child = row,
                Tag = group.Key
            };
        }

        private static Button StepperButton(string text) => new()
        {
            Content = new TextBlock
            {
                Text = text,
                FontSize = 15,
                FontWeight = FontWeight.SemiBold,
                Foreground = new SolidColorBrush(Color.Parse("#c0c0c0")),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            },
            Width = 32,
            Height = 32,
            Background = new SolidColorBrush(Color.Parse("#2a2a2a")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3a3a3a")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand),
            VerticalAlignment = VerticalAlignment.Center
        };

        private void AdjustCount(string key, int delta)
        {
            if (!_countBoxes.TryGetValue(key, out TextBox? box))
                return;

            int current = ParseCount(box.Text);
            int next = Math.Max(0, Math.Min(9999, current + delta));
            if (next == current && delta > 0)
                next = current + 1;

            box.Text = next.ToString(CultureInfo.InvariantCulture);
        }

        private static string GroupKey(ThrusterSpec t)
            => $"{t.CubeSize}|{t.ThrusterType}|{t.ForceMagnitude.ToString(CultureInfo.InvariantCulture)}";

        private void UpdateAll()
        {
            if (_atmoPills is null || _gravityPills is null || _atmoResult is null || _gravityResult is null || _resultPills is null || _verdict is null)
                return;

            PlanetData? planet = SelectedPlanet();
            if (planet is null)
            {
                _atmoResult.Text = "No planet data.";
                _gravityResult.Text = string.Empty;
                SetHero(null, "Select a planet to begin", "Gravity data is unavailable.", double.NaN, "?");
                return;
            }

            if (_diameterDefaultBtn is not null)
            {
                double? suggested = planet.SuggestedDiameterMeters;
                _diameterDefaultBtn.IsEnabled = suggested.HasValue;
                ToolTip.SetTip(_diameterDefaultBtn, suggested.HasValue ? $"Restore the default value from game data ({Fmt(suggested.Value)} m)" : "No default value available in game data");
            }

            double mass = ParseDouble(_massBox?.Text, double.NaN);
            double altitude = ParseDouble(_altitudeBox?.Text, 0);
            if (double.IsNaN(altitude))
                altitude = 0;

            double? diameter = ParseNullableDouble(_diameterBox?.Text);
            double radius = (diameter ?? planet.SuggestedDiameterMeters ?? double.NaN) / 2.0;

            double? inputFalloff = ParseNullableDouble(_falloffBox?.Text);
            double falloff = inputFalloff ?? planet.GravityFalloffPower ?? planet.WorldGravityFalloff ?? 7.0;
            string? falloffNote = inputFalloff.HasValue || planet.GravityFalloffPower.HasValue ? null : planet.WorldGravityFalloff.HasValue ? "(Star System reference)" : "(engine default value)";

            double density = planet.AtmosphereDensity ?? 1.0;
            bool densityDefaulted = planet.AtmosphereDensity is null;
            double limit = planet.AtmosphereLimitAltitude ?? 2.0;
            bool limitDefaulted = planet.AtmosphereLimitAltitude is null;

            _atmoPills.Children.Clear();
            AddPill(_atmoPills, "Atmosphere", planet.HasAtmosphere ? "Present" : "Absent", planet.HasAtmosphere ? "#4ade80" : "#f87171");
            AddPill(_atmoPills, "Density", densityDefaulted ? $"{Fmt(density)} (default)" : Fmt(density));
            AddPill(_atmoPills, "Limit altitude", limitDefaulted ? $"{Fmt(limit)} (default)" : Fmt(limit));
            AddPill(_atmoPills, "Breathable", planet.Breathable ? "Yes" : "No");

            double airDensity = 0;
            double thickness = 0;
            if (planet.HasAtmosphere && !double.IsNaN(radius) && radius > 0 && planet.HillMax > 0)
            {
                thickness = AtmosphereThickness(planet, radius, limit);
                airDensity = AirDensityAt(planet, density, thickness, altitude);
            }

            if (!planet.HasAtmosphere)
            {
                _atmoResult.Text = "The selected body has no atmosphere. Atmospheric thrusters produce no thrust.";
            }
            else if (double.IsNaN(radius) || radius <= 0)
            {
                _atmoResult.Text = "Enter the planetary diameter to calculate air density at altitude.";
            }
            else if (planet.HillMax <= 0)
            {
                _atmoResult.Text = "The atmospheric ceiling cannot be determined from the loaded data.";
            }
            else
            {
                string above = altitude >= thickness ? " (above the atmospheric ceiling)" : string.Empty;
                _atmoResult.Text = $"Air density at {Fmt(altitude)} m: {Fmt(airDensity, 3)}. Estimated ceiling: approximately {Fmt(thickness)} m{above}";
            }

            _atmoFormula?.Text = string.Empty;

            _gravityPills.Children.Clear();
            AddPill(_gravityPills, "Surface gravity", $"{Fmt(planet.SurfaceGravity)} g  ({Fmt(planet.SurfaceGravity * G)} m/s²)");
            AddPill(_gravityPills, "Falloff power", falloffNote is null ? Fmt(falloff) : $"{Fmt(falloff)} {falloffNote}");

            double gravityG = planet.SurfaceGravity;
            double gravityLimitAlt = double.NaN;
            if (!double.IsNaN(radius) && radius > 0 && falloff > 0)
            {
                gravityG = GravityGAt(planet, radius, falloff, altitude);
                gravityLimitAlt = GravityLimitAlt(planet, radius, falloff);
            }

            double gravityMs2 = gravityG * G;
            _gravityResult.Text = double.IsNaN(radius) || radius <= 0 ? $"Surface gravity: {Fmt(planet.SurfaceGravity)} g." : $"Gravitational acceleration at {Fmt(altitude)} m: {Fmt(gravityG, 3)} g ({Fmt(gravityMs2)} m/s²)" + (double.IsNaN(gravityLimitAlt) ? string.Empty : $" - negligible above approximately {Fmt(gravityLimitAlt)} m");
            _gravityFormula?.Text = string.Empty;

            double totalThrust = 0;
            double totalPower = 0;
            bool badMass = double.IsNaN(mass) || mass <= 0;

            List<ThrusterGroup> groups = BuildGroups();
            Dictionary<string, int> counts = [];
            foreach (ThrusterGroup g in groups)
            {
                string? text = _countBoxes.TryGetValue(g.Key, out TextBox? box) ? box.Text : Data.ThrusterCounts.TryGetValue(g.Key, out string? saved) ? saved : "0";
                counts[g.Key] = ParseCount(text);
            }

            if (_thrusterSummary is not null)
            {
                int totalCounted = counts.Values.Sum();
                int typesCounted = counts.Values.Count(c => c > 0);
                _thrusterSummary.Text = $"{totalCounted:N0} downward thrusters - {typesCounted} types";
            }

            if (_thrusterRows is not null)
            {
                foreach ((string key, int count) in counts)
                {
                    ThrusterGroup? group = groups.FirstOrDefault(g => g.Key == key);
                    if (group is null)
                        continue;

                    double eff = ThrusterManager.EffectivenessAt(group.Representative, airDensity);
                    double effectiveEach = group.Force * eff;

                    totalThrust += effectiveEach * count;
                    totalPower += group.Representative.MaxPowerConsumption * count;

                    string liftEach = gravityMs2 > 0 ? FormatMass(effectiveEach / gravityMs2) : "-";
                    if (_rowDetailBoxes.TryGetValue(key, out TextBlock? detail))
                        detail.Text = count == 0 ? $"Effectiveness at current altitude: {eff * 100:F0}% - {FormatForce(effectiveEach)} each; supports {liftEach}" : $"{count} × {FormatForce(effectiveEach)} = {FormatForce(effectiveEach * count)} total";

                    if (_rowTotalBoxes.TryGetValue(key, out TextBlock? total))
                    {
                        total.Text = count == 0 ? FormatForce(effectiveEach) : FormatForce(effectiveEach * count);
                        total.Foreground = count == 0 ? new SolidColorBrush(Color.Parse("#707070")) : Brushes.White;
                    }
                }
            }

            _resultPills.Children.Clear();
            ScheduleCharts(new ChartRequest(planet, radius, thickness, gravityLimitAlt, density, limit, falloff, groups, counts, mass, altitude));

            if (badMass)
            {
                SetHero(null, "Vessel mass required", "Enter the vessel mass above to calculate the thrust-to-weight ratio.", double.NaN, "?");
                return;
            }

            double weight = mass * gravityMs2;
            double twr = weight > 0 ? totalThrust / weight : 0;
            double maxHoverMass = gravityMs2 > 0 ? totalThrust / gravityMs2 : 0;

            AddPill(_resultPills, "Thrust", FormatForce(totalThrust));
            AddPill(_resultPills, "Weight", FormatForce(weight));
            if (!double.IsNaN(_hullKg))
            {
                AddPill(_resultPills, "Hull", FormatMass(_hullKg));
                AddPill(_resultPills, "Cargo", FormatMass(Math.Max(0, mass - _hullKg)));
            }

            AddPill(_resultPills, "TWR", $"{twr:F2}", twr >= 1 ? "#4ade80" : twr > 0 ? "#fbbf24" : null);
            AddPill(_resultPills, "Maximum hover mass", FormatMass(maxHoverMass));
            AddPill(_resultPills, "Power draw", $"{totalPower:F2} MW");

            if (totalThrust <= 0)
            {
                SetHero(null, "No downward thrust configured", $"The vessel mass is {FormatMass(mass)} ({FormatForce(weight)} of weight). Enter downward thrusters below.", 0, "↓");
            }
            else if (twr >= 1.0)
            {
                SetHero(true, $"Hover possible (+{(twr - 1) * 100:F0}% thrust margin)", $"Thrust-to-weight ratio {twr:F2} - climb acceleration approximately {twr * gravityMs2 - gravityMs2:F1} m/s² - maximum hover mass {FormatMass(maxHoverMass)}", twr, "✓");
            }
            else
            {
                SetHero(false, $"Hover not possible - {FormatForce(weight - totalThrust)} of additional thrust required", $"Thrust-to-weight ratio {twr:F2} - mass exceeds hover capability by {FormatMass(mass - maxHoverMass)} - Add thrusters or reduce cargo", twr, "✕");
            }

            Data.ShipMassKg = _massBox?.Text ?? Data.ShipMassKg;
            Data.AltitudeMeters = _altitudeBox?.Text ?? Data.AltitudeMeters;
            Data.DiameterMeters = _diameterBox?.Text ?? Data.DiameterMeters;
            Data.FalloffPower = _falloffBox?.Text ?? Data.FalloffPower;
            Data.CargoMode = _cargoModeBox?.SelectedIndex is { } cm and >= 0 and <= 3 ? cm : 0;
            Data.CargoManualKg = _cargoManualBox?.Text ?? Data.CargoManualKg;
            Data.CargoItem = SelectedCargoItem()?.Key ?? Data.CargoItem;
            BlueprintData? selectedBp = SelectedBlueprint();
            if (selectedBp is not null)
                Data.SelectedBlueprint = selectedBp.Name;
        }

        private static double AtmosphereThickness(PlanetData planet, double radius, double limit)
            => planet.HasAtmosphere && radius > 0 && planet.HillMax > 0 ? radius * planet.HillMax * limit : 0;

        private static double AirDensityAt(PlanetData planet, double density, double thickness, double altitude)
            => planet.HasAtmosphere && thickness > 0 ? density * Math.Clamp(1 - altitude / thickness, 0, 1) : 0;

        private static double GravityGAt(PlanetData planet, double radius, double falloff, double altitude)
        {
            if (radius <= 0 || falloff <= 0)
                return planet.SurfaceGravity;

            double minR = radius * (1 + planet.HillMin);
            double maxR = radius * (1 + planet.HillMax);
            double dist = radius + Math.Max(0, altitude);
            double attenuation = 1.0;
            if (dist > maxR)
            {
                attenuation = Math.Pow(dist / maxR, -falloff);
            }
            else if (dist < minR && minR > 0)
                attenuation = Math.Max(dist / minR, 0.01);

            return planet.SurfaceGravity * attenuation;
        }

        private static double GravityLimitAlt(PlanetData planet, double radius, double falloff)
        {
            if (radius <= 0 || falloff <= 0)
                return double.NaN;

            double maxR = radius * (1 + planet.HillMax);
            return maxR * Math.Pow(planet.SurfaceGravity / 0.05, 1.0 / falloff) - radius;
        }

        private static double GroupThrustAt(ThrusterGroup group, int count, double airDensity)
            => group.Force * ThrusterManager.EffectivenessAt(group.Representative, airDensity) * count;

        private sealed record ChartRequest(
            PlanetData Planet,
            double Radius,
            double Thickness,
            double GravityLimitAlt,
            double Density,
            double Limit,
            double Falloff,
            List<ThrusterGroup> Groups,
            Dictionary<string, int> Counts,
            double Mass,
            double Altitude
        );

        private sealed record RenderedCharts(byte[] HoverPng, string HoverCaption, byte[] DensityPng, string DensityCaption);

        private void ScheduleCharts(ChartRequest request)
        {
            _chartsCts?.Cancel();
            _chartsCts?.Dispose();
            CancellationTokenSource cts = new();
            _chartsCts = cts;
            _ = RenderChartsAsync(request, cts.Token);
        }

        private async Task RenderChartsAsync(ChartRequest request, CancellationToken ct)
        {
            try
            {
                await Task.Delay(120, ct).ConfigureAwait(false);
                RenderedCharts result = await Task.Run(() => RenderChartResult(
                    request.Planet, request.Radius, request.Thickness, request.GravityLimitAlt,
                    request.Density, request.Limit, request.Falloff, request.Groups,
                    request.Counts, request.Mass, request.Altitude, ct), ct).ConfigureAwait(false);

                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (ct.IsCancellationRequested)
                        return;

                    if (_hoverChart is not null)
                        SetImageFromBytes(_hoverChart, result.HoverPng);

                    _hoverCaption?.Text = result.HoverCaption;
                    if (_densityChart is not null)
                        SetImageFromBytes(_densityChart, result.DensityPng);

                    _densityCaption?.Text = result.DensityCaption;
                });
            }
            catch (OperationCanceledException) { /* superseded */ }
            catch (Exception ex)
            {
                LogManager.Warn($"ThrusterCalculator: chart render failed: {ex.Message}");
            }
        }

        private static RenderedCharts RenderChartResult(PlanetData planet, double radius, double thickness, double gravityLimitAlt, double density, double limit, double falloff, List<ThrusterGroup> groups, Dictionary<string, int> counts, double mass, double altitude, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            bool haveRadius = !double.IsNaN(radius) && radius > 0;

            byte[] hoverPng;
            string hoverCaption;
            if (!haveRadius)
            {
                hoverPng = ChartMessageBytes("Select a planet to display the altitude charts.");
                hoverCaption = string.Empty;
            }
            else
            {
                    double xMax = Math.Max(Math.Max(thickness, double.IsNaN(gravityLimitAlt) ? 0 : gravityLimitAlt), 2000);
                    const int n = 120;
                    double[] thrust = new double[n + 1];
                    double[] weight = new double[n + 1];
                    for (int i = 0; i <= n; i++)
                    {
                        double h = xMax * i / n;
                        double ad = AirDensityAt(planet, density, thickness, h);
                        double t = 0;
                        foreach (ThrusterGroup g in groups)
                            t += GroupThrustAt(g, counts.TryGetValue(g.Key, out int c) ? c : 0, ad);
                            
                        thrust[i] = t;
                        weight[i] = double.IsNaN(mass) || mass <= 0 ? double.NaN : mass * GravityGAt(planet, radius, falloff, h) * G;
                    }

                    double yMax = 1;
                    foreach (double v in thrust)
                        yMax = Math.Max(yMax, v);

                    if (!double.IsNaN(mass) && mass > 0)
                    {
                        foreach (double v in weight)
                            yMax = Math.Max(yMax, v);
                    }

                    yMax *= 1.1;

                    List<(string Color, string Label, double[] Values)> series = [("#4a9eff", "Downward thrust", thrust)];
                    if (!double.IsNaN(mass) && mass > 0)
                        series.Add(("#f87171", "Vessel weight", weight));

                    hoverPng = DrawChartBytes(xMax, yMax, v => FormatForce(v), series, altitude);

                    if (groups.All(g => !counts.TryGetValue(g.Key, out int c) || c == 0))
                    {
                        hoverCaption = "No downward thrusters configured. Enter thruster counts above.";
                    }
                    else if (double.IsNaN(mass) || mass <= 0)
                    {
                        hoverCaption = "Thrust curve only. Enter the vessel mass to compare against weight.";
                    }
                    else
                    {
                        double? cross = null;
                        for (int i = 1; i <= n; i++)
                        {
                            if (thrust[i - 1] >= weight[i - 1] && thrust[i] < weight[i])
                            {
                                cross = xMax * (i - 1 + (thrust[i - 1] - weight[i - 1]) / ((thrust[i - 1] - weight[i - 1]) - (thrust[i] - weight[i]))) / n;
                                break;
                            }
                        }

                        hoverCaption = cross.HasValue ? $"Maximum hover altitude: approximately {Fmt(cross.Value)} m." : thrust[n] >= weight[n] ? "Sufficient thrust for all altitudes shown." : "Insufficient thrust for liftoff. Add thrusters or reduce mass.";
                    }
                }

            byte[] densityPng;
            string densityCaption;
            if (!haveRadius || !planet.HasAtmosphere || thickness <= 0)
            {
                densityPng = ChartMessageBytes(!haveRadius ? "Select a planet to display the altitude charts." : "The selected body has no atmosphere. Atmospheric thrusters produce no thrust; hydrogen or ion thrusters are required.");
                densityCaption = string.Empty;
            }
            else
            {
                    double xMax = Math.Max(thickness, 1000);
                    const int n = 120;
                    double[] dens = new double[n + 1];
                    for (int i = 0; i <= n; i++)
                        dens[i] = AirDensityAt(planet, density, thickness, xMax * i / n);

                    List<(string Color, string Label, double[] Values)> series = [("#4ade80", "Air density", dens)];

                    ThrusterGroup? atmo = groups.FirstOrDefault(g => string.Equals(g.ThrusterType, "Atmospheric", StringComparison.OrdinalIgnoreCase));
                    if (atmo is not null)
                    {
                        double[] eff = new double[n + 1];
                        for (int i = 0; i <= n; i++)
                            eff[i] = ThrusterManager.EffectivenessAt(atmo.Representative, dens[i]);

                        series.Add(("#fbbf24", $"{atmo.Representative.FriendlyName} effectiveness", eff));
                    }

                    ThrusterGroup? ion = groups.FirstOrDefault(g => string.Equals(g.ThrusterType, "Ion", StringComparison.OrdinalIgnoreCase));
                    if (ion is not null)
                    {
                        double[] eff = new double[n + 1];
                        for (int i = 0; i <= n; i++)
                            eff[i] = ThrusterManager.EffectivenessAt(ion.Representative, dens[i]);
                            
                        series.Add(("#22d3ee", $"{ion.Representative.FriendlyName} effectiveness", eff));
                    }

                    densityPng = DrawChartBytes(xMax, 1.1, v => $"{v:F2}", series, altitude);
                    densityCaption = $"Maximum density at the surface, decreasing to zero at approximately {Fmt(thickness)} m.";
                }

            return new RenderedCharts(hoverPng, hoverCaption, densityPng, densityCaption);
        }

        private static byte[] ChartMessageBytes(string message)
        {
            const int w = 720;
            const int h = 240;
            using SKBitmap bmp = new(w, h);
            using (SKCanvas canvas = new(bmp))
            {
                canvas.Clear(new SKColor(0x16, 0x16, 0x16));
                using SKPaint paint = new()
                {
                    Color = new SKColor(0x48, 0x48, 0x48),
                    IsAntialias = true
                };

                using SKFont font = new(SKTypeface.Default, 14);
                canvas.DrawText(message, w / 2f, h / 2f, SKTextAlign.Center, font, paint);
            }

            return EncodeBitmap(bmp);
        }

        private static byte[] DrawChartBytes(double xMax, double yMax, Func<double, string> formatY, List<(string Color, string Label, double[] Values)> series, double markerAltitude)
        {
            const int w = 720;
            const int h = 240;
            const int left = 66;
            const int bottom = 30;
            const int top = 14;
            const int right = 14;

            float plotW = w - left - right;
            float plotH = h - top - bottom;
            int n = series[0].Values.Length - 1;

            float X(double x) => left + (float)(x / xMax) * plotW;
            float Y(double y) => top + (float)(1 - Math.Clamp(y / yMax, 0, 1)) * plotH;

            using SKBitmap bmp = new(w, h);
            using (SKCanvas canvas = new(bmp))
            {
                canvas.Clear(new SKColor(0x16, 0x16, 0x16));

                using SKPaint gridPaint = new() { Color = new SKColor(0x25, 0x25, 0x25), StrokeWidth = 1 };
                using SKPaint labelPaint = new()
                {
                    Color = new SKColor(0x60, 0x60, 0x60),
                    IsAntialias = true
                };
                using SKFont labelFont = new(SKTypeface.Default, 11);

                for (int i = 0; i <= 4; i++)
                {
                    float y = top + plotH * i / 4;
                    canvas.DrawLine(left, y, w - right, y, gridPaint);
                    canvas.DrawText(formatY(yMax * (4 - i) / 4), 4, y + 4, SKTextAlign.Left, labelFont, labelPaint);
                }

                foreach (double frac in new[] { 0.0, 0.5, 1.0 })
                {
                    string label = FmtAxis(xMax * frac);
                    float x = X(xMax * frac);
                    canvas.DrawText(label, x - (frac == 0 ? 0 : frac == 1 ? 34 : 17), h - 10, SKTextAlign.Left, labelFont, labelPaint);
                }

                if (markerAltitude >= 0 && markerAltitude <= xMax)
                {
                    using SKPaint markerPaint = new()
                    {
                        Color = new SKColor(0x70, 0x70, 0x70),
                        StrokeWidth = 1,
                        PathEffect = SKPathEffect.CreateDash([6f, 4f], 0)
                    };

                    canvas.DrawLine(X(markerAltitude), top, X(markerAltitude), top + plotH, markerPaint);
                }

                foreach ((string colorHex, string label, double[] values) in series)
                {
                    SKColor color = SKColor.Parse(colorHex);
                    using SKPaint linePaint = new()
                    {
                        Color = color,
                        StrokeWidth = 2,
                        IsAntialias = true,
                        Style = SKPaintStyle.Stroke
                    };

                    using SKPathBuilder pathBuilder = new();
                    for (int i = 0; i <= n; i++)
                    {
                        float x = X(xMax * i / n);
                        float y = Y(double.IsNaN(values[i]) ? 0 : values[i]);
                        if (i == 0)
                        {
                            pathBuilder.MoveTo(x, y);
                        }
                        else
                            pathBuilder.LineTo(x, y);
                    }

                    using SKPath path = pathBuilder.Detach();
                    canvas.DrawPath(path, linePaint);
                }

                using SKPaint legendPaint = new()
                {
                    Color = new SKColor(0xa0, 0xa0, 0xa0),
                    IsAntialias = true
                };
                
                float lx = left + 8;
                float ly = top + 14;
                foreach ((string colorHex, string label, _) in series)
                {
                    using SKPaint swatch = new() { Color = SKColor.Parse(colorHex), StrokeWidth = 3 };
                    canvas.DrawLine(lx, ly - 4, lx + 18, ly - 4, swatch);
                    canvas.DrawText(label, lx + 24, ly, SKTextAlign.Left, labelFont, legendPaint);
                    ly += 18;
                }
            }

            return EncodeBitmap(bmp);
        }

        private static byte[] EncodeBitmap(SKBitmap bmp)
        {
            using SKImage skImage = SKImage.FromBitmap(bmp);
            using SKData data = skImage.Encode(SKEncodedImageFormat.Png, 100);
            return data.ToArray();
        }

        private static void SetImageFromBytes(Image image, byte[] png)
        {
            using MemoryStream ms = new(png, writable: false);
            image.Source = new Avalonia.Media.Imaging.Bitmap(ms);
        }

        private static string FmtAxis(double meters) => meters switch
        {
            >= 10_000 => $"{meters / 1000:F1} km",
            >= 1_000 => $"{meters / 1000:F2} km",
            _ => $"{meters:F0} m"
        };

        private static int ParseCount(string? text)
            => int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v > 0 ? v : 0;

        private static double ParseDouble(string? text, double fallback)
            => double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;

        private static double? ParseNullableDouble(string? text)
            => double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : null;

        private static string Fmt(double v) => v.ToString("N0", CultureInfo.InvariantCulture);
        private static string Fmt(double v, int decimals) => v.ToString($"N{decimals}", CultureInfo.InvariantCulture);
        private static string FormatNumber(double v) => v.ToString(CultureInfo.InvariantCulture);

        private static string FormatForce(double newtons) => newtons switch
        {
            >= 1_000_000 => $"{newtons / 1_000_000:F2} MN",
            >= 1_000 => $"{newtons / 1_000:F1} kN",
            _ => $"{newtons:F0} N"
        };

        private static string FormatMass(double kg) => kg switch
        {
            >= 1_000_000 => $"{kg / 1_000_000:F2} kt",
            >= 1_000 => $"{kg / 1_000:F1} t",
            _ => $"{kg:F0} kg"
        };

        public override void OnClicked()
        {
            LogManager.Debug("Opened ThrusterCalculator");
            Data = DataManager.LoadData<CalculatorData>(this) ?? new CalculatorData();
        }

        public override void OnClosed()
        {
            LogManager.Debug("Closed ThrusterCalculator");
            try
            {
                _loadCts?.Cancel();
            }
            catch (ObjectDisposedException) { }

            try
            {
                _chartsCts?.Cancel();
            }
            catch (ObjectDisposedException) { }

            DataManager.SaveData(this, Data);
        }
    }

    internal static class GridExtensions
    {
        public static T WithGrid<T>(this T control, int row, int col) where T : Control
        {
            Grid.SetRow(control, row);
            Grid.SetColumn(control, col);
            return control;
        }
    }
}