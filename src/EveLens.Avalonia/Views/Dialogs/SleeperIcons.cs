// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace EveLens.Avalonia.Views.Dialogs
{
    /// <summary>
    /// Loads and caches the sleeper hull and EWar icons bundled under
    /// <c>Assets/SleeperIcons</c>. The artwork comes from WHDBX (MIT).
    /// </summary>
    internal static class SleeperIcons
    {
        private static readonly Dictionary<string, Bitmap?> s_cache = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Gets the hull icon for a sleeper kind, or null when there is none.</summary>
        /// <param name="kind">The sleeper hull kind.</param>
        public static Bitmap? ForKind(string? kind) => Load(MapKind(kind));

        /// <summary>Gets the EWar icon for a behaviour tag, or null when the tag has no icon.</summary>
        /// <param name="tag">The behaviour tag, for example WEB.</param>
        public static Bitmap? ForTag(string? tag) => Load(MapTag(tag));

        private static string? MapKind(string? kind) => kind switch
        {
            "frigate" => "frigate",
            "destroyer" => "destroyer",
            "cruiser" => "cruiser",
            "battlecruiser" => "battlecruiser",
            "battleship" => "battleship",
            "sentry" => "sentry",
            "drifter_battleship" => "drifter_battleship",
            _ => null,
        };

        private static string? MapTag(string? tag) => tag switch
        {
            "WEB" => "web",
            "NEUT" => "neut",
            "DIS" => "dis",
            "SCRAM" => "scram",
            "RR" => "rr",
            _ => null,
        };

        private static Bitmap? Load(string? fileName)
        {
            if (fileName is null)
                return null;

            if (s_cache.TryGetValue(fileName, out Bitmap? cached))
                return cached;

            Bitmap? bitmap = null;
            try
            {
                var uri = new Uri($"avares://EveLens/Assets/SleeperIcons/{fileName}.png");
                using System.IO.Stream stream = AssetLoader.Open(uri);
                bitmap = new Bitmap(stream);
            }
            catch
            {
                // A missing icon must never break the dialog; the row falls back to a glyph.
                bitmap = null;
            }

            s_cache[fileName] = bitmap;
            return bitmap;
        }
    }
}
