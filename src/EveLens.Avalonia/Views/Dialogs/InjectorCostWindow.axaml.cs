// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using EveLens.Common.Data;
using EveLens.Common.ViewModels;

namespace EveLens.Avalonia.Views.Dialogs
{
    /// <summary>
    /// Modal breakdown of what a plan costs in skill injectors, and how many wormhole sites it
    /// takes to earn that ISK. Opened from the plan header chip; the header stays a one-line
    /// summary so the band above the skill list remains scannable.
    /// </summary>
    /// <remarks>
    /// Follows the project convention of the view only wiring controls (Law 18): every number and
    /// every label comes from <see cref="InjectorCostViewModel"/>.
    /// </remarks>
    public partial class InjectorCostWindow : Window
    {
        private InjectorCostViewModel? _viewModel;

        /// <summary>Initializes a new instance of the dialog.</summary>
        public InjectorCostWindow()
        {
            InitializeComponent();
        }

        /// <inheritdoc />
        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            _viewModel = DataContext as InjectorCostViewModel;
            Apply();
        }

        private void Apply()
        {
            if (_viewModel is not InjectorCostViewModel vm)
                return;

            Title = vm.TitleText;
            TitleText.Text = vm.TitleText;
            PlanLineText.Text = vm.PlanLine;

            NeededSpText.Text = vm.NeededSpText;
            CurrentSpText.Text = vm.CurrentSpText;
            FinishText.Text = vm.FinishText;

            NoDeficitText.Text = vm.NoDeficitText;
            NoDeficitText.IsVisible = vm.HasNoDeficit;

            // The two plan cards are meaningless when there is nothing left to inject.
            LargeOnlyCard.IsVisible = vm.HasDeficit;
            MixedCard.IsVisible = vm.HasDeficit;

            LargeCountText.Text = vm.LargeOnlyCountText;
            LargeOverageText.Text = vm.LargeOnlyOverageText;
            LargeCostText.Text = vm.LargeOnlyCostText;
            LargePerMillionText.Text = vm.LargeOnlyPerMillionText;

            MixedCountText.Text = vm.MixedCountText;
            MixedOverageText.Text = vm.MixedOverageText;
            MixedCostText.Text = vm.MixedCostText;
            MixedPerMillionText.Text = vm.MixedPerMillionText;

            LargePriceText.Text = vm.LargePriceText;
            SmallPriceText.Text = vm.SmallPriceText;
            SourceText.Text = vm.SourceText;

            RefreshButton.Content = vm.RefreshText;
            CloseButton.Content = vm.CloseText;

            SitesTitleText.Text = vm.SitesTitle;
            NoSitesText.Text = vm.NoSitesText;
            SitesTargetText.Text = vm.SitesTargetText;

            BuildClassFilters(vm);
            ApplySiteRows(vm);
        }

        /// <summary>
        /// Builds the class filter once; the checkboxes persist across refreshes so the user's
        /// selection is not lost when prices update.
        /// </summary>
        private void BuildClassFilters(InjectorCostViewModel vm)
        {
            if (ClassFilterPanel.Children.Count > 0)
                return;

            foreach (int wormholeClass in vm.AvailableClasses)
            {
                var checkBox = new CheckBox
                {
                    Content = $"C{wormholeClass}",
                    IsChecked = vm.IsClassSelected(wormholeClass),
                    Tag = wormholeClass,
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 10, 0),
                };

                // Attach after seeding IsChecked so the initial state does not fire a recompute.
                checkBox.IsCheckedChanged += OnClassFilterChanged;
                ClassFilterPanel.Children.Add(checkBox);
            }
        }

        private void OnClassFilterChanged(object? sender, RoutedEventArgs e)
        {
            if (_viewModel is null)
                return;

            if (sender is CheckBox { Tag: int wormholeClass } checkBox)
                _viewModel.SetClassSelected(wormholeClass, checkBox.IsChecked == true);

            ApplySiteRows(_viewModel);
        }

        /// <summary>
        /// Rebuilds the "run this site N times" list. Rows are plain controls rather than a bound
        /// list because the dialog follows the project's code-behind wiring convention.
        /// </summary>
        private void ApplySiteRows(InjectorCostViewModel vm)
        {
            SiteRowsPanel.Children.Clear();

            var lines = vm.SiteLines;
            NoSitesText.IsVisible = lines.Count == 0;

            foreach (SiteFarmLine line in lines)
            {
                var row = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                };

                var name = new TextBlock
                {
                    Text = $"C{line.Class} · {line.Name}",
                    FontSize = 11,
                    Foreground = Brush("EveTextPrimaryBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                };
                Grid.SetColumn(name, 0);

                var runs = new TextBlock
                {
                    Text = $"×{line.Runs}",
                    FontSize = 11,
                    Foreground = Brush("EveAccentPrimaryBrush"),
                    Margin = new Thickness(8, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(runs, 1);

                var total = new TextBlock
                {
                    Text = InjectorCostViewModel.FormatIsk(line.TotalIsk),
                    FontSize = 11,
                    Foreground = Brush("EveSuccessGreenBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(total, 2);

                row.Children.Add(name);
                row.Children.Add(runs);
                row.Children.Add(total);

                // Clicking a line opens the site's wave and loot breakdown.
                var rowButton = new Button
                {
                    Content = row,
                    Tag = line.SiteId,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(0, 2, 0, 2),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Cursor = new Cursor(StandardCursorType.Hand),
                };
                rowButton.Click += OnSiteRowClick;

                SiteRowsPanel.Children.Add(rowButton);
            }
        }

        private static IBrush Brush(string resourceKey)
            => (IBrush)Application.Current!.FindResource(resourceKey)!;

        /// <summary>
        /// Opens the detail dialog for a clicked site line.
        /// </summary>
        private async void OnSiteRowClick(object? sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is not Button { Tag: int siteId })
                    return;

                WormholeSite? site = WormholeSiteCatalog.FindById(siteId);
                if (site is null)
                    return;

                int plannedRuns = _viewModel?.SiteLines
                    .FirstOrDefault(line => line.SiteId == siteId).Runs ?? 0;

                var viewModel = new WormholeSiteViewModel(site, plannedRuns);
                var dialog = new WormholeSiteWindow { DataContext = viewModel };
                await dialog.ShowDialog(this);
            }
            catch
            {
                // A failing detail dialog must never take the cost dialog down.
            }
        }

        private async void OnRefreshClick(object? sender, RoutedEventArgs e)
        {
            try
            {
                if (_viewModel is null)
                    return;

                RefreshButton.IsEnabled = false;
                await _viewModel.RefreshPricesAsync().ConfigureAwait(true);
                Apply();
            }
            catch
            {
                // Prices are an estimate; a failed refresh must not break the dialog.
            }
            finally
            {
                RefreshButton.IsEnabled = true;
            }
        }

        private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
    }
}
