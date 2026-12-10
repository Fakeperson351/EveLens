// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using EveLens.Avalonia.Converters;
using EveLens.Common.Events;
using EveLens.Common.Helpers;
using EveLens.Common.Models;
using EveLens.Common.Service;
using EveLens.Common.Services;
using EveLens.Common.ViewModels;
using EveLens.Common.ViewModels.Binding;

namespace EveLens.Avalonia.Views.CharacterMonitor
{
    public partial class CharacterMonitorHeader : UserControl
    {
        private static readonly SolidColorBrush OmegaBorderBrush = new(Color.Parse("#FFE6A817"));
        private static readonly SolidColorBrush AlphaBorderBrush = new(Color.Parse("#FFFF6D00"));
        private static readonly SolidColorBrush OmegaTextBrush = new(Color.Parse("#FF00C853"));
        private static readonly SolidColorBrush AlphaTextBrush = new(Color.Parse("#FFFF6D00"));

        private static string[] OverrideLabels => new[] { Loc.Get("Header.AutoDetect"), Loc.Get("Header.AlphaOverride"), Loc.Get("Header.OmegaOverride") };

        private readonly AttachedSourceSubscription<ObservableCharacter> _characterChanges;
        private IDisposable? _privacySub;

        public CharacterMonitorHeader()
        {
            InitializeComponent();

            _characterChanges = new AttachedSourceSubscription<ObservableCharacter>(
                oc => global::Avalonia.Threading.Dispatcher.UIThread.Post(() => RefreshDisplay(oc)));

            // Wire flyout menu items
            AutoDetectItem.Click += (_, _) => SetAccountOverride(0);
            EmulateAlphaItem.Click += (_, _) => SetAccountOverride(1);
            EmulateOmegaItem.Click += (_, _) => SetAccountOverride(2);
            SetOmegaExpiryItem.Click += OnSetOmegaExpiryClick;
        }

