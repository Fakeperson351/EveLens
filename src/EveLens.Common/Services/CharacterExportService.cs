// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using EveLens.Common.Data;
using EveLens.Common.Models;

namespace EveLens.Common.Services
{
    /// <summary>
    /// Writes a machine-readable snapshot of every loaded character: skill levels, skill points,
    /// attributes, balance and location.
    /// </summary>
    /// <remarks>
    /// EveLens persists only UI settings, never the character data itself — skills, wallet and
    /// location are pulled from ESI at runtime and live in memory. So this export is the only way
    /// to hand that state to an outside tool without granting it ESI access.
    ///
    /// The shape is deliberately stable and self-describing: numeric IDs next to display names
    /// (IDs survive localisation), ISO-8601 timestamps, explicit units, and a schema version.
    /// </remarks>
    public static class CharacterExportService
    {
        /// <summary>Version of the produced document.</summary>
        public const int SchemaVersion = 1;

        /// <summary>Name of the produced file.</summary>
        public const string FileName = "characters.json";

        private static readonly JsonSerializerOptions s_jsonOptions = new() { WriteIndented = true };

        /// <summary>
        /// Gets the default output path for a data directory.
        /// </summary>
        /// <param name="dataDirectory">The application's data directory.</param>
        public static string DefaultFilePath(string dataDirectory)
            => Path.Combine(dataDirectory, "exports", FileName);

        /// <summary>
        /// Builds the export document as JSON.
        /// </summary>
        /// <param name="characters">The characters to export.</param>
        /// <param name="appVersion">The application version, recorded for provenance.</param>
        /// <param name="generatedAtUtc">When the document was produced.</param>
        public static string BuildJson(
            IEnumerable<Character> characters,
            string appVersion,
            DateTime generatedAtUtc)
        {
            if (characters is null)
                throw new ArgumentNullException(nameof(characters));

            var document = new
            {
                schema = SchemaVersion,
                generatedAt = generatedAtUtc.ToUniversalTime()
                    .ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                evelens = new { version = appVersion ?? string.Empty },
                characters = characters
                    .Where(character => character is not null)
                    .OrderBy(character => character.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(BuildCharacter)
                    .ToArray(),
            };

            return JsonSerializer.Serialize(document, s_jsonOptions);
        }

        /// <summary>
        /// Writes the export document and returns the path it was written to.
        /// </summary>
        /// <param name="characters">The characters to export.</param>
        /// <param name="dataDirectory">The application's data directory.</param>
        /// <param name="appVersion">The application version.</param>
        public static string Write(
            IEnumerable<Character> characters,
            string dataDirectory,
            string appVersion)
        {
            string path = DefaultFilePath(dataDirectory);
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            File.WriteAllText(path, BuildJson(characters, appVersion, DateTime.UtcNow));
            return path;
        }

        private static object BuildCharacter(Character character) => new
        {
            guid = character.Guid.ToString("D", CultureInfo.InvariantCulture),
            id = character.CharacterID,
            name = character.Name,
            corporationId = character.CorporationID,
            allianceId = character.AllianceID == 0 ? (long?)null : character.AllianceID,
            accountStatus = character.EffectiveCharacterStatus.ToString().ToLowerInvariant(),
            skillPoints = character.SkillPoints,
            unallocatedSp = (long)character.FreeSkillPoints,
            balance = character.Balance,
            location = BuildLocation(character),
            attributes = BuildAttributes(character),
            skills = BuildSkills(character),
        };

        private static object? BuildLocation(Character character)
        {
            try
            {
                SolarSystem? system = character.LastKnownSolarSystem;
                if (system is null || system == SolarSystem.UNKNOWN)
                    return null;

                return new { systemId = system.ID, system = system.Name };
            }
            catch (InvalidOperationException)
            {
                // No location data yet (ESI has not answered); omit rather than fail the export.
                return null;
            }
        }

        private static object BuildAttributes(Character character) => new
        {
            intelligence = character.Intelligence.EffectiveValue,
            perception = character.Perception.EffectiveValue,
            willpower = character.Willpower.EffectiveValue,
            memory = character.Memory.EffectiveValue,
            charisma = character.Charisma.EffectiveValue,
        };

        private static object[] BuildSkills(Character character)
        {
            try
            {
                return character.Skills
                    .Where(skill => skill.IsKnown && skill.Level > 0)
                    .OrderBy(skill => skill.StaticData.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(skill => (object)new
                    {
                        id = skill.ID,
                        name = skill.StaticData.Name,
                        level = skill.Level,
                    })
                    .ToArray();
            }
            catch (InvalidOperationException)
            {
                return Array.Empty<object>();
            }
        }
    }
}
