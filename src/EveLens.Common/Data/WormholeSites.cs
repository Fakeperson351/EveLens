// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace EveLens.Common.Data
{
    /// <summary>Static stats for one sleeper type: what it shoots with, how long it lives.</summary>
    public sealed class WormholeSleeper
    {
        internal WormholeSleeper(string name, string kind, long dps, long ehp, int orbitMeters)
        {
            Name = name;
            Kind = kind;
            Dps = dps;
            Ehp = ehp;
            OrbitMeters = orbitMeters;
        }

        /// <summary>Gets the sleeper name.</summary>
        public string Name { get; }

        /// <summary>Gets the hull kind (frigate, cruiser, battleship, sentry, drifter).</summary>
        public string Kind { get; }

        /// <summary>Gets the sleeper's total damage per second.</summary>
        public long Dps { get; }

        /// <summary>Gets the sleeper's effective hit points.</summary>
        public long Ehp { get; }

        /// <summary>Gets the orbit distance in metres (0 when unknown).</summary>
        public int OrbitMeters { get; }

        /// <summary>Gets the ISK value of this sleeper's blue loot.</summary>
        public long LootValue { get; set; }
    }

    /// <summary>One sleeper spawn inside a site wave.</summary>
    public sealed class WormholeWaveEntry
    {
        internal WormholeWaveEntry(
            int wave, WormholeSleeper sleeper, int count, IReadOnlyList<string> tags, bool isCapital = false)
        {
            Wave = wave;
            Sleeper = sleeper;
            Count = count;
            Tags = tags;
            IsCapital = isCapital;
        }

        /// <summary>
        /// Gets whether this spawn belongs to the capital escalation rather than the normal wave
        /// flow. Escalations only appear when a capital ship warps in, so they are listed apart.
        /// </summary>
        public bool IsCapital { get; }

        /// <summary>Gets the wave number the spawn belongs to.</summary>
        public int Wave { get; }

        /// <summary>Gets the sleeper type.</summary>
        public WormholeSleeper Sleeper { get; }

        /// <summary>Gets how many of this sleeper spawn together.</summary>
        public int Count { get; }

        /// <summary>Gets the behavioural tags (WEB, NEUT, TRIGGER, ...).</summary>
        public IReadOnlyList<string> Tags { get; }

        /// <summary>Gets the blue-loot value of these spawns, in ISK.</summary>
        public long IskValue => Sleeper.LootValue * Count;

        /// <summary>Gets the damage these spawns deal per second.</summary>
        public long Dps => Sleeper.Dps * Count;

        /// <summary>Gets the effective hit points these spawns have.</summary>
        public long Ehp => Sleeper.Ehp * Count;

        /// <summary>Gets the orbit distance in kilometres, or 0 when unknown.</summary>
        public double OrbitKm => Sleeper.OrbitMeters / 1000d;
    }

    /// <summary>One wave of a site: its spawns plus the totals the header line shows.</summary>
    public sealed class WormholeWave
    {
        internal WormholeWave(int number, IReadOnlyList<WormholeWaveEntry> spawns)
        {
            Number = number;
            Spawns = spawns;
        }

        /// <summary>Gets the wave number.</summary>
        public int Number { get; }

        /// <summary>Gets the spawns, ordered by hull size then name.</summary>
        public IReadOnlyList<WormholeWaveEntry> Spawns { get; }

        /// <summary>Gets the wave's combined damage per second.</summary>
        public long Dps => Spawns.Sum(spawn => spawn.Dps);

        /// <summary>Gets the wave's combined effective hit points.</summary>
        public long Ehp => Spawns.Sum(spawn => spawn.Ehp);

        /// <summary>Gets the wave's combined blue-loot value.</summary>
        public long IskValue => Spawns.Sum(spawn => spawn.IskValue);
    }

    /// <summary>One blue-loot item a site pays, totalled over every wave.</summary>
    public sealed class WormholeLootLine
    {
        internal WormholeLootLine(string item, int count, long iskValue)
        {
            Item = item;
            Count = count;
            IskValue = iskValue;
        }

        /// <summary>Gets the loot item name.</summary>
        public string Item { get; }

        /// <summary>Gets how many units the site drops.</summary>
        public int Count { get; }

        /// <summary>Gets the ISK value of those units.</summary>
        public long IskValue { get; }
    }

    /// <summary>
    /// One wormhole combat site: its value per run, its waves, and what it drops.
    /// </summary>
    public sealed class WormholeSite
    {
        internal WormholeSite(
            int id,
            int wormholeClass,
            long iskPerRun,
            int minutesPerRun,
            string name,
            IReadOnlyList<WormholeWave> waves,
            IReadOnlyList<WormholeLootLine> loot,
            IReadOnlyList<WormholeWaveEntry> capitalSpawns)
        {
            Id = id;
            Class = wormholeClass;
            IskPerRun = iskPerRun;
            MinutesPerRun = minutesPerRun;
            Name = name;
            Waves = waves;
            Loot = loot;
            CapitalSpawns = capitalSpawns;
        }

        /// <summary>Gets the internal site ID (matches the WHDBX signature id).</summary>
        public int Id { get; }

        /// <summary>Gets the wormhole class (1-6).</summary>
        public int Class { get; }

        /// <summary>Gets the blue-loot value of one cleared site, in ISK.</summary>
        public long IskPerRun { get; }

        /// <summary>
        /// Gets how long one run takes, in minutes, or 0 when it has not been measured yet.
        /// Times are player-measured, so they live here as data rather than as a formula.
        /// </summary>
        public int MinutesPerRun { get; }

        /// <summary>Gets the site name as it appears on the scanner.</summary>
        public string Name { get; }

        /// <summary>Gets the waves, in order.</summary>
        public IReadOnlyList<WormholeWave> Waves { get; }

        /// <summary>
        /// Gets the capital escalation spawns. They are not part of the normal wave flow: they
        /// appear only when a capital ship warps in, and they pay extra on top of the site.
        /// </summary>
        public IReadOnlyList<WormholeWaveEntry> CapitalSpawns { get; }

        /// <summary>Gets whether the site has a capital escalation.</summary>
        public bool HasCapitalEscalation => CapitalSpawns.Count > 0;

        /// <summary>Gets the ISK the capital escalation adds, or 0.</summary>
        public long CapitalIsk => CapitalSpawns.Sum(spawn => spawn.IskValue);

        /// <summary>Gets the blue loot the site pays, largest value first.</summary>
        public IReadOnlyList<WormholeLootLine> Loot { get; }

        /// <summary>Gets the site's total effective hit points.</summary>
        public long TotalEhp => Waves.Sum(wave => wave.Ehp);

        /// <summary>Gets the site's total damage per second if everything shoots at once.</summary>
        public long TotalDps => Waves.Sum(wave => wave.Dps);

        /// <summary>
        /// Gets the site's ISK per effective hit point. The capital escalation is excluded from
        /// <see cref="IskPerRun"/> already, because it is optional bonus income.
        /// </summary>
        public double IskPerEhp => TotalEhp > 0 ? (double)IskPerRun / TotalEhp : 0;

        /// <summary>
        /// Estimates ISK per hour at a given damage rate: clearing time is the site's EHP divided
        /// by the DPS applied. The capital escalation is not counted, so the figure stays honest
        /// for a sub-capital fleet.
        /// </summary>
        /// <param name="appliedDps">Damage per second the shooter actually applies.</param>
        public double IskPerHour(double appliedDps)
        {
            if (appliedDps <= 0 || TotalEhp <= 0)
                return 0;

            double seconds = TotalEhp / appliedDps;
            return IskPerRun / seconds * 3600;
        }
    }

    /// <summary>
    /// "Run this site this many times to earn this much" — one line of a farming plan.
    /// </summary>
    public readonly record struct SiteFarmLine(
        int SiteId,
        int Class,
        string Name,
        int Runs,
        long TotalIsk,
        int MinutesPerRun)
    {
        /// <summary>Gets the total minutes for this line, or 0 when the duration is unknown.</summary>
        public int TotalMinutes => MinutesPerRun > 0 ? MinutesPerRun * Runs : 0;
    }

    /// <summary>
    /// The bundled catalogue of wormhole combat sites, parsed from
    /// <c>Resources/wormhole-sites.txt</c> (generated from WHDBX, MIT).
    /// </summary>
    /// <remarks>
    /// Only combat sites are bundled. Blue loot is bought by NPC orders at fixed prices, so a
    /// site's ISK value is stable and needs no market data — which is why this can be a static
    /// datafile rather than a live feed.
    /// </remarks>
    public static class WormholeSiteCatalog
    {
        private const string ResourceName = "EveLens.Common.Resources.wormhole-sites.txt";

        private static readonly Lazy<IReadOnlyList<WormholeSite>> s_sites =
            new(Load, isThreadSafe: true);

        /// <summary>Gets every known combat site, ordered by class then by value.</summary>
        public static IReadOnlyList<WormholeSite> CombatSites => s_sites.Value;

        /// <summary>Gets the wormhole classes that have at least one known site.</summary>
        public static IReadOnlyList<int> AvailableClasses =>
            s_sites.Value.Select(site => site.Class).Distinct().OrderBy(c => c).ToList();

        /// <summary>Finds a site by its internal ID.</summary>
        /// <param name="siteId">The site ID.</param>
        public static WormholeSite? FindById(int siteId)
            => s_sites.Value.FirstOrDefault(site => site.Id == siteId);

        private sealed class PendingSite
        {
            public int Id { get; init; }
            public int Class { get; init; }
            public long IskPerRun { get; init; }
            public int MinutesPerRun { get; init; }
            public string Name { get; init; } = string.Empty;
            public List<(int Wave, string Sleeper, int Count, string Codes, bool IsCapital)> Spawns { get; } = new();
        }

        private static IReadOnlyList<WormholeSite> Load()
        {
            var pending = new Dictionary<int, PendingSite>();
            var sleepers = new Dictionary<string, WormholeSleeper>(StringComparer.Ordinal);
            var lootDrops = new Dictionary<string, long[]>(StringComparer.Ordinal);

            try
            {
                using Stream? stream = typeof(WormholeSiteCatalog).Assembly
                    .GetManifestResourceStream(ResourceName);
                if (stream is null)
                    return Array.Empty<WormholeSite>();

                using var reader = new StreamReader(stream);
                string? line;
                while ((line = reader.ReadLine()) is not null)
                {
                    if (line.Length == 0 || line[0] == '#')
                        continue;

                    string[] parts = line.Split('\t');
                    switch (parts[0])
                    {
                        case "S" when parts.Length >= 6:
                            ParseSite(parts, pending);
                            break;
                        case "W" when parts.Length >= 5:
                            ParseSpawn(parts, pending);
                            break;
                        case "N" when parts.Length >= 6:
                            ParseSleeper(parts, sleepers);
                            break;
                        case "L" when parts.Length >= 6:
                            ParseLoot(parts, lootDrops);
                            break;
                    }
                }
            }
            catch (IOException)
            {
                // A missing or unreadable datafile must not break the dialog; the section
                // simply has nothing to show.
            }

            foreach ((string name, long[] drops) in lootDrops)
            {
                if (sleepers.TryGetValue(name, out WormholeSleeper? sleeper))
                    sleeper.LootValue = BlueLootValue(drops);
            }

            var sites = new List<WormholeSite>(pending.Count);
            foreach (PendingSite site in pending.Values)
            {
                BuildWaves(site, sleepers, out IReadOnlyList<WormholeWave> waves,
                    out IReadOnlyList<WormholeWaveEntry> capitalSpawns);

                sites.Add(new WormholeSite(
                    site.Id,
                    site.Class,
                    site.IskPerRun,
                    site.MinutesPerRun,
                    site.Name,
                    waves,
                    BuildLoot(site, lootDrops),
                    capitalSpawns));
            }

            return sites
                .OrderBy(site => site.Class)
                .ThenByDescending(site => site.IskPerRun)
                .ToList();
        }

        private static void ParseSite(string[] parts, Dictionary<int, PendingSite> pending)
        {
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                return;
            if (!int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out int wormholeClass))
                return;
            if (!long.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long isk))
                return;
            int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes);

            string name = parts[5].Trim();
            if (name.Length == 0 || isk <= 0)
                return;

            pending[id] = new PendingSite
            {
                Id = id,
                Class = wormholeClass,
                IskPerRun = isk,
                MinutesPerRun = minutes,
                Name = name,
            };
        }

        private static void ParseSpawn(string[] parts, Dictionary<int, PendingSite> pending)
        {
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int siteId))
                return;
            if (!int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int wave))
                return;
            if (!int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int count))
                return;

            string sleeper = parts[3].Trim();
            if (sleeper.Length == 0 || count <= 0)
                return;

            string codes = parts.Length > 5 ? parts[5].Trim() : string.Empty;
            bool isCapital = parts.Length > 6 && parts[6].Trim() == "1";
            if (pending.TryGetValue(siteId, out PendingSite? site))
                site.Spawns.Add((wave, sleeper, count, codes, isCapital));
        }

        private static void ParseSleeper(string[] parts, Dictionary<string, WormholeSleeper> sleepers)
        {
            string name = parts[1].Trim();
            if (name.Length == 0)
                return;

            long.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long dps);
            long.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ehp);
            int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out int orbit);

            sleepers[name] = new WormholeSleeper(name, parts[2].Trim(), dps, ehp, orbit);
        }

        private static void ParseLoot(string[] parts, Dictionary<string, long[]> lootDrops)
        {
            string sleeper = parts[1].Trim();
            if (sleeper.Length == 0)
                return;

            var drops = new long[4];
            for (int i = 0; i < drops.Length && i + 2 < parts.Length; i++)
                long.TryParse(parts[i + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out drops[i]);

            lootDrops[sleeper] = drops;
        }

        private static void BuildWaves(
            PendingSite site,
            Dictionary<string, WormholeSleeper> sleepers,
            out IReadOnlyList<WormholeWave> waves,
            out IReadOnlyList<WormholeWaveEntry> capitalSpawns)
        {
            var result = new List<WormholeWave>();
            var capital = new List<WormholeWaveEntry>();

            foreach (IGrouping<int, (int Wave, string Sleeper, int Count, string Codes, bool IsCapital)> group in
                     site.Spawns.GroupBy(spawn => spawn.Wave).OrderBy(g => g.Key))
            {
                var entries = new List<WormholeWaveEntry>();
                foreach ((int wave, string sleeperName, int count, string codes, bool isCapital) in group
                             .OrderBy(s => KindRank(sleepers, s.Sleeper))
                             .ThenBy(s => s.Sleeper, StringComparer.Ordinal))
                {
                    WormholeSleeper sleeper = sleepers.TryGetValue(sleeperName, out WormholeSleeper? known)
                        ? known
                        : new WormholeSleeper(sleeperName, "unknown", 0, 0, 0);

                    var entry = new WormholeWaveEntry(wave, sleeper, count, ParseTags(codes), isCapital);
                    if (isCapital)
                        capital.Add(entry);
                    else
                        entries.Add(entry);
                }

                if (entries.Count > 0)
                    result.Add(new WormholeWave(group.Key, entries));
            }

            waves = result;
            capitalSpawns = capital;
        }

        private static int KindRank(Dictionary<string, WormholeSleeper> sleepers, string name)
        {
            if (!sleepers.TryGetValue(name, out WormholeSleeper? sleeper))
                return 9;

            return sleeper.Kind switch
            {
                "sentry" => 0,
                "frigate" => 1,
                "cruiser" => 2,
                "battleship" => 3,
                "drifter_battleship" => 4,
                _ => 5,
            };
        }

        private static IReadOnlyList<string> ParseTags(string codes)
        {
            if (string.IsNullOrEmpty(codes))
                return Array.Empty<string>();

            var tags = new List<string>(codes.Length);
            foreach (char code in codes)
            {
                string? tag = code switch
                {
                    'w' => "WEB",
                    'n' => "NEUT",
                    'd' => "DIS",
                    's' => "SCRAM",
                    'r' => "RR",
                    't' => "TRIGGER",
                    'R' => "RANDOM",
                    'Z' => "DESPAWN",
                    'D' => "CONTAINER",
                    'T' => "ON-ATTACK",
                    _ => null,
                };

                if (tag is not null && !tags.Contains(tag))
                    tags.Add(tag);
            }

            return tags;
        }

        private static IReadOnlyList<WormholeLootLine> BuildLoot(
            PendingSite site, Dictionary<string, long[]> lootDrops)
        {
            var totals = new long[4];
            foreach ((int _, string sleeper, int count, string _, bool isCapital) in site.Spawns)
            {
                // Matches IskPerRun: the site's listed loot is what it pays without the optional
                // capital escalation.
                if (isCapital)
                    continue;

                if (!lootDrops.TryGetValue(sleeper, out long[]? drops))
                    continue;

                for (int i = 0; i < totals.Length; i++)
                    totals[i] += drops[i] * count;
            }

            var lines = new List<WormholeLootLine>(totals.Length);
            for (int i = 0; i < totals.Length; i++)
            {
                if (totals[i] <= 0)
                    continue;

                lines.Add(new WormholeLootLine(
                    BlueLootNames[i], (int)Math.Min(totals[i], int.MaxValue), totals[i] * BlueLootPrices[i]));
            }

            return lines.OrderByDescending(line => line.IskValue).ToList();
        }

        private static long BlueLootValue(long[] drops)
        {
            long total = 0;
            for (int i = 0; i < BlueLootPrices.Length && i < drops.Length; i++)
                total += drops[i] * BlueLootPrices[i];
            return total;
        }

        /// <summary>CCP's fixed NPC buy prices for Sleeper blue loot.</summary>
        internal static readonly long[] BlueLootPrices = { 1_500_000, 200_000, 500_000, 5_000_000 };

        /// <summary>Blue loot item names, in the same order as <see cref="BlueLootPrices"/>.</summary>
        internal static readonly string[] BlueLootNames =
        {
            "Ancient Coordinates Database",
            "Neural Network Analyzer",
            "Sleeper Data Library",
            "Sleeper Drone AI Piece",
        };
    }

    /// <summary>
    /// Turns "I need this much ISK" into "run these sites this many times".
    /// </summary>
    public static class WormholeSitePlanner
    {
        /// <summary>
        /// Plans a single site type at a time: for every candidate site, how many clean runs
        /// cover <paramref name="targetIsk"/>. Rows are ordered by runs, so the cheapest option
        /// to grind sits on top.
        /// </summary>
        /// <param name="targetIsk">The ISK the plan has to earn.</param>
        /// <param name="sites">The candidate sites (already filtered by class).</param>
        /// <returns>One line per site; empty when there is nothing to plan.</returns>
        public static IReadOnlyList<SiteFarmLine> Plan(long targetIsk, IEnumerable<WormholeSite> sites)
        {
            if (targetIsk <= 0 || sites is null)
                return Array.Empty<SiteFarmLine>();

            var lines = new List<SiteFarmLine>();
            foreach (WormholeSite site in sites)
            {
                if (site.IskPerRun <= 0)
                    continue;

                long runs = (targetIsk + site.IskPerRun - 1) / site.IskPerRun;
                if (runs <= 0)
                    continue;

                lines.Add(new SiteFarmLine(
                    site.Id,
                    site.Class,
                    site.Name,
                    (int)Math.Min(runs, int.MaxValue),
                    runs * site.IskPerRun,
                    site.MinutesPerRun));
            }

            return lines
                .OrderBy(line => line.Runs)
                .ThenBy(line => line.Class)
                .ThenByDescending(line => line.TotalIsk)
                .ToList();
        }
    }
}
