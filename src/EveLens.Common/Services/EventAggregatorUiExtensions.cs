// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using EveLens.Core.Interfaces;

namespace EveLens.Common.Services
{
    /// <summary>
    /// UI-thread-safe event subscriptions.
    /// </summary>
    /// <remarks>
    /// Aggregator events are published from whatever thread produced them — most ESI updates come
    /// from the scheduler's background thread. A view handler that touches its own members
    /// (DataContext, named controls, collections bound to the visual tree) must therefore run on
    /// the UI thread, or Avalonia throws
    /// <c>InvalidOperationException: The calling thread cannot access this object</c>.
    ///
    /// Without this helper that exception is easy to write and hard to notice: the aggregator logs
    /// it and carries on, while the handler silently never does its work. Views should prefer
    /// <see cref="SubscribeOnUI{TEvent}"/> over <c>Subscribe</c> for exactly that reason.
    /// </remarks>
    public static class EventAggregatorUiExtensions
    {
        /// <summary>
        /// Subscribes to an event and invokes the handler on the UI thread.
        /// </summary>
        /// <typeparam name="TEvent">The event type.</typeparam>
        /// <param name="aggregator">The event aggregator.</param>
        /// <param name="handler">The handler; it may touch UI state freely.</param>
        /// <param name="dispatcher">
        /// Dispatcher to marshal through; defaults to <see cref="AppServices.Dispatcher"/>.
        /// When no dispatcher is available the handler runs inline, matching the old behaviour.
        /// </param>
        /// <returns>The subscription handle, to be disposed with the view.</returns>
        public static IDisposable SubscribeOnUI<TEvent>(
            this IEventAggregator aggregator,
            Action<TEvent> handler,
            IDispatcher? dispatcher = null)
            where TEvent : class
        {
            if (aggregator is null)
                throw new ArgumentNullException(nameof(aggregator));
            if (handler is null)
                throw new ArgumentNullException(nameof(handler));

            IDispatcher? target = dispatcher ?? AppServices.Dispatcher;

            return aggregator.Subscribe<TEvent>(eventData =>
            {
                if (target is null)
                {
                    handler(eventData);
                    return;
                }

                target.Post(() => handler(eventData));
            });
        }
    }
}
