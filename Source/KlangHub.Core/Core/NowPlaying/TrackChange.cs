using System;
using System.Linq;

namespace KlangHub.Core.NowPlaying
{
    public static class TrackChange
    {
        private static readonly TimeSpan LengthWobble = TimeSpan.FromSeconds(2);

        public static bool IsNewTrack(NowPlayingTrack? previous, NowPlayingTrack next)
        {
            if (next == null || next.IsEmpty)
                return false;

            if (previous == null || previous.IsEmpty)
                return true;

            if (Contradicts(previous.FilePath, next.FilePath, PathsDiffer))
                return true;

            if (!OneLineReadTwoWays(previous, next))
            {
                if (Contradicts(previous.Title, next.Title, TextDiffers))
                    return true;

                if (Contradicts(previous.Artist, next.Artist, TextDiffers))
                    return true;
            }

            if (previous.Duration != null && next.Duration != null &&
                (previous.Duration.Value - next.Duration.Value).Duration() > LengthWobble)
                return true;

            return false;
        }

        private static bool OneLineReadTwoWays(NowPlayingTrack previous, NowPlayingTrack next)
        {
            var before = AsOneLine(previous);
            var after = AsOneLine(next);

            return before.Length > 0 && string.Equals(before, after, StringComparison.Ordinal);
        }

        private static string AsOneLine(NowPlayingTrack track)
        {
            var title = (track.Title ?? string.Empty).Trim();
            if (title.Length == 0)
                return string.Empty;

            var artist = (track.Artist ?? string.Empty).Trim();
            return Normalise(artist.Length == 0 ? title : artist + " - " + title);
        }

        private static bool Contradicts(string? before, string? after, Func<string, string, bool> differ)
        {
            if (string.IsNullOrWhiteSpace(before) || string.IsNullOrWhiteSpace(after))
                return false;

            return differ(before, after);
        }

        private static bool TextDiffers(string a, string b) =>
            !string.Equals(Normalise(a), Normalise(b), StringComparison.Ordinal);

        private static bool PathsDiffer(string a, string b) =>
            !string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

        private static string Normalise(string value)
        {
            var collapsed = string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return collapsed.ToLowerInvariant();
        }
    }
}
