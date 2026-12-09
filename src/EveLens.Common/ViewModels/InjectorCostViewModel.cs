// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EveLens.Common.Data;
using EveLens.Common.Helpers;
using EveLens.Common.Services;

namespace EveLens.Common.ViewModels
{
    /// <summary>
    /// Backs the injector-cost dialog: the whole "what does this plan cost in injectors" answer,
    /// kept out of the plan header so the header stays scannable.
    /// </summary>
    /// <remarks>
    /// Two options are offered side by side: Large injectors only (fewest items) and a Large+Small
    /// mix (less wasted SP). Everything is a snapshot computed from the injected
    /// <see cref="InjectorPriceService"/>, so the dialog has no state of its own beyond inputs.
    /// </remarks>
    public sealed class InjectorCostViewModel : ViewModelBase
    {
        private readonly InjectorPriceService m_prices;

        /// <summary>Initializes a view model over the shared price cache.</summary>
        public InjectorCostViewModel()
            : this(AppServices.InjectorPrices)
        {
        }

        /// <summary>Initializes a view model over a specific price service (tests).</summary>
        /// <param name="prices">The price source.</param>
        public InjectorCostViewModel(InjectorPriceService prices)
        {
            m_prices = prices ?? throw new ArgumentNullException(nameof(prices));
        }

        #region Inputs

        /// <summary>Gets the plan name.</summary>
        public string PlanName { get; private set; } = string.Empty;

        /// <summary>Gets how many skills the plan contains.</summary>
        public int SkillsCount { get; private set; }

        /// <summary>Gets the character's allocated skill points.</summary>
        public long CharacterSkillPoints { get; private set; }

        /// <summary>Gets the character's unallocated skill points (they move the bracket only).</summary>
        public long UnallocatedSkillPoints { get; private set; }

        /// <summary>Gets the skill points the plan still needs.</summary>
        public long SkillPointsNeeded { get; private set; }

        /// <summary>Gets the projected finish date, when the plan has a duration.</summary>
        public DateTime? FinishDateUtc { get; private set; }

        #endregion

        #region Planning

        /// <summary>Gets whether there is anything left to inject.</summary>
        public bool HasDeficit => SkillPointsNeeded > 0;

        /// <summary>Gets whether the plan is already covered.</summary>
        public bool HasNoDeficit => !HasDeficit;

        /// <summary>Gets the all-Large plan (fewest items, most waste).</summary>
        public InjectionPlan LargeOnly => SkillInjectors.Plan(
            InjectorKind.Large, CharacterSkillPoints, SkillPointsNeeded, UnallocatedSkillPoints);

        /// <summary>Gets the Large+Small plan (a few more items, less waste).</summary>
        public InjectionPlan Mixed => SkillInjectors.PlanMixed(
            CharacterSkillPoints, SkillPointsNeeded, UnallocatedSkillPoints);

        #endregion

        #region Prices

        /// <summary>Gets the Large injector price, or 0 when unknown.</summary>
        public double LargePrice => m_prices.GetPrice(InjectorPriceService.LargeSkillInjectorTypeId);

        /// <summary>Gets the Small injector price, or 0 when unknown.</summary>
        public double SmallPrice => m_prices.GetPrice(InjectorPriceService.SmallSkillInjectorTypeId);

        /// <summary>Gets whether a live price is available.</summary>
        public bool IsPriceLive => LargePrice > 0;

        /// <summary>
        /// Refreshes prices from ESI and notifies every derived value. Never throws.
        /// </summary>
        public async System.Threading.Tasks.Task RefreshPricesAsync()
        {
            await m_prices.RefreshAsync(force: true).ConfigureAwait(true);
            OnPropertyChanged(string.Empty);
        }

        #endregion

        #region Text

        /// <summary>Gets the dialog title.</summary>
        public string TitleText => Loc.Get("PlanEditor.InjectorsCost.Title");

        /// <summary>Gets the plan identity line.</summary>
        public string PlanLine => SkillsCount > 0
            ? $"{PlanName} В· {SkillsCount} {Loc.Get("PlanEditor.Skills")}"
            : PlanName;

