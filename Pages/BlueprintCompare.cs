// -----------------------------------------------------------------------
// <copyright file="BlueprintCompare.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SEUtilityTools.API.Binary;
using SEUtilityTools.API.Data;
using SEUtilityTools.API.Helpers;
using SEUtilityTools.API.Interface;

namespace SEUtilityTools.Pages
{
    public class BlueprintCompare : API.Interface.Page
    {
        public class CompareData : PageData, IBinSerializable<CompareData>, ILegacyBinSerializable<CompareData>
        {
            public string SelectedA { get; set; } = string.Empty;
            public string SelectedB { get; set; } = string.Empty;

            public override void Write(ref BinWriter writer)
            {
                writer.WriteString(SelectedA);
                writer.WriteString(SelectedB);
            }

            public static CompareData Read(ref BinReader reader) => new()
            {
                SelectedA = reader.ReadString(),
                SelectedB = reader.ReadString(),
            };

            public static CompareData ReadLegacy(Dictionary<string, object?> members) => new()
            {
                SelectedA = LegacyValues.GetString(members, "SelectedA"),
                SelectedB = LegacyValues.GetString(members, "SelectedB"),
            };
        }

        public CompareData Data { get; set; } = new();

        public override string PageName => nameof(BlueprintCompare);
        public override string Description => "Compare two blueprints side by side";

        private ComboBox? _boxA;
        private ComboBox? _boxB;
        private Panel? _resultArea;
        private TextBlock? _statusText;
        private bool _updating;
        private CancellationTokenSource? _loadCts;
        private CancellationTokenSource? _detailCts;
        private int _detailRequestId;

        private sealed record SummaryStats(int TotalPCU, int BlockCount, int LargeBlocks, int SmallBlocks, int UniqueTypes, double MassKg, int UnknownComponents, Dictionary<string, int> Materials, Dictionary<string, int> BlockCounts);

        private sealed record CompareModel(SummaryStats A, SummaryStats B);

        public override Control CreateContent()
        {
            Grid root = new()
            {
                RowDefinitions = new RowDefinitions("Auto,*"),
                Background = new SolidColorBrush(Color.Parse("#0f0f0f"))
            };

            StackPanel header = new() { Margin = new Thickness(28, 24, 28, 0) };
            header.Children.Add(new TextBlock
            {
                Text = "Blueprint Compare",
                Foreground = Brushes.White,
                FontSize = 22,
                FontWeight = FontWeight.Bold
            });

            header.Children.Add(new TextBlock
            {
                Text = "Select two blueprints to compare PCU, blocks, mass and material cost.",
                Foreground = new SolidColorBrush(Color.Parse("#707070")),
                FontSize = 13,
                Margin = new Thickness(0, 4, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });

            header.Children.Add(BuildPickerCard());
            _statusText = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.Parse("#505050")),
                FontSize = 12,
                Margin = new Thickness(0, 10, 0, 0)
            };

            header.Children.Add(_statusText);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            _resultArea = new Panel { Background = new SolidColorBrush(Color.Parse("#0f0f0f")) };
            ScrollViewer scroll = new()
            {
                Content = _resultArea,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 8, 0, 0)
            };
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            RefreshBoxes();
            ScheduleUpdate();
            _ = EnsureBlueprintsLoadedAsync();

