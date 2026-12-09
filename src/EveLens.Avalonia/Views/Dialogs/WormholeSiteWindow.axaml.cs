// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using EveLens.Common.Data;
using EveLens.Common.ViewModels;

namespace EveLens.Avalonia.Views.Dialogs
{
    /// <summary>
    /// Details for one wormhole combat site: each wave with its DPS and value, the spawns inside
    /// it, the blue loot the site pays, and the ISK/hour estimate.
    /// </summary>
    /// <remarks>
    /// Rows are plain controls rather than a bound list because the project wires views from
    /// code-behind (Law 17/18); every string comes from <see cref="WormholeSiteViewModel"/>.
    /// </remarks>
    public partial class WormholeSiteWindow : Window
    {
        /// <summary>Initializes a new instance of the dialog.</summary>
        public WormholeSiteWindow()
        {
            InitializeComponent();
        }

        /// <inheritdoc />
        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            Apply();
        }

        private void Apply()
        {
            if (DataContext is not WormholeSiteViewModel vm)
                return;

            Title = vm.TitleText;
            TitleText.Text = vm.TitleText;
            SubtitleText.Text = vm.SubtitleText;
            PlannedText.Text = vm.PlannedText;
            PlannedText.IsVisible = vm.HasPlan;

            WavesTitleText.Text = vm.WavesTitle;
            LootTitleText.Text = vm.LootTitle;
            TotalsTitleText.Text = vm.TotalsTitle;
            CloseButton.Content = vm.CloseText;

            TotalIskText.Text = vm.TotalIskText;
            TotalEhpText.Text = vm.TotalEhpText;
            IskPerEhpText.Text = vm.IskPerEhpText;

            BuildWaves(vm);
            BuildLoot(vm);
            BuildDpsRows(vm);
            BuildCapital(vm);
        }

        /// <summary>
        /// Renders the capital escalation separately: it only spawns when a capital warps in, so
        /// folding it into wave 1 would overstate what a sub-capital fleet actually faces.
        /// </summary>
        private void BuildCapital(WormholeSiteViewModel vm)
        {
            CapitalPanel.Children.Clear();
            CapitalCard.IsVisible = vm.HasCapital;

            if (!vm.HasCapital)
                return;

            CapitalTitleText.Text = vm.CapitalTitle;
            CapitalIskText.Text = vm.CapitalIskText;

            foreach (WormholeWaveEntry entry in vm.CapitalSpawns)
                CapitalPanel.Children.Add(BuildSpawnRow(entry));
        }

        private void BuildWaves(WormholeSiteViewModel vm)
        {
            WavesPanel.Children.Clear();

            foreach (WormholeWave wave in vm.Waves)
            {
                var header = new TextBlock
                {
                    Text = WormholeSiteViewModel.FormatWaveHeader(wave),
                    FontSize = 11,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = Brush("EveTextPrimaryBrush"),
                    Margin = new Thickness(0, 0, 0, 4),
                };
                WavesPanel.Children.Add(header);

                foreach (WormholeWaveEntry entry in wave.Spawns)
                    WavesPanel.Children.Add(BuildSpawnRow(entry));
            }
        }

        /// <summary>Side of every sleeper glyph in a spawn row, hull and EWar alike.</summary>
        private const double SpawnIconSize = 16;

        /// <summary>
        /// One spawn line: the sleeper's hull icon, the count and name, the orbit distance, and
        /// the EWar icons plus any behaviour tags.
        /// </summary>
        private static Control BuildSpawnRow(WormholeWaveEntry entry)
        {
            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
                Margin = new Thickness(12, 1, 0, 1),
            };

            Control marker = (Control?)Icon(SleeperIcons.ForKind(entry.Sleeper.Kind), SpawnIconSize) ?? new TextBlock
            {
                Text = WormholeSiteViewModel.MarkerFor(entry.Sleeper.Kind),
                FontSize = 11,
                Foreground = Brush(WormholeSiteViewModel.MarkerBrushKey(entry.Sleeper.Kind)),
                VerticalAlignment = VerticalAlignment.Center,
            };
            marker.Margin = new Thickness(0, 0, 6, 0);
            marker.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(marker, 0);

            var name = new TextBlock
            {
                Text = WormholeSiteViewModel.FormatSpawnName(entry),
                FontSize = 11,
                Foreground = Brush("EveTextPrimaryBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Grid.SetColumn(name, 1);

            var orbit = new TextBlock
            {
                Text = WormholeSiteViewModel.FormatSpawnOrbit(entry),
                FontSize = 10,
                Foreground = Brush("EveTextDisabledBrush"),
                Margin = new Thickness(8, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(orbit, 2);

            var abilities = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 3,
                VerticalAlignment = VerticalAlignment.Center,
            };

            var plainTags = new List<string>();
            foreach (string tag in entry.Tags)
            {
                Bitmap? icon = SleeperIcons.ForTag(tag);
                if (icon is not null)
                {
                    // Same size as the hull icon: these are the symbols players already know
                    // from the in-game overview, so they read best at equal weight.
                    abilities.Children.Add(Icon(icon, SpawnIconSize)!);
                }
                else
                {
                    plainTags.Add(tag);
                }
            }

            if (plainTags.Count > 0)
            {
                abilities.Children.Add(new TextBlock
                {
                    Text = string.Join(" · ", plainTags),
                    FontSize = 10,
                    Foreground = Brush(WormholeSiteViewModel.IsTrigger(entry)
                        ? "EveErrorRedBrush"
                        : "EveTextSecondaryBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 0, 0),
                });
            }

            Grid.SetColumn(abilities, 3);

            row.Children.Add(marker);
            row.Children.Add(name);
            row.Children.Add(orbit);
            row.Children.Add(abilities);
            return row;
        }

        private static Image? Icon(Bitmap? bitmap, double size) => bitmap is null
            ? null
            : new Image
            {
                Source = bitmap,
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
            };

        private void BuildLoot(WormholeSiteViewModel vm)
        {
            LootRowsPanel.Children.Clear();
            foreach (WormholeLootLine line in vm.Loot)
            {
                LootRowsPanel.Children.Add(SimpleRow(
                    $"{line.Item} × {line.Count} · {InjectorCostViewModel.FormatIsk(line.IskValue)}",
                    "EveSuccessGreenBrush",
                    11));
            }
        }

        private void BuildDpsRows(WormholeSiteViewModel vm)
        {
            DpsRowsPanel.Children.Clear();
            foreach (int dps in WormholeSiteViewModel.DpsScenarios)
            {
                DpsRowsPanel.Children.Add(SimpleRow(
                    vm.IskPerHourText(dps), "EveTextSecondaryBrush", 11));
            }
        }

        private static TextBlock SimpleRow(string text, string brushKey, double fontSize) => new()
        {
            Text = text,
            FontSize = fontSize,
            Foreground = Brush(brushKey),
            TextWrapping = TextWrapping.Wrap,
        };

        private static IBrush Brush(string resourceKey)
            => (IBrush)Application.Current!.FindResource(resourceKey)!;

        private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
    }
}
