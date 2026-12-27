using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace KlangHub.Core.NowPlaying
{
    public static class FileNameGuess
    {
        private const string Separator = " - ";

        private static readonly Regex LeadingTrackNumber = new(@"^\d{1,3}\s*[-._]?\s+", RegexOptions.Compiled);

        public static NowPlayingTrack Parse(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return new NowPlayingTrack();

            var fileName = NameWithoutExtension(path);
            var folder = FolderName(path);

            string? title = null, artist = null, album = null;

            if (fileName != null)
            {
                var readable = Readable(fileName);
                var separator = readable.IndexOf(Separator, StringComparison.Ordinal);
                if (separator > 0)
                {
                    artist = Meaningful(StripTrackNumber(readable[..separator]));
                    title = Meaningful(readable[(separator + Separator.Length)..]);
                }
                else
                {
                    title = Meaningful(StripTrackNumber(readable));
                }
            }

            if (folder != null)
            {
                var readable = Readable(folder);
                var separator = readable.IndexOf(Separator, StringComparison.Ordinal);
                if (separator > 0)
                {
                    artist ??= Meaningful(readable[..separator]);
                    album = Meaningful(readable[(separator + Separator.Length)..]);
                }
            }

            return new NowPlayingTrack { Title = title, Artist = artist, Album = album, FilePath = path.Trim() };
        }

        private static string? NameWithoutExtension(string path)
        {
            var name = LastSegment(path);
            if (name == null)
                return null;

            var dot = name.LastIndexOf('.');
            return dot > 0 ? name[..dot] : name;
        }

        private static string? FolderName(string path)
        {
            var trimmed = path.Trim().TrimEnd('\\', '/');
            var lastSeparator = trimmed.LastIndexOfAny(new[] { '\\', '/' });
            return lastSeparator <= 0 ? null : LastSegment(trimmed[..lastSeparator]);
        }

        private static string? LastSegment(string path)
        {
            var trimmed = path.Trim().TrimEnd('\\', '/');
            if (trimmed.Length == 0)
                return null;

            var lastSeparator = trimmed.LastIndexOfAny(new[] { '\\', '/' });
            var segment = lastSeparator < 0 ? trimmed : trimmed[(lastSeparator + 1)..];
            return segment.Length == 0 ? null : segment;
        }

        private static string Readable(string value) =>
            string.Join(' ', value.Replace('_', ' ').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        private static string StripTrackNumber(string value) => LeadingTrackNumber.Replace(value.Trim(), string.Empty);

        private static string? Meaningful(string? value)
        {
            var trimmed = value?.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed.All(char.IsDigit))
                return null;

            return trimmed;
        }
    }
}
