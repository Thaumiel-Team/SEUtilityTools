// -----------------------------------------------------------------------
// <copyright file="PowerCalculator.cs" company="Thaumiel Team">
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

namespace SEUtilityTools.Pages
{
    public class PowerCalculator : API.Interface.Page
    {
        public class PowerData : PageData, IBinSerializable<PowerData>, ILegacyBinSerializable<PowerData>
        {
            public string SelectedBlueprint { get; set; } = string.Empty;
            public string SolarEfficiencyPct { get; set; } = "100";
            public string WindEfficiencyPct { get; set; } = "100";
            public string ActiveLoadPct { get; set; } = "100";
            public Dictionary<string, string> BlockCounts { get; set; } = [];

            public override void Write(ref BinWriter writer)
            {
                writer.WriteString(SelectedBlueprint);
                writer.WriteString(SolarEfficiencyPct);
                writer.WriteString(WindEfficiencyPct);
                writer.WriteString(ActiveLoadPct);

                writer.WriteInt32(BlockCounts.Count);
                foreach ((string key, string value) in BlockCounts)
                {
                    writer.WriteString(key);
                    writer.WriteString(value);
                }
            }

            public static PowerData Read(ref BinReader reader)
            {
                string selectedBlueprint = reader.ReadString();
                string solarEfficiencyPct = reader.ReadString();
                string windEfficiencyPct = reader.ReadString();
                string activeLoadPct = reader.ReadString();

                return new PowerData
                {
                    SelectedBlueprint = selectedBlueprint,
                    SolarEfficiencyPct = solarEfficiencyPct,
                    WindEfficiencyPct = windEfficiencyPct,
                    ActiveLoadPct = activeLoadPct,
                    BlockCounts = BinCollections.ReadStringDictionary(ref reader),
                };
            }

            public static PowerData ReadLegacy(Dictionary<string, object?> members) => new()
            {
                SelectedBlueprint = LegacyValues.GetString(members, "SelectedBlueprint"),
                SolarEfficiencyPct = LegacyValues.GetString(members, "SolarEfficiencyPct", "100"),
                WindEfficiencyPct = LegacyValues.GetString(members, "WindEfficiencyPct", "100"),
                ActiveLoadPct = LegacyValues.GetString(members, "ActiveLoadPct", "100"),
                BlockCounts = LegacyValues.GetStringDictionary(members, "BlockCounts"),
            };
        }

        public PowerData Data { get; set; } = new();

        public override string PageName => nameof(PowerCalculator);
        public override string Description => "Power calculator page";

        private ComboBox? _blueprintBox;
        private Button? _blueprintLoadBtn;
        private TextBlock? _blueprintInfo;
        private TextBox? _solarBox;
        private TextBox? _windBox;
        private TextBox? _loadBox;
        private StackPanel? _powerRows;
        private WrapPanel? _resultPills;
        private TextBlock? _verdict;
        private TextBlock? _producerSummary;
        private TextBlock? _consumerSummary;
        private TextBox? _searchBox;
        private ComboBox? _kindBox;
        private ComboBox? _gridBox;
        private CheckBox? _onlyUsedBox;
        private CheckBox? _showZeroBox;
        private Border? _heroCard;
        private Border? _heroBadge;
        private TextBlock? _heroGlyph;
        private ProgressBar? _loadBar;
        private TextBlock? _loadText;
        private bool _updating;
        private bool _rebuildingRows;
        private CancellationTokenSource? _loadCts;
        private readonly Dictionary<string, TextBox> _countBoxes = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TextBlock> _rowTotalBoxes = new(StringComparer.OrdinalIgnoreCase);

