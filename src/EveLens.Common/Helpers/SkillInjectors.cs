// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;

namespace EveLens.Common.Helpers
{
    /// <summary>
    /// Which skill injector item is being applied. Both items share the same
    /// diminishing-returns brackets; the Small grants exactly one fifth of the Large.
    /// </summary>
    public enum InjectorKind
    {
        /// <summary>Large Skill Injector (type 40520).</summary>
        Large,

        /// <summary>Small Skill Injector (type 45635).</summary>
        Small,
    }

    /// <summary>
    /// One diminishing-returns bracket. The bracket applies while the character's total
    /// skill points (including unallocated ones) are strictly below
    /// <see cref="UpperBoundExclusive"/>.
    /// </summary>
    public readonly record struct InjectorBracket(long UpperBoundExclusive, long Grant);

    /// <summary>
    /// An injector item together with its bracket table. Grants are data, never derived:
    /// CCP has changed these numbers before, and a hardcoded ratio would silently drift.
    /// </summary>
    public sealed class InjectorDefinition
    {
        private readonly InjectorBracket[] m_brackets;

        internal InjectorDefinition(InjectorKind kind, int typeId, string name, InjectorBracket[] brackets)
        {
            Kind = kind;
            TypeId = typeId;
            Name = name;
            m_brackets = brackets;
        }

        /// <summary>Gets which item this definition describes.</summary>
        public InjectorKind Kind { get; }

        /// <summary>Gets the EVE type ID that prices are keyed by.</summary>
        public int TypeId { get; }

        /// <summary>Gets the display name of the item.</summary>
        public string Name { get; }

        /// <summary>Gets the bracket table, lowest bound first.</summary>
        public IReadOnlyList<InjectorBracket> Brackets => m_brackets;

        /// <summary>Gets the largest grant this item can produce (the lowest bracket).</summary>
        public long MaxGrant => m_brackets[0].Grant;

        /// <summary>
        /// Gets the skill points a single injector of this kind grants when the character's
        /// total skill points (including unallocated) are <paramref name="totalSkillPoints"/>.
        /// </summary>
        /// <param name="totalSkillPoints">Total skill points, unallocated included.</param>
        public long GrantAt(long totalSkillPoints)
        {
            if (totalSkillPoints < 0)
                totalSkillPoints = 0;

            foreach (InjectorBracket bracket in m_brackets)
            {
                if (totalSkillPoints < bracket.UpperBoundExclusive)
                    return bracket.Grant;
            }

            return m_brackets[m_brackets.Length - 1].Grant;
        }
    }

    /// <summary>
    /// The outcome of planning a batch of injectors. All SP figures are totals, not deltas,
    /// except <see cref="GainedSkillPoints"/> and <see cref="OverageSkillPoints"/>.
    /// </summary>
    public readonly record struct InjectionPlan(
        int LargeCount,
        int SmallCount,
        long GainedSkillPoints,
        long FinalSkillPoints,
        long OverageSkillPoints)
    {
        /// <summary>An empty plan.</summary>
        public static readonly InjectionPlan Empty = new(0, 0, 0, 0, 0);

        /// <summary>Gets the total number of injector items needed.</summary>
        public int TotalCount => LargeCount + SmallCount;

        /// <summary>Gets whether no injectors are needed.</summary>
        public bool IsEmpty => TotalCount == 0;
    }

    /// <summary>
    /// Skill extraction and injection amounts, and the planning maths that turns
    /// "this character is N SP short" into "how many injectors, and how much of that is waste".
    /// </summary>
    /// <remarks>
    /// The bracket must be re-evaluated after every injector: injecting pushes the character
    /// total up, so a batch can cross a bracket boundary part-way through. Dividing the deficit
    /// by a single bracket value is wrong near 5M / 50M / 80M — the error reaches 2x.
    /// Unallocated skill points count towards the bracket even though they cannot be spent on
    /// a plan.
    /// </remarks>
    public static class SkillInjectors
    {
        /// <summary>Skill points removed by one large skill extractor.</summary>
        public const long SkillPointsPerLargeExtraction = 500_000;

        /// <summary>Gets the skill points held by one small skill injector in the lowest bracket.</summary>
        public const long SkillPointsPerSmallExtraction = 100_000;

        /// <summary>
        /// Total skill points a character must keep to be able to extract.
        /// NOTE: the extractor item itself requires 5,500,000 SP; this constant is the floor that
        /// must remain afterwards. Correcting the call sites that treat it as the gate is a
        /// separate change (see the injector audit).
        /// </summary>
        public const long MinimumSkillPointsToExtract = 5_000_000;

        private const long BracketFiveMillion = 5_000_000;
        private const long BracketFiftyMillion = 50_000_000;
        private const long BracketEightyMillion = 80_000_000;

        /// <summary>Safety valve so a bad input cannot spin forever.</summary>
        private const int MaxInjectorsPerPlan = 1_000_000;