        /// <summary>Gets the current-SP line.</summary>
        public string CurrentSpText => FormatSp(CharacterSkillPoints);

        /// <summary>Gets the needed-SP line.</summary>
        public string NeededSpText => FormatSp(SkillPointsNeeded);

        /// <summary>Gets the finish-date line, or empty.</summary>
        public string FinishText => FinishDateUtc is DateTime finish
            ? $"{Loc.Get("PlanEditor.Finishes")} {finish:yyyy-MM-dd}"
            : string.Empty;

        /// <summary>Gets the message shown when the plan already fits.</summary>
        public string NoDeficitText => Loc.Get("PlanEditor.InjectorsCost.NoDeficit");

        /// <summary>Gets the Large-only item count.</summary>
        public string LargeOnlyCountText => LargeOnly.LargeCount.ToString(CultureInfo.InvariantCulture);

        /// <summary>Gets the Large-only wasted skill points.</summary>
        public string LargeOnlyOverageText => FormatSp(LargeOnly.OverageSkillPoints);

        /// <summary>Gets the Large-only total cost.</summary>
        public string LargeOnlyCostText => IsPriceLive ? FormatIsk(LargePrice * LargeOnly.LargeCount) : "—";

        /// <summary>Gets the Large-only cost of one million skill points.</summary>
        public string LargeOnlyPerMillionText => IsPriceLive && LargeOnly.GainedSkillPoints > 0
            ? FormatIsk(LargePrice * LargeOnly.LargeCount / LargeOnly.GainedSkillPoints * 1_000_000)
            : "—";

        /// <summary>Gets the mixed item count, for example "2 + 2".</summary>
        public string MixedCountText => $"{Mixed.LargeCount.ToString(CultureInfo.InvariantCulture)} + " +
                                        $"{Mixed.SmallCount.ToString(CultureInfo.InvariantCulture)}";

        /// <summary>Gets the mixed wasted skill points.</summary>
        public string MixedOverageText => FormatSp(Mixed.OverageSkillPoints);

        /// <summary>Gets the mixed total cost.</summary>
        public string MixedCostText => IsPriceLive
            ? FormatIsk(LargePrice * Mixed.LargeCount + SmallPrice * Mixed.SmallCount)
            : "—";

        /// <summary>Gets the mixed cost of one million skill points.</summary>
        public string MixedPerMillionText => IsPriceLive && Mixed.GainedSkillPoints > 0
            ? FormatIsk((LargePrice * Mixed.LargeCount + SmallPrice * Mixed.SmallCount) /
                        Mixed.GainedSkillPoints * 1_000_000)
            : "—";

        /// <summary>Gets the Large unit price line.</summary>
        public string LargePriceText => IsPriceLive ? FormatIsk(LargePrice) : "—";

        /// <summary>Gets the Small unit price line.</summary>
        public string SmallPriceText => SmallPrice > 0 ? FormatIsk(SmallPrice) : "—";

        /// <summary>Gets where the price came from, and when.</summary>
        public string SourceText
        {
            get
            {
                if (!IsPriceLive)
                    return Loc.Get("PlanEditor.InjectorsCost.SourceFallback");

                string stamp = m_prices.LastRefreshUtc is DateTimeOffset refreshed
                    ? refreshed.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture)
                    : "—";

                return $"{Loc.Get("PlanEditor.InjectorsCost.SourceLive")} В· {stamp}";
            }
        }

        /// <summary>Gets the refresh button caption.</summary>
        public string RefreshText => Loc.Get("Action.Refresh");

        /// <summary>Gets the close button caption.</summary>
        public string CloseText => Loc.Get("Action.Close");

        #endregion

        #region Sites

        private readonly HashSet<int> m_selectedClasses = new(WormholeSiteCatalog.AvailableClasses);

        /// <summary>Gets the wormhole classes that have site data.</summary>
        public IReadOnlyList<int> AvailableClasses => WormholeSiteCatalog.AvailableClasses;

        /// <summary>Gets the section title for the site block.</summary>
        public string SitesTitle => Loc.Get("PlanEditor.InjectorsCost.SitesTitle");

        /// <summary>Gets the message shown when no class is ticked.</summary>
        public string NoSitesText => Loc.Get("PlanEditor.InjectorsCost.NoSites");

