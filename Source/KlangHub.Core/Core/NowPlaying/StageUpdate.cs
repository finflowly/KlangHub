using System;
using System.Collections.Generic;
using System.Globalization;

namespace KlangHub.Core.NowPlaying
{
    public sealed record StageUpdate
    {
        public string? Title { get; init; }

        public string? Artist { get; init; }

        public string? Album { get; init; }

        public string? Zone { get; init; }

        public string? Cover { get; init; }

        public string? Quality { get; init; }

        public double? Duration { get; init; }

        public bool NewTrack { get; init; }

        public static StageUpdate? For(NowPlayingTrack track, string? zone, string? coverUrl, bool isNewTrack)
        {
            if (track == null || track.IsEmpty)
                return null;

            return new StageUpdate
            {
                Title = Blank(track.Title),
                Artist = Blank(track.Artist),
                Album = Blank(track.Album),
                Zone = Blank(zone),
                Cover = Blank(coverUrl),
                Quality = QualityMark(track),
                Duration = track.Duration > TimeSpan.Zero ? track.Duration.Value.TotalSeconds : null,
                NewTrack = isNewTrack
            };
        }

        public string Describe()
        {
            var who = OneLine(Artist);
            var what = OneLine(Title);

            var named = who.Length > 0 && what.Length > 0
                ? who + " - " + what
                : who + what;

            return "stage: " + (named.Length > 0 ? named : "(nothing named)") +
                   ", " + (NewTrack ? "new track" : "same track") +
                   ", " + (string.IsNullOrWhiteSpace(Cover) ? "no cover" : "with a cover");
        }

        private static string OneLine(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            return string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }

        private static string? QualityMark(NowPlayingTrack track)
        {
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(track.Format))
                parts.Add(track.Format.Trim().ToUpperInvariant());

            if (track.BitDepth > 0)
                parts.Add(track.BitDepth.Value.ToString(CultureInfo.InvariantCulture) + " Bit");

            if (track.SampleRate > 0)
                parts.Add(Kilohertz(track.SampleRate.Value));

            return parts.Count == 0 ? null : string.Join(" · ", parts);
        }

        private static string Kilohertz(int hertz)
        {
            var khz = hertz / 1000.0;
            var rounded = Math.Round(khz, 1);
            return rounded == Math.Floor(rounded)
                ? ((int)rounded).ToString(CultureInfo.InvariantCulture) + " kHz"
                : rounded.ToString("0.0", CultureInfo.GetCultureInfo("de-DE")) + " kHz";
        }

        private const int LongestField = 512;

        private static string? Blank(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var trimmed = value.Trim();
            return trimmed.Length <= LongestField ? trimmed : trimmed[..LongestField];
        }
    }
}
