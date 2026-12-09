// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace EveLens.Common.Services
{
    /// <summary>
    /// Tracks when each character's Omega time runs out.
    /// </summary>
    /// <remarks>
    /// ESI exposes no subscription state at all, so this figure can only be user-maintained:
    /// the player enters the expiry date once, and the tracker counts the days down.
    ///
    /// Storage is deliberately a separate JSON file rather than the character settings block.
    /// The settings pipeline carries migration and round-trip contracts, and one optional date
    /// does not justify touching it; if this graduates into a first-class setting it can be
    /// copied across in a single migration.
    /// </remarks>
    public sealed class OmegaTracker
    {
        private const string FileName = "omega-expiry.json";
        private static readonly JsonSerializerOptions s_jsonOptions = new() { WriteIndented = true };

        private readonly string m_filePath;
        private readonly Func<DateTime> m_today;
        private readonly object m_gate = new();
        private Dictionary<Guid, DateTime>? m_entries;

        /// <summary>
        /// Initializes a tracker over a data directory.
        /// </summary>
        /// <param name="dataDirectory">Where <c>omega-expiry.json</c> lives.</param>
        /// <param name="today">Supplies today's date; the default is the system clock.</param>
        public OmegaTracker(string dataDirectory, Func<DateTime>? today = null)
        {
            if (string.IsNullOrWhiteSpace(dataDirectory))
                throw new ArgumentException("Data directory is required.", nameof(dataDirectory));

            m_filePath = Path.Combine(dataDirectory, FileName);
            m_today = today ?? (() => DateTime.UtcNow);
        }

        /// <summary>Gets the path of the backing file.</summary>
        public string FilePath => m_filePath;

        /// <summary>
        /// Gets the stored expiry date, or null when the character is not tracked.
        /// </summary>
        /// <param name="characterGuid">The character's stable identifier.</param>
        public DateTime? GetExpiry(Guid characterGuid)
        {
            lock (m_gate)
            {
                return Load().TryGetValue(characterGuid, out DateTime expiry) ? expiry : null;
            }
        }

        /// <summary>
        /// Stores (or clears, when null) the expiry date and persists immediately.
        /// </summary>
        /// <param name="characterGuid">The character's stable identifier.</param>
        /// <param name="expiry">The last day of Omega time, or null to stop tracking.</param>
        public void SetExpiry(Guid characterGuid, DateTime? expiry)
        {
            lock (m_gate)
            {
                Dictionary<Guid, DateTime> entries = Load();

                if (expiry is null)
                {
                    if (!entries.Remove(characterGuid))
                        return;
                }
                else
                {
                    DateTime date = expiry.Value.Date;
                    if (entries.TryGetValue(characterGuid, out DateTime current) && current == date)
                        return;

                    entries[characterGuid] = date;
                }

                Save(entries);
            }
        }

        /// <summary>
        /// Gets how many days of Omega remain, or null when the character is not tracked.
        /// A past expiry yields a value below zero.
        /// </summary>
        /// <param name="characterGuid">The character's stable identifier.</param>
        public int? DaysRemaining(Guid characterGuid)
        {
            DateTime? expiry = GetExpiry(characterGuid);
            if (expiry is null)
                return null;

            return (expiry.Value.Date - m_today().Date).Days;
        }

        /// <summary>
        /// Parses a date typed into the dialog. Accepts ISO (yyyy-MM-dd) and local formats.
        /// </summary>
        /// <param name="text">The typed text.</param>
        public static DateTime? ParseDate(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            text = text.Trim();
            if (DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime iso))
                return iso.Date;

            return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None,
                out DateTime parsed)
                ? parsed.Date
                : null;
        }

        private Dictionary<Guid, DateTime> Load()
        {
            if (m_entries is not null)
                return m_entries;

            m_entries = new Dictionary<Guid, DateTime>();
            try
            {
                if (!File.Exists(m_filePath))
                    return m_entries;

                Dictionary<string, string>? stored =
                    JsonSerializer.Deserialize<Dictionary<string, string>>(
                        File.ReadAllText(m_filePath));

                if (stored is null)
                    return m_entries;

                foreach ((string key, string value) in stored)
                {
                    if (Guid.TryParse(key, out Guid characterGuid) &&
                        DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out DateTime expiry))
                    {
                        m_entries[characterGuid] = expiry.Date;
                    }
                }
            }
            catch (IOException)
            {
                // A damaged or unreadable file must not stop the app; tracking simply starts empty.
            }
            catch (JsonException)
            {
                // Same as above: bad JSON is treated as "nothing tracked yet".
            }

            return m_entries;
        }

        private void Save(Dictionary<Guid, DateTime> entries)
        {
            try
            {
                var serialized = new Dictionary<string, string>(entries.Count);
                foreach ((Guid key, DateTime value) in entries)
                    serialized[key.ToString("D", CultureInfo.InvariantCulture)] = value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

                string? directory = Path.GetDirectoryName(m_filePath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                File.WriteAllText(m_filePath, JsonSerializer.Serialize(serialized, s_jsonOptions));
            }
            catch (IOException)
            {
                // Losing the write is annoying but never fatal: the in-memory value still shows.
            }
        }
    }
}