        /// <summary>Gets whether a class is currently included in the plan.</summary>
        /// <param name="wormholeClass">The wormhole class.</param>
        public bool IsClassSelected(int wormholeClass) => m_selectedClasses.Contains(wormholeClass);

        /// <summary>
        /// Includes or excludes a class from the site plan.
        /// </summary>
        /// <param name="wormholeClass">The wormhole class.</param>
        /// <param name="selected">Whether it should be included.</param>
        public void SetClassSelected(int wormholeClass, bool selected)
        {
            bool changed = selected
                ? m_selectedClasses.Add(wormholeClass)
                : m_selectedClasses.Remove(wormholeClass);

            if (changed)
                OnPropertyChanged(string.Empty);
        }

        /// <summary>Gets the cost of the all-Large option, in whole ISK.</summary>
        public long LargeOnlyCostIsk => (long)(LargePrice * LargeOnly.LargeCount);

        /// <summary>Gets the cost of the Large+Small option, in whole ISK.</summary>
        public long MixedCostIsk => (long)(LargePrice * Mixed.LargeCount + SmallPrice * Mixed.SmallCount);

        /// <summary>
        /// Gets the ISK the sites have to earn: the cheaper of the two injector options.
        /// Zero when no live price is known, because a site plan without a price is meaningless.
        /// </summary>
        public long SitesTargetIsk => IsPriceLive
            ? Math.Min(LargeOnlyCostIsk, MixedCostIsk)
            : 0;

        /// <summary>Gets the site target as display text.</summary>
        public string SitesTargetText => SitesTargetIsk > 0 ? FormatIsk(SitesTargetIsk) : "—";

        /// <summary>Gets one line per candidate site, fewest runs first.</summary>
        public IReadOnlyList<SiteFarmLine> SiteLines => WormholeSitePlanner.Plan(
            SitesTargetIsk,
            WormholeSiteCatalog.CombatSites.Where(site => m_selectedClasses.Contains(site.Class)));

        /// <summary>Gets whether there is anything to show in the site block.</summary>
        public bool HasSites => SiteLines.Count > 0;

        #endregion

        #region Formatting

        /// <summary>
        /// Formats skill points for display, keeping the exact number (no unit shortening):
        /// the point of this dialog is that people re-check the arithmetic.
        /// </summary>
        /// <param name="skillPoints">The skill points.</param>
        public static string FormatSp(long skillPoints)
            => skillPoints.ToString("N0", CultureInfo.InvariantCulture) + " SP";

        /// <summary>
        /// Formats an ISK amount with a B/M/K unit suffix.
        /// </summary>
        /// <param name="isk">The amount in ISK.</param>
        public static string FormatIsk(double isk)
        {
            if (double.IsNaN(isk) || double.IsInfinity(isk) || isk <= 0)
                return "—";

            double value;
            string unit;
            if (isk >= 1_000_000_000)
            {
                value = isk / 1_000_000_000;
                unit = "B";
            }
            else if (isk >= 1_000_000)
            {
                value = isk / 1_000_000;
                unit = "M";
            }
            else
            {
                value = isk / 1_000;
                unit = "K";
            }

            return $"{value.ToString("N2", CultureInfo.InvariantCulture)} {unit} {Loc.Get("Eve.ISK")}";
        }

        #endregion

        /// <summary>
        /// Fills the view model with a plan snapshot. Call before showing the dialog.
        /// </summary>
        public InjectorCostViewModel Load(
            string planName,
            int skillsCount,
            long characterSkillPoints,
            long unallocatedSkillPoints,
            long skillPointsNeeded,
            DateTime? finishDateUtc)
        {
            PlanName = planName ?? string.Empty;
            SkillsCount = skillsCount;
            CharacterSkillPoints = Math.Max(0, characterSkillPoints);
            UnallocatedSkillPoints = Math.Max(0, unallocatedSkillPoints);
            SkillPointsNeeded = Math.Max(0, skillPointsNeeded);
            FinishDateUtc = finishDateUtc;

            OnPropertyChanged(string.Empty);
            return this;
        }
    }
}
