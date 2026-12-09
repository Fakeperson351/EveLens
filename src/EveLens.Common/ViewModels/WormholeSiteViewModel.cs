// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EveLens.Common.Data;
using EveLens.Common.Services;

namespace EveLens.Common.ViewModels
{
    /// <summary>
    /// Backs the site detail dialog: what spawns in a wormhole combat site, wave by wave, what it
    /// pays, and how fast the ISK comes in. All numbers are prepared here so the window only
    /// renders text (Law 17/18).
    /// </summary>
    public sealed class WormholeSiteViewModel : ViewModelBase
    {
        /// <summary>The damage rates the ISK/hour estimate is shown for.</summary>
        public static readonly IReadOnlyList<int> DpsScenarios = new[] { 100, 500 };

        /// <summary>
        /// Initializes a view model for one site.
        /// </summary>
        /// <param name="site">The site to describe.</param>
        /// <param name="plannedRuns">How many runs the current plan needs, or 0.</param>
        public WormholeSiteViewModel(WormholeSite site, int plannedRuns = 0)
        {
            Site = site ?? throw new ArgumentNullException(nameof(site));
            PlannedRuns = plannedRuns;
        }

        /// <summary>Gets the site being described.</summary>
        public WormholeSite Site { get; }

        /// <summary>Gets how many runs the plan needs, or 0 when opened outside a plan.</summary>
        public int PlannedRuns { get; }

        /// <summary>Gets the dialog title.</summary>
        public string TitleText => Site.Name;

        /// <summary>Gets the summary line: class, type and value per run.</summary>
        public string SubtitleText =>
            $"C{Site.Class.ToString(CultureInfo.InvariantCulture)} · combat · " +
            $"{InjectorCostViewModel.FormatIsk(Site.IskPerRun)} per run";

        /// <summary>Gets the plan line, or empty when the site was opened without a plan.</summary>
        public string PlannedText => PlannedRuns > 0
            ? $"plan ×{PlannedRuns.ToString(CultureInfo.InvariantCulture)} = " +
              InjectorCostViewModel.FormatIsk(Site.IskPerRun * PlannedRuns)
            : string.Empty;

        /// <summary>Gets whether the plan line has anything to show.</summary>
        public bool HasPlan => PlannedRuns > 0;

        /// <summary>Gets the waves section title.</summary>
        public string WavesTitle => Loc.Get("PlanEditor.InjectorsCost.WavesTitle");

        /// <summary>Gets the loot section title.</summary>
        public string LootTitle => Loc.Get("PlanEditor.InjectorsCost.LootTitle");

        /// <summary>Gets the totals section title.</summary>
        public string TotalsTitle => Loc.Get("PlanEditor.InjectorsCost.TotalsTitle");

        /// <summary>Gets the close button caption.</summary>
        public string CloseText => Loc.Get("Action.Close");

        /// <summary>Gets the waves, in order.</summary>
        public IReadOnlyList<WormholeWave> Waves => Site.Waves;

        /// <summary>Gets the loot totals, largest value first.</summary>
        public IReadOnlyList<WormholeLootLine> Loot => Site.Loot;

        /// <summary>Gets the capital escalation section title.</summary>
        public string CapitalTitle => Loc.Get("PlanEditor.InjectorsCost.CapitalTitle");

        /// <summary>Gets the capital escalation spawns, if the site has any.</summary>
        public IReadOnlyList<WormholeWaveEntry> CapitalSpawns => Site.CapitalSpawns;

        /// <summary>Gets whether the site can spawn a capital escalation.</summary>
        public bool HasCapital => Site.HasCapitalEscalation;

        /// <summary>Gets the extra ISK the escalation pays, on top of the site value.</summary>
        public string CapitalIskText => "+" + InjectorCostViewModel.FormatIsk(Site.CapitalIsk);

        /// <summary>Gets the total ISK the site pays.</summary>
        public string TotalIskText => InjectorCostViewModel.FormatIsk(Site.IskPerRun);

