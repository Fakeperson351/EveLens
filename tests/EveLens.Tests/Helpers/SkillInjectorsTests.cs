// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using EveLens.Common.Helpers;
using FluentAssertions;
using Xunit;

namespace EveLens.Tests.Helpers
{
    /// <summary>
    /// Locks the injector maths: bracket tables, the fact that the bracket must be re-evaluated
    /// after every injector, and that unallocated skill points move the bracket without paying
    /// for the plan. The boundary cases here are the ones a divide-once implementation gets wrong.
    /// </summary>
    public class SkillInjectorsTests
    {
        #region Bracket tables

        [Theory]
        [InlineData(0, 500_000)]
        [InlineData(4_999_999, 500_000)]
        [InlineData(5_000_000, 400_000)]
        [InlineData(49_999_999, 400_000)]
        [InlineData(50_000_000, 300_000)]
        [InlineData(79_999_999, 300_000)]
        [InlineData(80_000_000, 150_000)]
        [InlineData(200_000_000, 150_000)]
        public void Large_GrantAt_FollowsBrackets(long totalSkillPoints, long expected)
        {
            SkillInjectors.Large.GrantAt(totalSkillPoints).Should().Be(expected);
        }

        [Theory]
        [InlineData(0, 100_000)]
        [InlineData(4_999_999, 100_000)]
        [InlineData(5_000_000, 80_000)]
        [InlineData(49_999_999, 80_000)]
        [InlineData(50_000_000, 60_000)]
        [InlineData(79_999_999, 60_000)]
        [InlineData(80_000_000, 30_000)]
        [InlineData(200_000_000, 30_000)]
        public void Small_GrantAt_FollowsBrackets(long totalSkillPoints, long expected)
        {
            SkillInjectors.Small.GrantAt(totalSkillPoints).Should().Be(expected);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(5_000_000)]
        [InlineData(50_000_000)]
        [InlineData(80_000_000)]
        public void Small_IsExactlyOneFifthOfLarge_InEveryBracket(long totalSkillPoints)
        {
            long large = SkillInjectors.Large.GrantAt(totalSkillPoints);
            long small = SkillInjectors.Small.GrantAt(totalSkillPoints);

            small.Should().Be(large / 5);
        }

        [Fact]
        public void Definitions_CarryRealTypeIds()
        {
            SkillInjectors.Large.TypeId.Should().Be(40520);
            SkillInjectors.Small.TypeId.Should().Be(45635);
            SkillInjectors.All.Should().HaveCount(2);
        }

        [Fact]
        public void Definitions_DoNotShareBracketTable()
        {
            SkillInjectors.Large.Brackets.Should().NotBeSameAs(SkillInjectors.Small.Brackets);
        }

        #endregion

        #region Plan — boundary crossings

        /// <summary>
        /// The audit counterexample: 4.9M SP needs +1M. A single-bracket division (500k throughout)
        /// answers 2 injectors; the batch crosses 5M after the first one and needs 3.
        /// </summary>
        [Fact]
        public void Plan_CrossesFiveMillionBracket_NeedsThreeInjectors()
        {
            InjectionPlan plan = SkillInjectors.Plan(InjectorKind.Large, 4_900_000, 1_000_000);

            plan.LargeCount.Should().Be(3);
            plan.GainedSkillPoints.Should().Be(1_300_000, "500k + 400k + 400k");
            plan.FinalSkillPoints.Should().Be(6_200_000);
            plan.OverageSkillPoints.Should().Be(300_000);
        }

        /// <summary>
        /// Same class of bug one bracket higher: 49M SP needs +2M. Dividing by 400k answers 5,
        /// but the batch crosses 50M and the last injectors only give 300k, so it needs 6.
        /// </summary>
        [Fact]
        public void Plan_CrossesFiftyMillionBracket_NeedsSixInjectors()
        {
            InjectionPlan plan = SkillInjectors.Plan(InjectorKind.Large, 49_000_000, 2_000_000);

            plan.LargeCount.Should().Be(6);
            plan.GainedSkillPoints.Should().Be(2_100_000, "400k + 400k + 400k + 300k + 300k + 300k");
            plan.FinalSkillPoints.Should().Be(51_100_000);
        }

        [Fact]
        public void Plan_StaysInsideOneBracket_IsPlainDivision()
        {
            // 10M + 1M at 400k per injector: 3 injectors is both the division and the iteration.
            InjectionPlan plan = SkillInjectors.Plan(InjectorKind.Large, 10_000_000, 1_000_000);

            plan.LargeCount.Should().Be(3);
            plan.OverageSkillPoints.Should().Be(200_000);
        }

        [Fact]
        public void Plan_LandsExactly_WithNoOverage()
        {
            InjectionPlan plan = SkillInjectors.Plan(InjectorKind.Large, 0, 500_000);

            plan.LargeCount.Should().Be(1);
            plan.OverageSkillPoints.Should().Be(0);
        }

        [Fact]
        public void Plan_LargeOnTinyDeficit_WastesAlmostAWholeInjector()
        {
            InjectionPlan plan = SkillInjectors.Plan(InjectorKind.Large, 0, 100_000);

            plan.LargeCount.Should().Be(1);
            plan.OverageSkillPoints.Should().Be(400_000);
        }

