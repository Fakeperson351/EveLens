// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace EveLens.Common.Services
{
    /// <summary>
    /// Live prices for the two skill injector items, used by the plan cost estimates.
    /// </summary>
    /// <remarks>
    /// Source is official ESI only (Architectural Law 15 forbids third-party EVE data, and the
    /// legacy EveMarketer provider is dead). Strategy per item: the lowest Jita 4-4 sell order,
    /// falling back to ESI's global <c>average_price</c> when no sell order is available.
    /// <c>adjusted_price</c> is deliberately never used — it runs ~20% below market for injectors
    /// and is 0 for the Small injector.
    ///
    /// Prices are cached for <see cref="CacheLifetime"/>; a stale entry is still returned while a
    /// refresh is in flight, because "last known price" beats "no price" for an estimate.
    /// </remarks>
    public sealed class InjectorPriceService
    {
        /// <summary>Type ID of the Large Skill Injector.</summary>
        public const int LargeSkillInjectorTypeId = 40520;

        /// <summary>Type ID of the Small Skill Injector.</summary>
        public const int SmallSkillInjectorTypeId = 45635;

        /// <summary>How long a fetched price is considered fresh.</summary>
        public static readonly TimeSpan CacheLifetime = TimeSpan.FromHours(1);

        /// <summary>
        /// How long to wait before retrying after a failed fetch. Without this, every UI repaint
        /// would hammer ESI while the network is down.
        /// </summary>
        public static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(5);

        private static readonly int[] s_trackedTypeIds = { LargeSkillInjectorTypeId, SmallSkillInjectorTypeId };

        private const string JitaRegionId = "10000002";
        private const string EsiBase = "https://esi.evetech.net/latest/";

        private readonly Dictionary<int, CachedPrice> m_prices = new();
        private readonly SemaphoreSlim m_refreshGate = new(1, 1);
        private readonly Func<CancellationToken, Task<IReadOnlyDictionary<int, double>>> m_fetchAll;
        private readonly Func<DateTimeOffset> m_clock;

        /// <summary>
        /// Initializes a service that talks to ESI.
        /// </summary>
        public InjectorPriceService()
            : this(FetchFromEsiAsync, () => DateTimeOffset.UtcNow)
        {
        }

        /// <summary>
        /// Initializes a service with an injectable price source, for tests.
        /// </summary>
        /// <param name="fetchAll">Fetches the current price of every tracked type.</param>
        /// <param name="clock">Supplies the current time; the default is the system clock.</param>
        public InjectorPriceService(
            Func<CancellationToken, Task<IReadOnlyDictionary<int, double>>> fetchAll,
            Func<DateTimeOffset>? clock = null)
        {
            m_fetchAll = fetchAll ?? throw new ArgumentNullException(nameof(fetchAll));
            m_clock = clock ?? (() => DateTimeOffset.UtcNow);
        }

        /// <summary>Gets the type IDs this service tracks.</summary>
        public static IReadOnlyList<int> TrackedTypeIds => s_trackedTypeIds;

        /// <summary>Gets when prices were last refreshed, in UTC, or null if never.</summary>
        public DateTimeOffset? LastRefreshUtc { get; private set; }

        /// <summary>Gets when a refresh was last attempted, in UTC, or null if never.</summary>
        public DateTimeOffset? LastAttemptUtc { get; private set; }

        /// <summary>Gets whether any price is cached at all.</summary>
        public bool HasAnyPrice => m_prices.Count > 0;

        /// <summary>Gets whether the cache is due for a refresh.</summary>
        public bool NeedsRefresh
        {
            get
            {
                DateTimeOffset now = m_clock();

                // A recent failed attempt holds off retries until the cooldown expires.
                if (LastAttemptUtc is DateTimeOffset attempted && now - attempted < RetryInterval)
                    return false;

                return LastRefreshUtc is null || now - LastRefreshUtc.Value >= CacheLifetime;
            }
        }

        /// <summary>
        /// Gets the last known price for a type, or 0 when nothing has ever been fetched.
        /// A stale price is returned rather than 0 so callers can keep estimating.
        /// </summary>
        /// <param name="typeId">The EVE type ID.</param>
        public double GetPrice(int typeId)
            => m_prices.TryGetValue(typeId, out CachedPrice cached) ? cached.Price : 0;

        /// <summary>
        /// Tries to get the last known price for a type.
        /// </summary>
        /// <param name="typeId">The EVE type ID.</param>
        /// <param name="price">The price, when one is known.</param>
        public bool TryGetPrice(int typeId, out double price)
        {
            if (m_prices.TryGetValue(typeId, out CachedPrice cached))
            {
                price = cached.Price;
                return true;
            }

            price = 0;
            return false;
        }

        /// <summary>
        /// Gets whether the cached price for a type is still within <see cref="CacheLifetime"/>.
        /// </summary>
        /// <param name="typeId">The EVE type ID.</param>
        public bool IsFresh(int typeId)
            => m_prices.TryGetValue(typeId, out CachedPrice cached) &&
               m_clock() - cached.FetchedAt < CacheLifetime;

        /// <summary>
        /// Refreshes prices from the source. Never throws: a failed refresh leaves the previous
        /// values in place, which is what an estimate wants.
        /// </summary>
        /// <param name="force">When true, refreshes even if the cache is still fresh.</param>
        /// <param name="cancellationToken">Cancels the refresh.</param>
        /// <returns>True when at least one price was updated.</returns>
        public async Task<bool> RefreshAsync(bool force = false, CancellationToken cancellationToken = default)
        {
            if (!force && !NeedsRefresh)
                return false;

            await m_refreshGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // Another caller may have refreshed while we waited for the gate.
                if (!force && !NeedsRefresh)
                    return false;

                LastAttemptUtc = m_clock();

                IReadOnlyDictionary<int, double> fetched;
                try
                {
                    fetched = await m_fetchAll(cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return false;
                }
                catch
                {
                    // Network/parse failures must not break the UI thread or the estimate.
                    return false;
                }

                if (fetched is null || fetched.Count == 0)
                    return false;

                DateTimeOffset now = m_clock();
                bool updated = false;
                foreach (KeyValuePair<int, double> pair in fetched)
                {
                    if (pair.Value <= 0 || double.IsNaN(pair.Value) || double.IsInfinity(pair.Value))
                        continue;

                    m_prices[pair.Key] = new CachedPrice(pair.Value, now);
                    updated = true;
                }

                if (updated)
                    LastRefreshUtc = now;

                return updated;
            }
            finally
            {
                m_refreshGate.Release();
            }
        }

        private static async Task<IReadOnlyDictionary<int, double>> FetchFromEsiAsync(CancellationToken cancellationToken)
        {
            var result = new Dictionary<int, double>();

            // 1. Precise: the cheapest Jita 4-4 sell order per type.
            foreach (int typeId in s_trackedTypeIds)
            {
                double? price = await FetchJitaSellMinimumAsync(typeId, cancellationToken).ConfigureAwait(false);
                if (price is > 0)
                    result[typeId] = price.Value;
            }

            // 2. Fallback: ESI's global average for anything still missing (one request for all).
            if (result.Count < s_trackedTypeIds.Length)
            {
                IReadOnlyDictionary<int, double> averages = await FetchGlobalAveragesAsync(cancellationToken)
                    .ConfigureAwait(false);
                foreach (int typeId in s_trackedTypeIds)
                {
                    if (!result.ContainsKey(typeId) &&
                        averages.TryGetValue(typeId, out double average) && average > 0)
                    {
                        result[typeId] = average;
                    }
                }
            }

            return result;
        }

        private static async Task<double?> FetchJitaSellMinimumAsync(int typeId, CancellationToken cancellationToken)
        {
            var uri = new Uri($"{EsiBase}markets/{JitaRegionId}/orders/?datasource=tranquility" +
                              $"&order_type=sell&type_id={typeId.ToString(System.Globalization.CultureInfo.InvariantCulture)}");

            var response = await Util.DownloadJsonAsync<List<SerializableEsiMarketOrder>>(uri)
                .ConfigureAwait(false);

            if (response.HasError || response.Result is null)
                return null;

            cancellationToken.ThrowIfCancellationRequested();

            double min = double.MaxValue;
            foreach (SerializableEsiMarketOrder order in response.Result)
            {
                if (order.IsBuyOrder || order.Price <= 0)
                    continue;

                if (order.Price < min)
                    min = order.Price;
            }

            return min == double.MaxValue ? null : min;
        }

        private static async Task<IReadOnlyDictionary<int, double>> FetchGlobalAveragesAsync(
            CancellationToken cancellationToken)
        {
            var result = new Dictionary<int, double>();
            var uri = new Uri($"{EsiBase}markets/prices/?datasource=tranquility");

            var response = await Util.DownloadJsonAsync<List<SerializableEsiMarketPrice>>(uri)
                .ConfigureAwait(false);

            if (response.HasError || response.Result is null)
                return result;

            cancellationToken.ThrowIfCancellationRequested();

            var wanted = new HashSet<int>(s_trackedTypeIds);
            foreach (SerializableEsiMarketPrice price in response.Result)
            {
                if (wanted.Contains(price.TypeId) && price.AveragePrice > 0)
                    result[price.TypeId] = price.AveragePrice;
            }

            return result;
        }

        private readonly record struct CachedPrice(double Price, DateTimeOffset FetchedAt);

        /// <summary>One entry of <c>GET /markets/{region_id}/orders/</c>.</summary>
        [DataContract]
        internal sealed class SerializableEsiMarketOrder
        {
            [DataMember(Name = "price")]
            public double Price { get; set; }

            [DataMember(Name = "is_buy_order")]
            public bool IsBuyOrder { get; set; }
        }

        /// <summary>One entry of <c>GET /markets/prices/</c>.</summary>
        [DataContract]
        internal sealed class SerializableEsiMarketPrice
        {
            [DataMember(Name = "type_id")]
            public int TypeId { get; set; }

            [DataMember(Name = "average_price")]
            public double AveragePrice { get; set; }

            [DataMember(Name = "adjusted_price")]
            public double AdjustedPrice { get; set; }
        }
    }
}