            return root;
        }

        private Border BuildPickerCard()
        {
            _boxA = StyledComboBox();
            _boxB = StyledComboBox();
            _boxA.SelectionChanged += (_, _) =>
            {
                if (_updating)
                    return;

                if (_boxA.SelectedItem is string s)
                    Data.SelectedA = s;

                ScheduleUpdate();
            };

            _boxB.SelectionChanged += (_, _) =>
            {
                if (_updating)
                    return;

                if (_boxB.SelectedItem is string s)
                    Data.SelectedB = s;

                ScheduleUpdate();
            };

            Button swapBtn = new()
            {
                Content = new TextBlock { Text = "⇄ Swap", Foreground = new SolidColorBrush(Color.Parse("#c0c0c0")), FontSize = 13 },
                Background = new SolidColorBrush(Color.Parse("#252525")),
                BorderBrush = new SolidColorBrush(Color.Parse("#333333")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(14, 9),
                Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                VerticalAlignment = VerticalAlignment.Bottom
            };

            swapBtn.Click += (_, _) =>
            {
                (Data.SelectedA, Data.SelectedB) = (Data.SelectedB, Data.SelectedA);
                RefreshBoxes();
                ScheduleUpdate();
            };

            Button reloadBtn = new()
            {
                Content = new TextBlock { Text = "Reload", Foreground = new SolidColorBrush(Color.Parse("#c0c0c0")), FontSize = 13 },
                Background = new SolidColorBrush(Color.Parse("#252525")),
                BorderBrush = new SolidColorBrush(Color.Parse("#333333")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(14, 9),
                Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                VerticalAlignment = VerticalAlignment.Bottom
            };

            reloadBtn.Click += async (_, _) =>
            {
                reloadBtn.IsEnabled = false;
                try { await EnsureBlueprintsLoadedAsync(force: true).ConfigureAwait(false); }
                finally
                {
                    await Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        reloadBtn.IsEnabled = true;
                        RefreshBoxes();
                        ScheduleUpdate();
                    });
                }
            };

            Grid grid = new()
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto,*,Auto"),
                Margin = new Thickness(0, 16, 0, 0)
            };
            
            StackPanel colA = new() { Spacing = 0 };
            colA.Children.Add(FieldLabel("Blueprint A"));
            colA.Children.Add(_boxA);
            Grid.SetColumn(colA, 0);
            Grid.SetColumn(swapBtn, 1);
            swapBtn.Margin = new Thickness(8, 0);
            StackPanel colB = new() { Spacing = 0 };
            colB.Children.Add(FieldLabel("Blueprint B"));
            colB.Children.Add(_boxB);
            Grid.SetColumn(colB, 2);
            Grid.SetColumn(reloadBtn, 3);
            reloadBtn.Margin = new Thickness(8, 0, 0, 0);
            grid.Children.Add(colA);
            grid.Children.Add(swapBtn);
            grid.Children.Add(colB);
            grid.Children.Add(reloadBtn);

            return new Border
            {
                Background = new SolidColorBrush(Color.Parse("#161616")),
                BorderBrush = new SolidColorBrush(Color.Parse("#252525")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(18),
                Margin = new Thickness(0, 0, 0, 4),
                Child = grid
            };
        }

        private static TextBlock FieldLabel(string text) => new()
        {
            Text = text,
            Foreground = new SolidColorBrush(Color.Parse("#909090")),
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 6)
        };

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

        private void RefreshBoxes()
        {
            if (_boxA is null || _boxB is null)
                return;

            _updating = true;
            try
            {
                List<string> names = BlueprintManager.Blueprints.Select(b => b.Name).ToList();
                _boxA.ItemsSource = names;
                _boxB.ItemsSource = names.ToList();
                _boxA.SelectedIndex = names.FindIndex(n => n.Equals(Data.SelectedA, StringComparison.OrdinalIgnoreCase));
                _boxB.SelectedIndex = names.FindIndex(n => n.Equals(Data.SelectedB, StringComparison.OrdinalIgnoreCase));

                if (_boxA.SelectedIndex < 0 && names.Count > 0)
                {
                    _boxA.SelectedIndex = 0;
                    Data.SelectedA = names[0];
                }

                if (_boxB.SelectedIndex < 0 && names.Count > 1)
                {
                    _boxB.SelectedIndex = 1;
                    Data.SelectedB = names[1];
                }
            }
            finally { _updating = false; }
        }

        private static BlueprintData? FindByName(string name)
            => BlueprintManager.Blueprints.FirstOrDefault(b => b.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        private async Task EnsureBlueprintsLoadedAsync(bool force = false)
        {
            if (!force && BlueprintManager.Blueprints.Count > 0)
            {
                if (!ComponentManager.IsLoaded)
                    await ComponentManager.ReloadAsync().ConfigureAwait(false);

                await Dispatcher.UIThread.InvokeAsync(() => { RefreshBoxes(); ScheduleUpdate(); });
                return;
            }

            _loadCts?.Cancel();
            _loadCts?.Dispose();
            CancellationTokenSource cts = new();
            _loadCts = cts;
            try
            {
                if (BlockManager.Blocks.Count == 0)
                    await BlockManager.Init().ConfigureAwait(false);

                if (!ComponentManager.IsLoaded)
                    await ComponentManager.ReloadAsync(cts.Token).ConfigureAwait(false);

                if (force)
                    BlueprintManager.Clear();

                await BlueprintManager.Init(promptOnLarge: false, ct: cts.Token).ConfigureAwait(false);
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (cts.IsCancellationRequested)
                        return;

                    RefreshBoxes();
                    ScheduleUpdate();
                });
            }
            catch (OperationCanceledException) { }
            catch (InvalidOperationException ex) { LogManager.Debug($"BlueprintCompare: load skipped: {ex.Message}"); }
            catch (Exception ex) { LogManager.Warn($"BlueprintCompare: load failed: {ex.Message}"); }
        }

        private void ScheduleUpdate()
        {
            if (_resultArea is null)
                return;

            int requestId = Interlocked.Increment(ref _detailRequestId);
            _detailCts?.Cancel();
            _detailCts?.Dispose();
            CancellationTokenSource cts = new();
            _detailCts = cts;
            _ = BuildAndRenderAsync(requestId, cts.Token);
        }

        private async Task BuildAndRenderAsync(int requestId, CancellationToken ct)
        {
            try
            {
                BlueprintData? a = FindByName(Data.SelectedA);
                BlueprintData? b = FindByName(Data.SelectedB);
                if (a is null || b is null)
                {
                    await Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        if (requestId != Volatile.Read(ref _detailRequestId) || _resultArea is null)
                            return;

                        ShowPlaceholder(a is null && b is null ? "No blueprints loaded. Press Reload to scan your local folder." : "Select two different blueprints above to compare.");
                    });

                    return;
                }

                CompareModel model = await Task.Run(() => new CompareModel(BuildStats(a, ct), BuildStats(b, ct)), ct).ConfigureAwait(false);
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (ct.IsCancellationRequested || requestId != Volatile.Read(ref _detailRequestId) || _resultArea is null)
                        return;

                    RenderComparison(a, b, model);
                });
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { LogManager.Warn($"BlueprintCompare: build failed: {ex.Message}"); }
        }

        private static SummaryStats BuildStats(BlueprintData bp, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Dictionary<string, int> materials = new(StringComparer.OrdinalIgnoreCase);
            foreach (BlockData block in bp.Blocks)
            {
                foreach ((string mat, int count) in block.Material)
                {
                    materials[mat] = materials.GetValueOrDefault(mat) + count;
                }
            }

            Dictionary<string, int> blocks = new(StringComparer.OrdinalIgnoreCase);
            foreach (BlockData block in bp.Blocks)
            {
                string key = $"{block.Name} ({block.GridSize})";
                blocks[key] = blocks.GetValueOrDefault(key) + 1;
            }

            double mass = double.NaN;
            int unknown = 0;
            if (ComponentManager.IsLoaded)
                mass = ComponentManager.BlueprintMass(bp, out unknown);

            return new SummaryStats(
                bp.TotalPCU, bp.BlockCount,
                bp.Blocks.Count(x => x.GridSize == "Large"), bp.Blocks.Count(x => x.GridSize == "Small"),
                bp.Blocks.Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                mass, unknown, materials, blocks
            );
        }

        private void ShowPlaceholder(string text)
        {
            if (_resultArea is null)
                return;

            _resultArea.Children.Clear();
            _resultArea.Children.Add(new TextBlock
            {
                Text = text,
                Foreground = new SolidColorBrush(Color.Parse("#404040")),
                FontSize = 14,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 60, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center
            });

            _statusText?.Text = string.Empty;
        }

        private void RenderComparison(BlueprintData a, BlueprintData b, CompareModel m)
        {
            if (_resultArea is null)
                return;

            _resultArea.Children.Clear();

            _statusText?.Text = a.Name.Equals(b.Name, StringComparison.OrdinalIgnoreCase) ? "Heads up: both slots point at the same blueprint - deltas will be zero." : $"{BlueprintManager.Blueprints.Count} blueprints loaded.";

            StackPanel body = new() 
            {
                Spacing = 0,
                Margin = new Thickness(28, 8, 28, 24)
            };

            body.Children.Add(BuildVersusHeader(a, b));

            body.Children.Add(SectionTitle("Summary"));
            WrapPanel pills = new();
            AddDeltaPill(pills, "Total PCU", m.A.TotalPCU, m.B.TotalPCU, "N0");
            AddDeltaPill(pills, "Blocks", m.A.BlockCount, m.B.BlockCount, "N0");
            AddDeltaPill(pills, "Large", m.A.LargeBlocks, m.B.LargeBlocks, "N0");
            AddDeltaPill(pills, "Small", m.A.SmallBlocks, m.B.SmallBlocks, "N0");
            AddDeltaPill(pills, "Unique", m.A.UniqueTypes, m.B.UniqueTypes, "N0");
            if (!double.IsNaN(m.A.MassKg) && !double.IsNaN(m.B.MassKg))
                AddDeltaPill(pills, "Mass", m.A.MassKg, m.B.MassKg, "kg");
                
            body.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#161616")),
                BorderBrush = new SolidColorBrush(Color.Parse("#252525")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16),
                Margin = new Thickness(0, 0, 0, 16),
                Child = pills
            });

            body.Children.Add(SectionTitle($"Materials - {UnionCount(m.A.Materials, m.B.Materials)} types"));
            body.Children.Add(BuildDiffTable(
                DiffRows(m.A.Materials, m.B.Materials),
                ("Material", "*"),
                ("A", "110"),
                ("B", "110"),
                ("Δ (B-A)", "110")
            ));

            body.Children.Add(SectionTitle($"Blocks - {UnionCount(m.A.BlockCounts, m.B.BlockCounts)} types"));
            body.Children.Add(BuildDiffTable(
                DiffRows(m.A.BlockCounts, m.B.BlockCounts),
                ("Block", "*"),
                ("A", "110"),
                ("B", "110"),
                ("Δ (B-A)", "110")
            ));

            _resultArea.Children.Add(body);
        }

        private static int UnionCount(Dictionary<string, int> x, Dictionary<string, int> y)
        {
            HashSet<string> keys = new(x.Keys, StringComparer.OrdinalIgnoreCase);
            keys.UnionWith(y.Keys);
            return keys.Count;
        }

        private static List<(string Name, int A, int B, int Delta)> DiffRows(Dictionary<string, int> a, Dictionary<string, int> b)
            => a.Keys.Union(b.Keys, StringComparer.OrdinalIgnoreCase)
                .Select(k => (k, a.GetValueOrDefault(k), b.GetValueOrDefault(k)))
                .Select(t => (t.Item1, t.Item2, t.Item3, t.Item3 - t.Item2))
                .OrderByDescending(r => Math.Abs(r.Item4))
                .ThenByDescending(r => r.Item2 + r.Item3)
                .ThenBy(r => r.Item1, StringComparer.OrdinalIgnoreCase)
                .ToList();

        private static Border BuildVersusHeader(BlueprintData a, BlueprintData b)
        {
            Control Thumb(BlueprintData bp) => new Border
            {
                Width = 48, Height = 48,
                CornerRadius = new CornerRadius(8),
                ClipToBounds = true,
                Background = new SolidColorBrush(Color.Parse("#1a1a1a")),
                Child = new Image
                {
                    Source = bp.Icon,
                    Stretch = Stretch.UniformToFill
                }
            };

            TextBlock Name(string t) => new()
            {
                Text = t, Foreground = Brushes.White, FontSize = 15,
                FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap
            };

            TextBlock Sub(string t) => new()
            {
                Text = t, Foreground = new SolidColorBrush(Color.Parse("#707070")),
                FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis
            };

            StackPanel sideA = new() { Spacing = 6 };
            sideA.Children.Add(Thumb(a));
            sideA.Children.Add(Name(a.Name));
            sideA.Children.Add(Sub($"{a.BlockCount:N0} blocks - {a.TotalPCU:N0} PCU"));

            StackPanel sideB = new() { Spacing = 6 };
            sideB.Children.Add(Thumb(b));
            sideB.Children.Add(Name(b.Name));
            sideB.Children.Add(Sub($"{b.BlockCount:N0} blocks - {b.TotalPCU:N0} PCU"));

            Grid grid = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto,*") };
            Border cardA = Card(sideA);
            Border cardB = Card(sideB);
            TextBlock vs = new()
            {
                Text = "VS",
                Foreground = new SolidColorBrush(Color.Parse("#505050")),
                FontSize = 13,
                FontWeight = FontWeight.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0)
            };

            Grid.SetColumn(cardA, 0);
            Grid.SetColumn(vs, 1);
            Grid.SetColumn(cardB, 2);
            grid.Children.Add(cardA);
            grid.Children.Add(vs);
            grid.Children.Add(cardB);
            return new Border 
            {
                Child = grid,
                Margin = new Thickness(0, 0, 0, 16)
            };
        }

        private static Border Card(Control inner) => new()
        {
            Background = new SolidColorBrush(Color.Parse("#161616")),
            BorderBrush = new SolidColorBrush(Color.Parse("#252525")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Child = inner
        };

        private static TextBlock SectionTitle(string text) => new()
        {
            Text = text.ToUpperInvariant(),
            Foreground = new SolidColorBrush(Color.Parse("#505050")),
            FontSize = 11, FontWeight = FontWeight.SemiBold, LetterSpacing = 0.5,
            Margin = new Thickness(0, 0, 0, 8)
        };

        private static void AddDeltaPill(WrapPanel parent, string label, double a, double b, string format)
        {
            double delta = b - a;
            string fmtVal = format == "kg" ? $"{a:N0} kg → {b:N0} kg" : $"{a.ToString("N0")} → {b.ToString("N0")}";
            string fmtDelta = (delta >= 0 ? "+" : "") + (format == "kg" ? $"{delta:N0} kg" : $"{delta:N0}");
            string color = delta == 0 ? "#909090" : delta > 0 ? "#f0a35e" : "#4ade80";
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
                    Orientation = Orientation.Horizontal, Spacing = 6,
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
                            Text = fmtVal,
                            Foreground = Brushes.White,
                            FontSize = 12,
                            FontWeight = FontWeight.SemiBold
                        },
                        new TextBlock
                        {
                            Text = $"({fmtDelta})",
                            Foreground = new SolidColorBrush(Color.Parse(color)),
                            FontSize = 12,
                            FontWeight = FontWeight.SemiBold
                        }
                    }
                }
            });
        }

        private static Border BuildDiffTable(List<(string Name, int A, int B, int Delta)> rows, params (string Header, string Width)[] cols)
        {
            Grid table = new()
            {
                RowDefinitions = new RowDefinitions("Auto,*")
            };

            Grid header = new()
            {
                ColumnDefinitions = new ColumnDefinitions(string.Join(",", cols.Select(c => c.Width))),
                Margin = new Thickness(12, 0, 12, 8)
            };
            
            for (int i = 0; i < cols.Length; i++)
            {
                TextBlock tb = new()
                {
                    Text = cols[i].Header.ToUpperInvariant(),
                    Foreground = new SolidColorBrush(Color.Parse("#505050")),
                    FontSize = 11, FontWeight = FontWeight.SemiBold, LetterSpacing = 0.5
                };

                if (i > 0) 
                    tb.HorizontalAlignment = HorizontalAlignment.Right;

                Grid.SetColumn(tb, i);
                header.Children.Add(tb);
            }

            Border headerBorder = new()
            {
                BorderBrush = new SolidColorBrush(Color.Parse("#252525")),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 0, 0, 8),
                Child = header
            };

            Grid.SetRow(headerBorder, 0);
            table.Children.Add(headerBorder);

            StackPanel rowsPanel = new();
            if (rows.Count == 0)
            {
                rowsPanel.Children.Add(new TextBlock
                {
                    Text = "No differences",
                    Foreground = new SolidColorBrush(Color.Parse("#484848")),
                    FontSize = 13,
                    Margin = new Thickness(12, 12)
                });
            }

            foreach ((string name, int av, int bv, int d) in rows.Take(400))
            {
                Grid row = new()
                {
                    ColumnDefinitions = new ColumnDefinitions(string.Join(",", cols.Select(c => c.Width)))
                };

                TextBlock nameTb = new()
                {
                    Text = name, Foreground = new SolidColorBrush(Color.Parse("#c0c0c0")),
                    FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center
                };

                Grid.SetColumn(nameTb, 0);
                row.Children.Add(nameTb);
                AddNumCell(row, 1, $"{av:N0}", "#c0c0c0");
                AddNumCell(row, 2, $"{bv:N0}", "#c0c0c0");
                AddNumCell(row, 3, (d >= 0 ? "+" : "") + $"{d:N0}", d == 0 ? "#555555" : d > 0 ? "#f0a35e" : "#4ade80", bold: d != 0);
                rowsPanel.Children.Add(new Border
                {
                    BorderBrush = new SolidColorBrush(Color.Parse("#1c1c1c")),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Padding = new Thickness(12, 9),
                    Child = row
                });
            }
            if (rows.Count > 400)
            {
                rowsPanel.Children.Add(new TextBlock
                {
                    Text = $"…and {rows.Count - 400:N0} more rows (narrow the selection to see less)",
                    Foreground = new SolidColorBrush(Color.Parse("#505050")),
                    FontSize = 12, Margin = new Thickness(12, 10)
                });
            }

            ScrollViewer scroll = new()
            {
                Content = rowsPanel,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 320
            };
            
            Grid.SetRow(scroll, 1);
            table.Children.Add(scroll);

            return new Border
            {
                Background = new SolidColorBrush(Color.Parse("#161616")),
                BorderBrush = new SolidColorBrush(Color.Parse("#252525")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 12, 8, 8),
                Margin = new Thickness(0, 0, 0, 16),
                Child = table
            };
        }

        private static void AddNumCell(Grid row, int col, string text, string color, bool bold = false)
        {
            TextBlock tb = new()
            {
                Text = text,
                Foreground = new SolidColorBrush(Color.Parse(color)),
                FontSize = 13, HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (bold)
                tb.FontWeight = FontWeight.SemiBold;
                
            Grid.SetColumn(tb, col);
            row.Children.Add(tb);
        }

        private static string FormatMass(double kg) => kg switch
        {
            >= 1_000_000 => $"{kg / 1_000_000:F2} Mkg",
            >= 1_000 => $"{kg / 1_000:F1} t",
            _ => $"{kg:N0} kg"
        };

        public override void OnClicked()
        {
            LogManager.Debug("Opened BlueprintCompare");
            Data = DataManager.LoadData<CompareData>(this) ?? new CompareData();
            RefreshBoxes();
            ScheduleUpdate();
            _ = EnsureBlueprintsLoadedAsync();
        }

        public override void OnClosed()
        {
            LogManager.Debug("Closed BlueprintCompare");
            DataManager.SaveData(this, Data);
            try { _loadCts?.Cancel(); } catch (ObjectDisposedException) { }
            try { _detailCts?.Cancel(); } catch (ObjectDisposedException) { }
        }
    }
}