        protected override async void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            try
            {
                var oc = DataContext is ObservableCharacter { CharacterID: > 0 } candidate ? candidate : null;
                _characterChanges.SetSource(oc);

                if (oc != null)
                {
                    // Portrait
                    var image = await ImageService.GetCharacterImageAsync(oc.CharacterID);
                    if (!ReferenceEquals(_characterChanges.Source, oc))
                        return;

                    if (image != null)
                    {
                        var converted = DrawingImageToAvaloniaConverter.Instance.Convert(
                            image, typeof(Bitmap), null, CultureInfo.InvariantCulture);
                        if (converted is Bitmap bitmap)
                        {
                            (PortraitImage.Source as IDisposable)?.Dispose();
                            PortraitImage.Source = bitmap;
                        }
                    }

                    // Race/Bloodline (static — set once)
                    var c = oc.Character;
                    bool hasRace = !string.IsNullOrEmpty(c.Race)
                                   && !c.Race.Equals("(unset)", StringComparison.OrdinalIgnoreCase);
                    RaceText.Text = hasRace ? $"{c.Gender} - {c.Race} - {c.Bloodline}" : "";
                    RaceText.IsVisible = hasRace;

                    RefreshDisplay(oc);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error loading header: {ex}");
            }
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _characterChanges.Attach();
            _privacySub ??= AppServices.EventAggregator?.SubscribeOnUI<PrivacyModeChangedEvent>(
                _ => global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    if (_characterChanges.Source is { } current) RefreshDisplay(current);
                }));
        }

        private void RefreshDisplay(ObservableCharacter oc)
        {
            try
            {
                // Corporation
                CorporationText.Text = PrivacyHelper.IsCorpAllianceHidden
                    ? $"{Loc.Get("Header.Corporation")}: {PrivacyHelper.Mask}"
                    : $"{Loc.Get("Header.Corporation")}: {oc.CorporationName}";

                // Location
                LocationText.Text = $"{Loc.Get("Header.LocatedIn")}: {oc.LocationText}";
                DockedText.Text = !string.IsNullOrEmpty(oc.DockedText)
                    ? $"{Loc.Get("Header.DockedAt")}: {oc.DockedText}"
                    : Loc.Get("Header.InSpace");

                // Alliance (always shown — em dash when none to prevent layout shift)
                if (PrivacyHelper.IsCorpAllianceHidden)
                {
                    AllianceText.Text = $"{Loc.Get("Header.Alliance")}: {PrivacyHelper.Mask}";
                }
                else
                {
                    bool hasAlliance = !string.IsNullOrEmpty(oc.AllianceName)
                                       && !oc.AllianceName.Equals("(None)", StringComparison.OrdinalIgnoreCase);
                    AllianceText.Text = hasAlliance
                        ? $"{Loc.Get("Header.Alliance")}: {oc.AllianceName}"
                        : $"{Loc.Get("Header.Alliance")}: \u2014";
                }

                // Balance change flash
                if (oc.BalanceDirection != 0 && BalanceChangeIndicator != null)
                {
                    BalanceChangeIndicator.Foreground = oc.BalanceDirection > 0
                        ? Brushes.LimeGreen : Brushes.OrangeRed;
                    BalanceChangeIndicator.Opacity = 1.0;
                    global::Avalonia.Threading.Dispatcher.UIThread.Post(
                        () => BalanceChangeIndicator.Opacity = 0.7,
                        global::Avalonia.Threading.DispatcherPriority.Background);
                }

                // Account status — portrait border + label
                var effectiveStatus = oc.Character.EffectiveCharacterStatus;
                bool isOmega = effectiveStatus == AccountStatus.Omega;
                PortraitBorder.BorderBrush = isOmega ? OmegaBorderBrush : AlphaBorderBrush;
                AccountStatusLabel.Text = isOmega ? $"\u03A9 {Loc.Get("Eve.Omega")}" : $"\u03B1 {Loc.Get("Eve.Alpha")}";
                AccountStatusLabel.Foreground = isOmega ? OmegaTextBrush : AlphaTextBrush;

                UpdateOmegaExpiryLabel(oc.Character);

                // Override mode label
                int overrideIndex = (int)oc.Character.AccountStatusSettings;
                OverrideModeLabel.Text = overrideIndex >= 0 && overrideIndex < OverrideLabels.Length
                    ? OverrideLabels[overrideIndex] : OverrideLabels[0];

                // Inline stats — per-category privacy
                {
                    var inv = CultureInfo.InvariantCulture;
                    string skills = PrivacyHelper.IsSkillPointsHidden
                        ? $"{Loc.Get("Header.Skills")}: {PrivacyHelper.Mask}" : $"{Loc.Get("Header.Skills")}: {oc.KnownSkillCount.ToString("N0", inv)}";
                    string sp = PrivacyHelper.IsSkillPointsHidden
                        ? $"{Loc.Get("Header.SP")}: {PrivacyHelper.Mask}" : $"{Loc.Get("Header.SP")}: {ObservableCharacter.FormatLargeNumber(oc.SkillPoints)}";
                    string freeSp = PrivacyHelper.IsSkillPointsHidden
                        ? $"{Loc.Get("Header.FreeSP")}: {PrivacyHelper.Mask}" : $"{Loc.Get("Header.FreeSP")}: {ObservableCharacter.FormatLargeNumber(oc.FreeSkillPoints)}";
                    string totalSp = PrivacyHelper.IsSkillPointsHidden
                        ? $"{Loc.Get("Header.TotalSP")}: {PrivacyHelper.Mask}" : $"{Loc.Get("Header.TotalSP")}: {ObservableCharacter.FormatLargeNumber(oc.SkillPoints + oc.FreeSkillPoints)}";
                    string remaps = PrivacyHelper.IsRemapsHidden
                        ? $"{Loc.Get("Header.Remaps")}: {PrivacyHelper.Mask}" : $"{Loc.Get("Header.Remaps")}: {oc.AvailableRemaps}";
                    StatsLine.Text = string.Join("  \u00b7  ", skills, sp, freeSp, totalSp, remaps);

                    // Skill level breakdown tooltip — shows V:3 IV:5 III:8 etc.
                    if (!PrivacyHelper.IsSkillPointsHidden)
                    {
                        var ch = oc.Character;
                        var breakdown = string.Join("  ",
                            $"V: {ch.GetSkillCountAtLevel(5)}",
                            $"IV: {ch.GetSkillCountAtLevel(4)}",
                            $"III: {ch.GetSkillCountAtLevel(3)}",
                            $"II: {ch.GetSkillCountAtLevel(2)}",
                            $"I: {ch.GetSkillCountAtLevel(1)}");
                        ToolTip.SetTip(StatsLine, $"Skill Levels\n{breakdown}");
                    }
                }
            }
            catch
            {
                // Non-critical display
            }
        }

        private void SetAccountOverride(int index)
        {
            try
            {
                if (_characterChanges.Source is not { } current) return;
                current.Character.AccountStatusSettings = (AccountStatusMode)index;
                RefreshDisplay(current);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error changing account status: {ex}");
            }
        }

        /// <summary>
        /// Shows how many days of Omega remain, when the user has recorded the expiry date.
        /// The label is hidden for untracked characters rather than showing a fake value.
        /// </summary>
        private void UpdateOmegaExpiryLabel(Character character)
        {
            int? days = AppServices.Omega.DaysRemaining(character.Guid);
            if (days is null)
            {
                OmegaExpiryLabel.IsVisible = false;
                return;
            }

            OmegaExpiryLabel.IsVisible = true;
            OmegaExpiryLabel.Text = days.Value >= 0
                ? string.Format(CultureInfo.InvariantCulture, Loc.Get("Omega.DaysLeftFmt"), days.Value)
                : Loc.Get("Omega.Expired");

            OmegaExpiryLabel.Foreground = days.Value switch
            {
                > 7 => (IBrush)Application.Current!.FindResource("EveSuccessGreenBrush")!,
                > 2 => (IBrush)Application.Current!.FindResource("EveWarningYellowBrush")!,
                _ => (IBrush)Application.Current!.FindResource("EveErrorRedBrush")!,
            };
        }

        /// <summary>
        /// Opens the manual expiry editor. ESI exposes no subscription state, so this date can
        /// only come from the player.
        /// </summary>
        private async void OnSetOmegaExpiryClick(object? sender, RoutedEventArgs e)
        {
            try
            {
                if (DataContext is not ObservableCharacter current)
                    return;

                Character character = current.Character;
                DateTime? existing = AppServices.Omega.GetExpiry(character.Guid);

                var dialog = new Views.Dialogs.OmegaExpiryWindow();
                dialog.Configure(character.Name, existing);

                if (TopLevel.GetTopLevel(this) is not Window owner)
                    return;

                await dialog.ShowDialog(owner);
                if (!dialog.Accepted)
                    return;

                AppServices.Omega.SetExpiry(character.Guid, dialog.SelectedExpiry);
                UpdateOmegaExpiryLabel(character);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error setting Omega expiry: {ex}");
            }
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            _privacySub?.Dispose();
            _privacySub = null;
            _characterChanges.Detach();
        }
    }
}
