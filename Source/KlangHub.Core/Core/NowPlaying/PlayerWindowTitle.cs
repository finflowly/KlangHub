using System;
using System.Collections.Generic;
using System.Linq;

namespace KlangHub.Core.NowPlaying
{
    public static class PlayerWindowTitle
    {
        private static readonly string[] ProgrammeNames =
        {
            "clementine", "vlc media player", "vlc", "foobar2000", "aimp", "musicbee", "winamp",
            "deadbeef", "mpc-hc", "mpc-be", "audacious", "quod libet", "strawberry", "media player",
            "windows media player", "groove music", "itunes", "spotify"
        };

        private static readonly string[] ErrorWords = { "error", "errors", "fehler" };

        private static readonly string[] StateMarkers = { "[paused]", "[playing]", "[stopped]", "(paused)" };

        public static NowPlayingTrack Parse(string? processName, string? windowTitle)
        {
            var title = (windowTitle ?? string.Empty).Trim();
            if (title.Length == 0 || IsErrorWindow(title))
                return new NowPlayingTrack();

            title = StripStateMarker(title);
            title = StripProgrammeName(title);

            if (title.Length == 0 || IsOnlyProgrammeName(title))
                return new NowPlayingTrack();

            return NowPlayingText.Parse(title);
        }

        private static bool IsErrorWindow(string title)
        {
            foreach (var name in ProgrammeNames)
            {
                if (!title.StartsWith(name, StringComparison.OrdinalIgnoreCase))
                    continue;

                var rest = title[name.Length..];
                if (rest.Length > 1 && rest[0] == '-' && rest[1] != ' ' || ErrorWords.Contains(rest.Trim(' ', '-').ToLowerInvariant()))
                    return true;
            }

            return false;
        }

        private static string StripStateMarker(string title)
        {
            foreach (var marker in StateMarkers)
            {
                if (title.StartsWith(marker, StringComparison.OrdinalIgnoreCase))
                    return title[marker.Length..].Trim();
            }

            return title;
        }

        private static string StripProgrammeName(string title)
        {
            var separator = title.LastIndexOf(" - ", StringComparison.Ordinal);
            if (separator <= 0)
                return title;

            var tail = title[(separator + 3)..].Trim();
            return IsProgrammeName(tail) ? title[..separator].Trim() : title;
        }

        private static bool IsOnlyProgrammeName(string title)
        {
            var cleaned = title.TrimEnd('-', ' ').Trim();
            return cleaned.Length == 0 || IsProgrammeName(cleaned);
        }

        private static bool IsProgrammeName(string value)
        {
            var lower = value.Trim().ToLowerInvariant();
            if (lower.Length == 0)
                return false;

            foreach (var name in ProgrammeNames)
            {
                if (lower == name)
                    return true;

                if (lower.StartsWith(name + " ", StringComparison.Ordinal) &&
                    IsVersionish(lower[(name.Length + 1)..]))
                    return true;
            }

            return false;
        }

        private static bool IsVersionish(string rest) =>
            rest.Length > 0 && rest.All(c => char.IsDigit(c) || c == '.' || c == 'v' || c == 'r' || c == 'c' ||
                                             c == '-' || c == ' ' || c == 'b' || c == 'e' || c == 't' || c == 'a');
    }
}
