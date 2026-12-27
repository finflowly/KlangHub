using System;
using System.Collections.Generic;
using System.Linq;

namespace KlangHub.Core.NowPlaying
{
    public static class NowPlayingText
    {
        private const string ArtistTitleSeparator = " - ";

        public static NowPlayingTrack Parse(string? content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return new NowPlayingTrack();

            var lines = content
                .Replace("\r\n", "\n")
                .Split('\n')
                .Select(line => line.Trim())
                .Where(line => line.Length > 0)
                .ToList();

            if (lines.Count == 0)
                return new NowPlayingTrack();

            var labelled = ParseLabelled(lines);
            if (labelled != null)
                return labelled;

            return lines.Count == 1 ? ParseSingleLine(lines[0]) : ParsePlainLines(lines);
        }

        public static string? StationOf(string? title)
        {
            var text = title?.Trim() ?? string.Empty;
            if (!text.Contains("://", StringComparison.Ordinal) || text.Contains(' ')
                || !Uri.TryCreate(text, UriKind.Absolute, out var address) || address.IsFile)
                return null;

            return address.HostNameType == UriHostNameType.Dns ? address.Host : "Radio";
        }

        private static NowPlayingTrack? ParseLabelled(IEnumerable<string> lines)
        {
            string? title = null, artist = null, album = null, file = null;
            var recognised = false;

            foreach (var line in lines)
            {
                var separator = line.IndexOfAny(new[] { ':', '=' });
                if (separator <= 0)
                    continue;

                var label = line[..separator].Trim().TrimStart('$').ToLowerInvariant();
                var value = Clean(line[(separator + 1)..]);
                if (value == null)
                    continue;

                switch (label)
                {
                    case "artist": artist = value; recognised = true; break;
                    case "title": title = value; recognised = true; break;
                    case "album": album = value; recognised = true; break;
                    case "file": file = value; recognised = true; break;
                }
            }

            if (!recognised)
                return null;

            return new NowPlayingTrack { Title = title, Artist = artist, Album = album, FilePath = file };
        }

        private static NowPlayingTrack ParseSingleLine(string line)
        {
            var separator = line.IndexOf(ArtistTitleSeparator, StringComparison.Ordinal);
            if (separator < 0)
                return new NowPlayingTrack { Title = Clean(line) };

            return new NowPlayingTrack
            {
                Artist = Clean(line[..separator]),
                Title = Clean(line[(separator + ArtistTitleSeparator.Length)..])
            };
        }

        private static NowPlayingTrack ParsePlainLines(IReadOnlyList<string> lines) => new()
        {
            Artist = Clean(lines[0]),
            Title = Clean(lines[1]),
            Album = lines.Count > 2 ? Clean(lines[2]) : null
        };

        private static string? Clean(string? value)
        {
            var trimmed = value?.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith('$'))
                return null;

            return trimmed;
        }
    }
}