        /// <summary>Gets the site's total effective hit points.</summary>
        public string TotalEhpText => Site.TotalEhp.ToString("N0", CultureInfo.InvariantCulture) + " EHP";

        /// <summary>Gets the ISK-per-EHP efficiency ratio.</summary>
        public string IskPerEhpText => Site.IskPerEhp.ToString("N0", CultureInfo.InvariantCulture);

        /// <summary>
        /// Formats "ISK/hour at N dps" — clearing time is the site's EHP divided by applied DPS.
        /// </summary>
        /// <param name="appliedDps">Damage per second the shooter applies.</param>
        public string IskPerHourText(int appliedDps)
        {
            double perHour = Site.IskPerHour(appliedDps);
            return $"@ {appliedDps.ToString(CultureInfo.InvariantCulture)} DPS: " +
                   InjectorCostViewModel.FormatIsk(perHour) + "/h";
        }

        /// <summary>Gets the header line of a wave: number, combined DPS and value.</summary>
        /// <param name="wave">The wave.</param>
        public static string FormatWaveHeader(WormholeWave wave) => wave is null
            ? string.Empty
            : $"Wave {wave.Number.ToString(CultureInfo.InvariantCulture)} · " +
              $"{wave.Dps.ToString("N0", CultureInfo.InvariantCulture)} DPS · " +
              InjectorCostViewModel.FormatIsk(wave.IskValue);

        /// <summary>Gets the marker glyph that stands in for a sleeper icon, by hull kind.</summary>
        /// <param name="kind">The sleeper hull kind.</param>
        public static string MarkerFor(string kind) => kind switch
        {
            "sentry" => "◈",
            "frigate" => "▲",
            "cruiser" => "◆",
            "battleship" => "■",
            "drifter_battleship" => "★",
            _ => "•",
        };

        /// <summary>Gets the theme brush key that colours the marker for a hull kind.</summary>
        /// <param name="kind">The sleeper hull kind.</param>
        public static string MarkerBrushKey(string kind) => kind switch
        {
            "sentry" => "EveTextDisabledBrush",
            "frigate" => "EveSuccessGreenBrush",
            "cruiser" => "EveWarningYellowBrush",
            "battleship" => "EveErrorRedBrush",
            "drifter_battleship" => "EveAccentSecondaryBrush",
            _ => "EveTextSecondaryBrush",
        };

        /// <summary>Gets the "3 × Sleepless Sentinel" part of a spawn row.</summary>
        /// <param name="entry">The spawn.</param>
        public static string FormatSpawnName(WormholeWaveEntry entry) => entry is null
            ? string.Empty
            : $"{entry.Count.ToString(CultureInfo.InvariantCulture)} × {entry.Sleeper.Name}";

        /// <summary>Gets the orbit distance part of a spawn row, or empty when unknown.</summary>
        /// <param name="entry">The spawn.</param>
        public static string FormatSpawnOrbit(WormholeWaveEntry entry)
        {
            if (entry is null || entry.OrbitKm <= 0)
                return string.Empty;

            return entry.OrbitKm.ToString("N0", CultureInfo.InvariantCulture) + " km";
        }

        /// <summary>Gets the tag chips of a spawn row, joined for display.</summary>
        /// <param name="entry">The spawn.</param>
        public static string FormatSpawnTags(WormholeWaveEntry entry)
            => entry is null || entry.Tags.Count == 0 ? string.Empty : string.Join(" · ", entry.Tags);

        /// <summary>Gets whether a spawn carries a behaviour worth highlighting.</summary>
        /// <param name="entry">The spawn.</param>
        public static bool IsTrigger(WormholeWaveEntry entry)
            => entry is not null && entry.Tags.Any(tag => tag is "TRIGGER" or "DESPAWN" or "CONTAINER");

        /// <summary>Gets how many distinct waves the site has.</summary>
        public int WaveCount => Site.Waves.Count;
    }
}