        /// <summary>Large Skill Injector: 500k / 400k / 300k / 150k SP.</summary>
        public static readonly InjectorDefinition Large = new(
            InjectorKind.Large,
            40520,
            "Large Skill Injector",
            new[]
            {
                new InjectorBracket(BracketFiveMillion, 500_000),
                new InjectorBracket(BracketFiftyMillion, 400_000),
                new InjectorBracket(BracketEightyMillion, 300_000),
                new InjectorBracket(long.MaxValue, 150_000),
            });

        /// <summary>Small Skill Injector: 100k / 80k / 60k / 30k SP (exactly one fifth of a Large).</summary>
        public static readonly InjectorDefinition Small = new(
            InjectorKind.Small,
            45635,
            "Small Skill Injector",
            new[]
            {
                new InjectorBracket(BracketFiveMillion, 100_000),
                new InjectorBracket(BracketFiftyMillion, 80_000),
                new InjectorBracket(BracketEightyMillion, 60_000),
                new InjectorBracket(long.MaxValue, 30_000),
            });

        /// <summary>Gets the definition for a kind.</summary>
        public static InjectorDefinition Get(InjectorKind kind) => kind == InjectorKind.Small ? Small : Large;

        /// <summary>Gets both definitions, Large first.</summary>
        public static IReadOnlyList<InjectorDefinition> All => s_all;

        private static readonly InjectorDefinition[] s_all = { Large, Small };

        /// <summary>
        /// Skill points a character gains from one large skill injector at the given total SP.
        /// Kept for callers that only need the single-item figure.
        /// </summary>
        /// <param name="characterSkillPoints">The character's total skill points, unallocated included.</param>
        public static int SkillPointsPerLargeInjector(long characterSkillPoints)
            => (int)Large.GrantAt(characterSkillPoints);

        /// <summary>
        /// Plans a batch of a single injector kind.
        /// </summary>
        /// <param name="kind">Which item to use.</param>
        /// <param name="startSkillPoints">The character's allocated skill points now.</param>
        /// <param name="skillPointsNeeded">How many skill points the plan still needs.</param>
        /// <param name="unallocatedSkillPoints">
        /// Skill points the character holds but has not spent. They do not pay for the plan,
        /// but they do move the bracket, so they are counted.
        /// </param>
        public static InjectionPlan Plan(
            InjectorKind kind,
            long startSkillPoints,
            long skillPointsNeeded,
            long unallocatedSkillPoints = 0)
        {
            if (skillPointsNeeded <= 0)
                return InjectionPlan.Empty;

            InjectorDefinition definition = Get(kind);
            long total = Clamp(startSkillPoints) + Clamp(unallocatedSkillPoints);
            long remaining = skillPointsNeeded;
            long granted = 0;
            int count = 0;

            while (remaining > 0 && count < MaxInjectorsPerPlan)
            {
                long grant = definition.GrantAt(total);
                total += grant;
                granted += grant;
                remaining -= grant;
                count++;
            }

            return new InjectionPlan(
                kind == InjectorKind.Large ? count : 0,
                kind == InjectorKind.Small ? count : 0,
                granted,
                total,
                Math.Max(0, granted - skillPointsNeeded));
        }

        /// <summary>
        /// Plans the cheapest-in-items mix: Large injectors for the bulk, Small ones to land
        /// close to the target instead of overshooting by up to a full Large.
        /// </summary>
        /// <param name="startSkillPoints">The character's allocated skill points now.</param>
        /// <param name="skillPointsNeeded">How many skill points the plan still needs.</param>
        /// <param name="unallocatedSkillPoints">Unallocated skill points, counted for the bracket only.</param>
        public static InjectionPlan PlanMixed(
            long startSkillPoints,
            long skillPointsNeeded,
            long unallocatedSkillPoints = 0)
        {
            if (skillPointsNeeded <= 0)
                return InjectionPlan.Empty;

            long total = Clamp(startSkillPoints) + Clamp(unallocatedSkillPoints);
            long remaining = skillPointsNeeded;
            long granted = 0;
            int largeCount = 0;
            int smallCount = 0;

            while (remaining > 0 && largeCount + smallCount < MaxInjectorsPerPlan)
            {
                long largeGrant = Large.GrantAt(total);

                if (remaining >= largeGrant)
                {
                    total += largeGrant;
                    granted += largeGrant;
                    remaining -= largeGrant;
                    largeCount++;
                }
                else
                {
                    long smallGrant = Small.GrantAt(total);
                    total += smallGrant;
                    granted += smallGrant;
                    remaining -= smallGrant;
                    smallCount++;
                }
            }

            return new InjectionPlan(
                largeCount,
                smallCount,
                granted,
                total,
                Math.Max(0, granted - skillPointsNeeded));
        }

        private static long Clamp(long value) => value < 0 ? 0 : value;
    }
}