        #endregion

        #region Plan — unallocated SP

        /// <summary>
        /// Unallocated SP cannot pay for a plan, but they do move the bracket: the same character
        /// needs one injector when holding nothing back and two when sitting on 600k unallocated.
        /// </summary>
        [Fact]
        public void Plan_CountsUnallocatedTowardsBracket_ButNotTowardsProgress()
        {
            InjectionPlan withoutUnallocated = SkillInjectors.Plan(InjectorKind.Large, 4_500_000, 450_000, 0);
            InjectionPlan withUnallocated = SkillInjectors.Plan(InjectorKind.Large, 4_500_000, 450_000, 600_000);

            withoutUnallocated.LargeCount.Should().Be(1, "at 4.5M each injector gives 500k");
            withUnallocated.LargeCount.Should().Be(2, "at 4.5M + 600k unallocated the bracket is 400k");
        }

        #endregion

        #region Plan — edge cases

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void Plan_NoDeficit_ReturnsEmpty(long needed)
        {
            InjectionPlan plan = SkillInjectors.Plan(InjectorKind.Large, 10_000_000, needed);

            plan.IsEmpty.Should().BeTrue();
            plan.TotalCount.Should().Be(0);
            plan.GainedSkillPoints.Should().Be(0);
        }

        [Fact]
        public void Plan_FinalSkillPointsEqualsStartPlusGained()
        {
            InjectionPlan plan = SkillInjectors.Plan(InjectorKind.Large, 12_345_678, 3_000_000);

            plan.FinalSkillPoints.Should().Be(12_345_678 + plan.GainedSkillPoints);
        }

        [Fact]
        public void Plan_SmallKind_AccountsOnlySmalls()
        {
            InjectionPlan plan = SkillInjectors.Plan(InjectorKind.Small, 0, 250_000);

            plan.SmallCount.Should().Be(3);
            plan.LargeCount.Should().Be(0);
            plan.TotalCount.Should().Be(3);
        }

        #endregion

        #region PlanMixed

        [Fact]
        public void PlanMixed_UsesOneSmall_InsteadOfAWastedLarge()
        {
            InjectionPlan plan = SkillInjectors.PlanMixed(0, 100_000);

            plan.SmallCount.Should().Be(1);
            plan.LargeCount.Should().Be(0);
            plan.OverageSkillPoints.Should().Be(0);
        }

        [Fact]
        public void PlanMixed_BulkByLarge_TailBySmall()
        {
            InjectionPlan plan = SkillInjectors.PlanMixed(0, 1_150_000);

            plan.LargeCount.Should().Be(2, "1M of the deficit");
            plan.SmallCount.Should().Be(2, "the 150k tail, covered by two 100k smalls");
            plan.GainedSkillPoints.Should().Be(1_200_000);
            plan.OverageSkillPoints.Should().Be(50_000);
        }

        [Fact]
        public void PlanMixed_WastesLessThanLargeOnly()
        {
            const long deficit = 1_150_000;
            InjectionPlan largeOnly = SkillInjectors.Plan(InjectorKind.Large, 0, deficit);
            InjectionPlan mixed = SkillInjectors.PlanMixed(0, deficit);

            mixed.OverageSkillPoints.Should().BeLessThan(largeOnly.OverageSkillPoints);
            mixed.TotalCount.Should().BeGreaterThan(largeOnly.TotalCount, "smalls cost more items for less waste");
        }

        [Fact]
        public void PlanMixed_NoDeficit_ReturnsEmpty()
        {
            SkillInjectors.PlanMixed(50_000_000, 0).IsEmpty.Should().BeTrue();
        }

        #endregion

        #region Legacy surface

        [Theory]
        [InlineData(0, 500_000)]
        [InlineData(5_000_000, 400_000)]
        [InlineData(80_000_000, 150_000)]
        public void Legacy_SkillPointsPerLargeInjector_MatchesDefinition(long totalSkillPoints, int expected)
        {
            SkillInjectors.SkillPointsPerLargeInjector(totalSkillPoints).Should().Be(expected);
        }

        [Fact]
        public void Legacy_ExtractionConstants_AreIntact()
        {
            SkillInjectors.SkillPointsPerLargeExtraction.Should().Be(500_000);
            SkillInjectors.SkillPointsPerSmallExtraction.Should().Be(100_000);
            SkillInjectors.MinimumSkillPointsToExtract.Should().Be(5_000_000);
        }

        #endregion

        #region InjectorDefinition guards

        [Fact]
        public void GrantAt_NegativeSkillPoints_TreatedAsZero()
        {
            SkillInjectors.Large.GrantAt(-5).Should().Be(SkillInjectors.Large.MaxGrant);
        }

        [Fact]
        public void MaxGrant_EqualsLowestBracket()
        {
            SkillInjectors.Large.MaxGrant.Should().Be(500_000);
            SkillInjectors.Small.MaxGrant.Should().Be(100_000);
        }

        #endregion
    }
}