        private sealed record PowerGroup(string Key, string DisplayName, string CubeSize, string Kind, double Output, double Idle, double Active, double Storage, double ThrusterMax, double ThrusterMin);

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
                Text = "Power Calculator",
                Foreground = Brushes.White,
                FontSize = 22,
                FontWeight = FontWeight.Bold
            });
            headerPanel.Children.Add(new TextBlock
            {
                Text = "1. Select the vessel    2. Set the conditions    3. Enter producers and consumers",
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

            body.Children.Add(BuildBlocksSection());
            body.Children.Add(BuildBreakdownSection());

            RefreshBlueprintBox();
            RebuildPowerRows();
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

        private async Task LoadDataAsync()
        {
            _loadCts?.Cancel();
            _loadCts?.Dispose();
            CancellationTokenSource cts = new();
            _loadCts = cts;
            CancellationToken ct = cts.Token;

            try
            {
                if (BlockManager.Blocks.Count == 0)
                    await BlockManager.Init().ConfigureAwait(false);

                ct.ThrowIfCancellationRequested();

                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (ct.IsCancellationRequested)
                        return;

                    RefreshBlueprintBox();
                    RebuildPowerRows();
                    UpdateAll();
                }, DispatcherPriority.Background);
            }
            catch (OperationCanceledException) { /* superseded or page closed */ }
            catch (Exception ex)
            {
                LogManager.Warn($"PowerCalculator: background load failed: {ex.Message}");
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
                Children =
                {
                    FieldLabel(label),
                    editor
                }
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
                Text = "Enter producers and consumers to calculate the power balance.",
                Foreground = Brushes.White,
                FontSize = 16,
                FontWeight = FontWeight.SemiBold,
                TextWrapping = TextWrapping.Wrap
            };
            _resultPills = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };

            _loadBar = new ProgressBar
            {
                Minimum = 0,
                Maximum = 1,
                Value = 0,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = new SolidColorBrush(Color.Parse("#2a2a2a")),
                Foreground = new SolidColorBrush(Color.Parse("#4a9eff")),
                Margin = new Thickness(0, 10, 0, 0)
            };
            _loadText = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.Parse("#909090")),
                FontSize = 12,
                Margin = new Thickness(0, 6, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };

            StackPanel middle = new() { Spacing = 0 };
            middle.Children.Add(_verdict);
            middle.Children.Add(_resultPills);
            middle.Children.Add(_loadBar);
            middle.Children.Add(_loadText);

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

        private void SetHero(int? state, string verdict, string loadLine, double loadFrac, string badgeGlyph)
        {
            _verdict?.Text = verdict;
            _loadText?.Text = loadLine;
            _loadBar?.Value = Math.Clamp(double.IsNaN(loadFrac) ? 0 : loadFrac, 0, 1);
            _heroGlyph?.Text = badgeGlyph;
            
            if (_heroCard is null || _heroBadge is null || _heroGlyph is null || _loadBar is null || _verdict is null)
                return;

            (string border, string badgeBg, string glyphFg, string barFg) = state switch
            {
                0 => ("#1f5c38", "#12351f", "#4ade80", "#4ade80"),
                1 => ("#6b5a23", "#3a3014", "#fbbf24", "#fbbf24"),
                2 => ("#6b2530", "#3b141b", "#f87171", "#f87171"),
                _ => ("#2e2e2e", "#252525", "#909090", "#4a9eff")
            };

            _heroCard.BorderBrush = new SolidColorBrush(Color.Parse(border));
            _heroBadge.Background = new SolidColorBrush(Color.Parse(badgeBg));
            _heroGlyph.Foreground = new SolidColorBrush(Color.Parse(glyphFg));
            _loadBar.Foreground = new SolidColorBrush(Color.Parse(barFg));
            _verdict.Foreground = state is null ? new SolidColorBrush(Color.Parse("#c0c0c0")) : Brushes.White;
        }

        private Border BuildShipSection()
        {
            _blueprintBox = StyledComboBox();
            _blueprintBox.SelectionChanged += (_, _) =>
            {
                if (_updating)
                    return;

                ApplyBlueprintCounts();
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

            StackPanel content = new() { Spacing = 0 };
            content.Children.Add(FieldBlock("Blueprint - fills producers and consumers automatically", blueprintEditor, "Optional. Alternatively, enter block counts manually below."));
            content.Children.Add(_blueprintInfo);
            return SectionCard("1. Vessel", "Count the power blocks on board.", content);
        }

        private Border BuildEnvironmentSection()
        {
            _solarBox = NumberBox(Data.SolarEfficiencyPct, "0–100");
            _windBox = NumberBox(Data.WindEfficiencyPct, "0–100");
            _loadBox = NumberBox(Data.ActiveLoadPct, "0–100");

            StackPanel content = new() { Spacing = 0 };
            content.Children.Add(FieldBlock("Solar efficiency (%)", BuildPresetField(_solarBox, ("Dark", "0"), ("Dusk", "50"), ("Full sun", "100")), " Scales solar panel output. Use 0 in deep space shadow or on planets at night."));
            content.Children.Add(FieldBlock("Wind efficiency (%)", BuildPresetField(_windBox, ("Calm", "0"), ("Breeze", "50"), ("Storm", "100")), "Scales wind turbine output. Turbines only work in atmosphere."));
            content.Children.Add(FieldBlock("Active load (%)", BuildPresetField(_loadBox, ("Idle only", "0"), ("Half", "50"), ("Full load", "100")), "Share of operational consumption assumed running (refineries, assemblers, thrusters at full burn)."));
            return SectionCard("2. Conditions", "Sun, wind and how hard the grid is working.", content);
        }

        private static StackPanel BuildPresetField(TextBox box, params (string Label, string Value)[] presets)
        {
            StackPanel wrap = new() { Spacing = 0 };
            wrap.Children.Add(box);
            StackPanel row = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Margin = new Thickness(0, 8, 0, 0)
            };

            foreach ((string label, string value) in presets)
            {
                Button preset = SecondaryButton(label, small: true);
                preset.Click += (_, _) => box.Text = value;
                row.Children.Add(preset);
            }
            
            wrap.Children.Add(row);
            return wrap;
        }

        private Border BuildBlocksSection()
        {
            _powerRows = new StackPanel { Spacing = 8 };

            Button fillBtn = AccentButton("Fill from Blueprint");
            fillBtn.Click += (_, _) =>
            {
                BlueprintData? bp = SelectedBlueprint();
                if (bp is null)
                    return;

                FillCountsFromBlueprint(bp);
                RefreshPowerList();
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
                        Data.BlockCounts[kv.Key] = "0";
                    }
                }
                finally
                {
                    _updating = false;
                }
                
                RefreshPowerList();
            };

            _searchBox = new TextBox
            {
                PlaceholderText = "Search blocks",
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
            _searchBox.TextChanged += (_, _) => RefreshPowerList();

            _kindBox = StyledComboBox();
            _kindBox.ItemsSource = new List<string> { "All blocks", "Producers", "Consumers", "Storage" };
            _kindBox.SelectedIndex = 0;
            _kindBox.SelectionChanged += (_, _) => RefreshPowerList();
            _kindBox.MinWidth = 140;

            _gridBox = StyledComboBox();
            _gridBox.ItemsSource = new List<string> { "All grid sizes", "Large grid only", "Small grid only" };
            _gridBox.SelectedIndex = 0;
            _gridBox.SelectionChanged += (_, _) => RefreshPowerList();
            _gridBox.MinWidth = 130;

            _onlyUsedBox = new CheckBox
            {
                Content = "Configured only",
                Foreground = new SolidColorBrush(Color.Parse("#909090")),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            _onlyUsedBox.IsCheckedChanged += (_, _) => RefreshPowerList();

            _showZeroBox = new CheckBox
            {
                Content = "Show blocks without power data",
                Foreground = new SolidColorBrush(Color.Parse("#909090")),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            _showZeroBox.IsCheckedChanged += (_, _) => RefreshPowerList();

            _producerSummary = new TextBlock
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
                    new Border
                    {
                        Child = _searchBox,
                        MinWidth = 180,
                        Margin = new Thickness(0, 0, 8, 8)
                    },
                    new Border
                    {
                        Child = _kindBox,
                        Margin = new Thickness(0, 0, 8, 8)
                    },
                    new Border
                    {
                        Child = _gridBox,
                        Margin = new Thickness(0, 0, 8, 8)
                    },
                    new Border
                    {
                        Child = _onlyUsedBox,
                        Padding = new Thickness(4, 6, 0, 0),
                        Margin = new Thickness(0, 0, 8, 8)
                    },
                    new Border
                    {
                        Child = _showZeroBox,
                        Padding = new Thickness(4, 6, 0, 0),
                        Margin = new Thickness(0, 0, 8, 8)
                    }
                }
            };

            StackPanel actions = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Margin = new Thickness(0, 4, 0, 4),
                Children =
                {
                    fillBtn,
                    clearBtn,
                    _producerSummary
                }
            };

            StackPanel content = new() { Spacing = 0 };
            content.Children.Add(filters);
            content.Children.Add(actions);
            content.Children.Add(new Border { Height = 8 });
            content.Children.Add(_powerRows);
            return SectionCard("3. Power Blocks", "Enter how many of each block the grid carries. Fill copies the counts from the blueprint.", content);
        }

        private Border BuildBreakdownSection()
        {
            _consumerSummary = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.Parse("#909090")),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            };

            StackPanel content = new() { Spacing = 0 };
            content.Children.Add(_consumerSummary);
            return SectionCard("Breakdown", "Largest producers and consumers at the current counts.", content);
        }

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

        private static Button StepperButton(string text) => new()
        {
            Content = new TextBlock
            {
                Text = text,
                Foreground = new SolidColorBrush(Color.Parse("#c0c0c0")),
                FontSize = 14,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            },
            Background = new SolidColorBrush(Color.Parse("#252525")),
            BorderBrush = new SolidColorBrush(Color.Parse("#333333")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Width = 30,
            Height = 34,
            Padding = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand),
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

        private static string GroupKey(BlockData block)
            => $"{block.SubtypeId}|{block.GridSize}";

        private static bool IsSolar(BlockData b)
            => b.DefinitionKind.Contains("SolarPanel", StringComparison.OrdinalIgnoreCase);

        private static bool IsWind(BlockData b)
            => b.DefinitionKind.Contains("WindTurbine", StringComparison.OrdinalIgnoreCase);

        private static IReadOnlyDictionary<string, BlockData>? _groupsSource;

        private static List<PowerGroup>? _groupsCache;

        private static List<PowerGroup> BuildGroups()
        {
            IReadOnlyDictionary<string, BlockData> source = BlockManager.Blocks;
            List<PowerGroup>? cached = _groupsCache;
            if (cached is not null && ReferenceEquals(_groupsSource, source))
                return cached;

            List<PowerGroup> groups = [];
            foreach (BlockData block in source.Values)
            {
                double idle = block.RequiredPowerInput + block.ThrusterMinPowerConsumption;
                double active = block.OperationalPowerConsumption + Math.Max(0, block.ThrusterMaxPowerConsumption - block.ThrusterMinPowerConsumption);
                groups.Add(new PowerGroup(GroupKey(block), block.Name, block.GridSize, block.DefinitionKind, block.MaxPowerOutput, idle, active, block.MaxStoredPower, block.ThrusterMaxPowerConsumption, block.ThrusterMinPowerConsumption));
            }

            groups = groups
                .OrderByDescending(g => g.Output)
                .ThenByDescending(g => g.Idle + g.Active)
                .ThenBy(g => g.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            _groupsSource = source;
            _groupsCache = groups;
            return groups;
        }

        private static bool HasPowerData(PowerGroup g)
            => g.Output > 0 || g.Idle > 0 || g.Active > 0 || g.Storage > 0;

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

                await BlueprintManager.Init(promptOnLarge: false).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogManager.Warn($"PowerCalculator: blueprint load failed: {ex.Message}");
            }

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _blueprintLoadBtn?.IsEnabled = true;
                RefreshBlueprintBox();
                RebuildPowerRows();
                UpdateAll();
            });
        }

        private void ApplyBlueprintCounts()
        {
            BlueprintData? bp = SelectedBlueprint();
            if (bp is null)
                return;

            Data.SelectedBlueprint = bp.Name;
            FillCountsFromBlueprint(bp);
            RebuildPowerRows();
            UpdateBlueprintInfo(bp);
            UpdateAll();
        }

        private void FillCountsFromBlueprint(BlueprintData bp)
        {
            Dictionary<string, int> counts = new(StringComparer.OrdinalIgnoreCase);
            foreach (PlacedBlock pb in bp.PlacedBlocks)
            {
                string key = GroupKey(pb.Block);
                counts[key] = counts.GetValueOrDefault(key) + 1;
            }

            _updating = true;
            try
            {
                Data.BlockCounts.Clear();
                foreach ((string key, int count) in counts)
                    Data.BlockCounts[key] = count.ToString(CultureInfo.InvariantCulture);

                foreach ((string key, TextBox box) in _countBoxes)
                {
                    if (Data.BlockCounts.TryGetValue(key, out string? saved))
                    {
                        box.Text = saved;
                    }
                    else
                    {
                        box.Text = "0";
                        Data.BlockCounts[key] = "0";
                    }
                }
            }
            finally
            {
                _updating = false;
            }
        }

        private void UpdateBlueprintInfo(BlueprintData? bp = null)
        {
            if (_blueprintInfo is null)
                return;

            bp ??= SelectedBlueprint();
            if (bp is null)
            {
                _blueprintInfo.Text = BlueprintManager.Blueprints.Count == 0 ? "No blueprints loaded. Select Load to search for blueprints." : "Select a blueprint to fill producers and consumers automatically.";
                return;
            }

            int powerTypes = bp.PlacedBlocks
                .Select(pb => GroupKey(pb.Block))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            _blueprintInfo.Text = $"{bp.BlockCount:N0} blocks - {powerTypes:N0} distinct block types - values entered below";
        }

        private void RefreshPowerList()
        {
            RebuildPowerRows();
            UpdateAll();
        }

        private void RebuildPowerRows()
        {
            if (_powerRows is null || _rebuildingRows)
                return;

            _rebuildingRows = true;
            try
            {
                RebuildPowerRowsCore();
            }
            finally
            {
                _rebuildingRows = false;
            }
        }

        private void RebuildPowerRowsCore()
        {
            if (_powerRows is null)
                return;

            bool preserveUpdating = _updating;
            _updating = true;
            try
            {
                foreach ((string key, TextBox box) in _countBoxes)
                    Data.BlockCounts[key] = box.Text ?? "0";
            }
            finally
            {
                _updating = preserveUpdating;
            }

            _powerRows.Children.Clear();
            _countBoxes.Clear();
            _rowTotalBoxes.Clear();

            List<PowerGroup> groups = BuildGroups();
            List<PowerGroup> visible = ApplyFilter(groups);

            int totalCounted = groups.Sum(g => ParseCount(Data.BlockCounts.TryGetValue(g.Key, out string? s) ? s : "0"));
            int typesCounted = groups.Count(g => ParseCount(Data.BlockCounts.TryGetValue(g.Key, out string? s) ? s : "0") > 0);
            _producerSummary?.Text = groups.Count == 0 ? string.Empty : $"{totalCounted:N0} blocks - {typesCounted} types configured";

            if (groups.Count == 0)
            {
                _powerRows.Children.Add(new TextBlock
                {
                    Text = "No block data loaded. Verify the Space Engineers directory in Settings.",
                    Foreground = new SolidColorBrush(Color.Parse("#707070")),
                    FontSize = 13,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(4, 12)
                });

                return;
            }

            if (visible.Count == 0)
            {
                _powerRows.Children.Add(new TextBlock
                {
                    Text = "No blocks match the current filters.",
                    Foreground = new SolidColorBrush(Color.Parse("#707070")),
                    FontSize = 13,
                    Margin = new Thickness(4, 12)
                });

                return;
            }

            string? lastSection = null;
            foreach (PowerGroup group in visible)
            {
                string section = group.Output > 0 ? "Producers" : group.Storage > 0 && group.Idle + group.Active <= 0 ? "Storage" : "Consumers";
                if (!string.Equals(lastSection, section, StringComparison.OrdinalIgnoreCase))
                {
                    lastSection = section;
                    _powerRows.Children.Add(new TextBlock
                    {
                        Text = section,
                        Foreground = new SolidColorBrush(Color.Parse("#909090")),
                        FontSize = 12,
                        FontWeight = FontWeight.SemiBold,
                        Margin = new Thickness(4, 12, 4, 2)
                    });
                }

                _powerRows.Children.Add(BuildPowerRow(group));
            }
        }

        private List<PowerGroup> ApplyFilter(List<PowerGroup> groups)
        {
            string search = _searchBox?.Text?.Trim() ?? string.Empty;
            string kind = (_kindBox?.SelectedItem as string) ?? "All blocks";
            string grid = (_gridBox?.SelectedItem as string) ?? "All grid sizes";
            bool onlyUsed = _onlyUsedBox?.IsChecked == true;
            bool showZero = _showZeroBox?.IsChecked == true;

            return groups.Where(g =>
            {
                if (!showZero && !HasPowerData(g))
                    return false;

                if (kind == "Producers" && g.Output <= 0)
                    return false;

                if (kind == "Consumers" && g.Idle + g.Active <= 0)
                    return false;

                if (kind == "Storage" && g.Storage <= 0)
                    return false;

                if (grid == "Large grid only" && !string.Equals(g.CubeSize, "Large", StringComparison.OrdinalIgnoreCase))
                    return false;

                if (grid == "Small grid only" && !string.Equals(g.CubeSize, "Small", StringComparison.OrdinalIgnoreCase))
                    return false;

                if (onlyUsed && ParseCount(Data.BlockCounts.TryGetValue(g.Key, out string? s) ? s : "0") <= 0)
                    return false;

                if (!string.IsNullOrEmpty(search))
                {
                    string hay = $"{g.DisplayName} {g.Key} {g.Kind} {g.CubeSize}";
                    if (!hay.Contains(search, StringComparison.OrdinalIgnoreCase))
                        return false;
                }

                return true;
            }).ToList();
        }

        private Border BuildPowerRow(PowerGroup group)
        {
            TextBlock nameTb = new()
            {
                Text = $"{group.DisplayName} ({group.CubeSize})",
                Foreground = new SolidColorBrush(Color.Parse("#e0e0e0")),
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            TextBlock metaTb = new()
            {
                Text = PerUnitText(group),
                Foreground = new SolidColorBrush(Color.Parse("#707070")),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            };

            Data.BlockCounts.TryGetValue(group.Key, out string? saved);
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

                Data.BlockCounts[group.Key] = countBox.Text ?? "0";
                if (_onlyUsedBox?.IsChecked == true)
                {
                    RefreshPowerList();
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

            StackPanel left = new()
            {
                Spacing = 2,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { nameTb, metaTb }
            };

            Grid row = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            Grid.SetColumn(left, 0);

            StackPanel right = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    totalTb,
                    minusBtn,
                    countBox,
                    plusBtn
                }
            };

            totalTb.VerticalAlignment = VerticalAlignment.Center;
            totalTb.MinWidth = 110;
            Grid.SetColumn(right, 1);

            row.Children.Add(left);
            row.Children.Add(right);

            return new Border
            {
                Background = new SolidColorBrush(Color.Parse("#1e1e1e")),
                BorderBrush = new SolidColorBrush(Color.Parse("#2a2a2a")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10),
                Child = row
            };
        }

        private static string PerUnitText(PowerGroup g)
        {
            List<string> parts = [];
            if (g.Output > 0)
                parts.Add($"out {FormatMW(g.Output)}");

            if (g.Idle > 0)
                parts.Add($"idle {FormatMW(g.Idle)}");

            if (g.Active > 0)
                parts.Add($"+active {FormatMW(g.Active)}");

            if (g.Storage > 0)
                parts.Add($"stores {FormatMWh(g.Storage)}");

            return parts.Count > 0 ? string.Join(" - ", parts) + $" - {ShortKind(g.Kind)}" : ShortKind(g.Kind);
        }

        private static string ShortKind(string kind)
        {
            const string prefix = "MyObjectBuilder_";
            string shortKind = kind.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? kind[prefix.Length..] : kind;
            return string.IsNullOrWhiteSpace(shortKind) ? "Block" : shortKind;
        }

        private void AdjustCount(string key, int delta)
        {
            int current;

            if (_countBoxes.TryGetValue(key, out TextBox? box))
            {
                current = ParseCount(box.Text);
            }
            else
                current = ParseCount(Data.BlockCounts.TryGetValue(key, out string? s) ? s : "0");

            current = Math.Max(0, current + delta);
            Data.BlockCounts[key] = current.ToString(CultureInfo.InvariantCulture);
            if (box is not null && box.Text != Data.BlockCounts[key])
                box.Text = Data.BlockCounts[key];

            if (_onlyUsedBox?.IsChecked == true && current == 0 && delta < 0)
            {
                RefreshPowerList();
            }
            else
                UpdateAll();
        }

        private static int ParseCount(string? text)
            => int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? Math.Max(0, v) : 0;

        private static double ParsePct(string? text, double fallback)
            => double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? Math.Clamp(v, 0, 100) : fallback;

        private static string FormatMW(double mw) => mw switch
        {
            >= 100 => $"{mw:F0} MW",
            >= 1 => $"{mw:F2} MW",
            >= 0.01 => $"{mw * 1000:F0} kW",
            > 0 => $"{mw * 1000:F1} kW",
            _ => "0 MW"
        };

        private static string FormatMWh(double mwh) => mwh switch
        {
            >= 100 => $"{mwh:F0} MWh",
            >= 1 => $"{mwh:F2} MWh",
            > 0 => $"{mwh * 1000:F0} kWh",
            _ => "0 MWh"
        };

        private static string FormatSignedMW(double mw)
            => (mw >= 0 ? "+" : "−") + FormatMW(Math.Abs(mw));

        private static string FormatDuration(double hours)
        {
            if (double.IsNaN(hours) || double.IsInfinity(hours))
                return "-";

            if (hours <= 0)
                return "0 min";

            double minutes = hours * 60;
            if (minutes < 1)
                return $"{minutes * 60:F0} sec";

            if (minutes < 60)
                return $"{minutes:F0} min";

            if (hours < 48)
                return $"{(int)hours}h {(int)(minutes % 60):D2}m";

            return $"{hours / 24:F1} days";
        }

        private void UpdateAll()
        {
            if (_resultPills is null)
                return;

            Data.SolarEfficiencyPct = _solarBox?.Text ?? Data.SolarEfficiencyPct;
            Data.WindEfficiencyPct = _windBox?.Text ?? Data.WindEfficiencyPct;
            Data.ActiveLoadPct = _loadBox?.Text ?? Data.ActiveLoadPct;

            double solarEff = ParsePct(Data.SolarEfficiencyPct, 100) / 100;
            double windEff = ParsePct(Data.WindEfficiencyPct, 100) / 100;
            double loadPct = ParsePct(Data.ActiveLoadPct, 100) / 100;

            List<PowerGroup> groups = BuildGroups();

            double output = 0, idle = 0, peakActive = 0, storage = 0;
            Dictionary<string, double> outputBy = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, double> drawBy = new(StringComparer.OrdinalIgnoreCase);

            foreach (PowerGroup g in groups)
            {
                int count = ParseCount(Data.BlockCounts.TryGetValue(g.Key, out string? s) ? s : "0");
                if (count <= 0)
                    continue;

                BlockData? block = FindBlock(g.Key);
                double eff = 1.0;
                if (block is not null)
                {
                    if (IsSolar(block))
                    {
                        eff = solarEff;
                    }
                    else if (IsWind(block))
                        eff = windEff;
                }

                double gOut = count * g.Output * eff;
                double gIdle = count * g.Idle;
                double gActive = count * g.Active * loadPct;
                output += gOut;
                idle += gIdle;
                peakActive += gActive;
                storage += count * g.Storage;

                if (gOut > 0)
                    outputBy[g.DisplayName + $" ({g.CubeSize})"] = outputBy.GetValueOrDefault(g.DisplayName + $" ({g.CubeSize})") + gOut;

                double draw = gIdle + gActive;
                if (draw > 0)
                    drawBy[g.DisplayName + $" ({g.CubeSize})"] = drawBy.GetValueOrDefault(g.DisplayName + $" ({g.CubeSize})") + draw;

                if (_rowTotalBoxes.TryGetValue(g.Key, out TextBlock? totalTb))
                    totalTb.Text = RowTotalText(gOut, gIdle + gActive, count);
            }

            foreach ((string key, TextBlock totalTb) in _rowTotalBoxes)
            {
                int count = ParseCount(Data.BlockCounts.TryGetValue(key, out string? s) ? s : "0");
                if (count == 0)
                    totalTb.Text = string.Empty;
            }

            double activeDemand = idle + peakActive;
            double netIdle = output - idle;
            double netActive = output - activeDemand;
            bool anyConfigured = groups.Any(g => ParseCount(Data.BlockCounts.TryGetValue(g.Key, out string? s) ? s : "0") > 0);

            _resultPills.Children.Clear();
            AddPill(_resultPills, "Production", FormatMW(output));
            AddPill(_resultPills, "Idle demand", FormatMW(idle));
            AddPill(_resultPills, "Active demand", FormatMW(activeDemand));
            AddPill(_resultPills, "Storage", FormatMWh(storage));
            if (netActive < 0 && storage > 0)
            {
                AddPill(_resultPills, "Battery time (active)", FormatDuration(storage / -netActive), "#fbbf24");
            }
            else if (netIdle < 0 && storage > 0)
                AddPill(_resultPills, "Battery time (idle)", FormatDuration(storage / -netIdle), "#fbbf24");

            if (!anyConfigured)
            {
                SetHero(null, "Enter producers and consumers to calculate the power balance.", "No blocks configured yet.", 0, "?");
            }
            else if (netActive >= 0)
            {
                double frac = activeDemand > 0 ? activeDemand / Math.Max(output, 1e-9) : 0;
                SetHero(0, $"Surplus of {FormatMW(netActive)} at full load.", $"Grid load {frac:P0} of production - idle surplus {FormatSignedMW(netIdle)}.", frac, "✓");
            }
            else if (netIdle >= 0)
            {
                double frac = output > 0 ? activeDemand / output : 1;
                string battery = storage > 0 ? $" Batteries cover {FormatDuration(storage / -netActive)} at full load." : " Add reactors, engines or batteries.";
                SetHero(1, $"Shortfall of {FormatMW(-netActive)} under load - idle is fine ({FormatSignedMW(netIdle)}).", $"Overload {(frac - 1):P0} above production.{battery}", 1, "!");
            }
            else
            {
                double frac = output > 0 ? idle / output : 1;
                string battery = storage > 0 ? $" Batteries cover {FormatDuration(storage / -netIdle)} at idle." : " Add power production.";
                SetHero(2, $"Deficit of {FormatMW(-netIdle)} even at idle.", $"Demand is {frac:P0} of production.{battery}", 1, "✕");
            }

            UpdateBreakdown(outputBy, drawBy, output, activeDemand);

            Data.SolarEfficiencyPct = _solarBox?.Text ?? Data.SolarEfficiencyPct;
            Data.WindEfficiencyPct = _windBox?.Text ?? Data.WindEfficiencyPct;
            Data.ActiveLoadPct = _loadBox?.Text ?? Data.ActiveLoadPct;
        }

        private static string RowTotalText(double output, double draw, int count)
        {
            if (count <= 0)
                return string.Empty;

            if (output > 0 && draw > 0)
                return $"+{FormatMW(output)} / -{FormatMW(draw)}";

            if (output > 0)
                return $"+{FormatMW(output)}";

            return $"−{FormatMW(draw)}";
        }

        private void UpdateBreakdown(Dictionary<string, double> outputBy, Dictionary<string, double> drawBy, double output, double demand)
        {
            if (_consumerSummary is null)
                return;

            if (outputBy.Count == 0 && drawBy.Count == 0)
            {
                _consumerSummary.Text = "Nothing configured yet - set counts above or fill from a blueprint.";
                return;
            }

            List<string> lines = [];
            if (outputBy.Count > 0)
            {
                lines.Add("Top producers:");
                foreach ((string name, double mw) in outputBy.OrderByDescending(kv => kv.Value).Take(6))
                    lines.Add($"  • {name}: {FormatMW(mw)} ({(output > 0 ? mw / output : 0):P0} of production)");
            }
            if (drawBy.Count > 0)
            {
                if (lines.Count > 0)
                    lines.Add(string.Empty);

                lines.Add("Top consumers (idle + active share):");
                foreach ((string name, double mw) in drawBy.OrderByDescending(kv => kv.Value).Take(8))
                    lines.Add($"  • {name}: {FormatMW(mw)} ({(demand > 0 ? mw / demand : 0):P0} of demand)");
            }

            _consumerSummary.Text = string.Join(Environment.NewLine, lines);
        }

        private static BlockData? FindBlock(string key)
        {
            foreach (KeyValuePair<string, BlockData> kv in BlockManager.Blocks)
            {
                if (GroupKey(kv.Value).Equals(key, StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
            }
            
            return null;
        }

        public override void OnClicked()
        {
            LogManager.Debug("Opened PowerCalculator");
            Data = DataManager.LoadData<PowerData>(this) ?? new PowerData();
            _solarBox?.Text = Data.SolarEfficiencyPct;
            _windBox?.Text = Data.WindEfficiencyPct;
            _loadBox?.Text = Data.ActiveLoadPct;
            RefreshBlueprintBox();
            RebuildPowerRows();
            UpdateAll();
            _ = LoadDataAsync();
        }

        public override void OnClosed()
        {
            LogManager.Debug("Closed PowerCalculator");
            if (_solarBox is not null)
                Data.SolarEfficiencyPct = _solarBox.Text ?? Data.SolarEfficiencyPct;

            if (_windBox is not null)
                Data.WindEfficiencyPct = _windBox.Text ?? Data.WindEfficiencyPct;

            if (_loadBox is not null)
                Data.ActiveLoadPct = _loadBox.Text ?? Data.ActiveLoadPct;

            DataManager.SaveData(this, Data);
            try
            {
                _loadCts?.Cancel();
            }
            catch (ObjectDisposedException) { }
        }
    }
}