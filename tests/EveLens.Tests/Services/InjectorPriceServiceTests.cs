// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EveLens.Common.Services;
using FluentAssertions;
using Xunit;

namespace EveLens.Tests.Services
{
    /// <summary>
    /// Locks the injector price cache: the one-hour freshness window, the retry cooldown after a
    /// failed fetch, and the rule that a stale price is better than no price.
    /// </summary>
    public class InjectorPriceServiceTests
    {
        private const int LargeId = InjectorPriceService.LargeSkillInjectorTypeId;
        private const int SmallId = InjectorPriceService.SmallSkillInjectorTypeId;

        private sealed class Clock
        {
            public DateTimeOffset Now { get; set; } = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
            public void Advance(TimeSpan by) => Now = Now.Add(by);
        }

        private static InjectorPriceService CreateService(
            Clock clock,
            Func<CancellationToken, Task<IReadOnlyDictionary<int, double>>> fetch,
            out Func<int> callCount)
        {
            int calls = 0;
            callCount = () => calls;

            var service = new InjectorPriceService(
                async ct =>
                {
                    calls++;
                    return await fetch(ct).ConfigureAwait(false);
                },
                () => clock.Now);

            return service;
        }

        private static Task<IReadOnlyDictionary<int, double>> GoodFetch()
            => Task.FromResult<IReadOnlyDictionary<int, double>>(
                new Dictionary<int, double>
                {
                    [LargeId] = 690_000_000,
                    [SmallId] = 145_200_000,
                });

        [Fact]
        public void NothingIsKnown_BeforeFirstRefresh()
        {
            var clock = new Clock();
            var service = CreateService(clock, _ => GoodFetch(), out _);

            service.HasAnyPrice.Should().BeFalse();
            service.GetPrice(LargeId).Should().Be(0);
            service.TryGetPrice(LargeId, out _).Should().BeFalse();
            service.NeedsRefresh.Should().BeTrue("nothing has been fetched yet");
        }

        [Fact]
        public async Task Refresh_PopulatesBothTypeIds()
        {
            var clock = new Clock();
            var service = CreateService(clock, _ => GoodFetch(), out _);

            (await service.RefreshAsync()).Should().BeTrue();

            service.GetPrice(LargeId).Should().Be(690_000_000);
            service.GetPrice(SmallId).Should().Be(145_200_000);
            service.HasAnyPrice.Should().BeTrue();
            service.LastRefreshUtc.Should().Be(clock.Now);
            service.IsFresh(LargeId).Should().BeTrue();
        }

        [Fact]
        public async Task SecondRefresh_InsideTheHour_DoesNotHitTheSource()
        {
            var clock = new Clock();
            var service = CreateService(clock, _ => GoodFetch(), out Func<int> calls);

            await service.RefreshAsync();
            clock.Advance(TimeSpan.FromMinutes(59));

            (await service.RefreshAsync()).Should().BeFalse();
            calls().Should().Be(1, "the cache is still fresh");
        }

        [Fact]
        public async Task Refresh_AfterTheHour_HitsTheSourceAgain()
        {
            var clock = new Clock();
            var service = CreateService(clock, _ => GoodFetch(), out Func<int> calls);

            await service.RefreshAsync();
            clock.Advance(InjectorPriceService.CacheLifetime + TimeSpan.FromMinutes(1));

            service.NeedsRefresh.Should().BeTrue();
            (await service.RefreshAsync()).Should().BeTrue();
            calls().Should().Be(2);
        }

        [Fact]
        public async Task ForcedRefresh_IgnoresTheCache()
        {
            var clock = new Clock();
            var service = CreateService(clock, _ => GoodFetch(), out Func<int> calls);

            await service.RefreshAsync();
            (await service.RefreshAsync(force: true)).Should().BeTrue();
            calls().Should().Be(2);
        }

        [Fact]
        public async Task FailedRefresh_KeepsTheLastKnownPrice()
        {
            var clock = new Clock();
            bool failing = false;
            var service = CreateService(
                clock,
                _ => failing
                    ? Task.FromException<IReadOnlyDictionary<int, double>>(new InvalidOperationException("network"))
                    : GoodFetch(),
                out _);

            await service.RefreshAsync();
            double before = service.GetPrice(LargeId);

            failing = true;
            clock.Advance(InjectorPriceService.CacheLifetime + TimeSpan.FromMinutes(1));

            (await service.RefreshAsync()).Should().BeFalse();
            service.GetPrice(LargeId).Should().Be(before, "a stale price beats no price");
        }

        [Fact]
        public async Task FailedRefresh_CoolsDownBeforeRetrying()
        {
            var clock = new Clock();
            var service = CreateService(
                clock,
                _ => Task.FromException<IReadOnlyDictionary<int, double>>(new InvalidOperationException("network")),
                out Func<int> calls);

            (await service.RefreshAsync()).Should().BeFalse();
            calls().Should().Be(1);

            service.NeedsRefresh.Should().BeFalse("the retry cooldown is still running");

            (await service.RefreshAsync()).Should().BeFalse();
            calls().Should().Be(1, "no retry inside the cooldown");

            clock.Advance(InjectorPriceService.RetryInterval + TimeSpan.FromSeconds(1));
            service.NeedsRefresh.Should().BeTrue();
        }

        [Fact]
        public async Task EmptyOrInvalidPayload_IsIgnored()
        {
            var clock = new Clock();
            var service = CreateService(
                clock,
                _ => Task.FromResult<IReadOnlyDictionary<int, double>>(
                    new Dictionary<int, double>
                    {
                        [LargeId] = 0,
                        [SmallId] = double.NaN,
                    }),
                out _);

            (await service.RefreshAsync()).Should().BeFalse();
            service.HasAnyPrice.Should().BeFalse();
            service.GetPrice(LargeId).Should().Be(0);
        }

        [Fact]
        public void NullFetcher_IsRejected()
        {
            var act = () => new InjectorPriceService(null!);
            act.Should().Throw<ArgumentNullException>();
        }

        [Fact]
        public void TrackedTypeIds_AreTheTwoInjectors()
        {
            InjectorPriceService.TrackedTypeIds.Should().BeEquivalentTo(new[] { 40520, 45635 });
            InjectorPriceService.CacheLifetime.Should().Be(TimeSpan.FromHours(1));
        }
    }
}
