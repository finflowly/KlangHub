using System;

namespace KlangHub.Core.NowPlaying
{
    public sealed class SmtcReading
    {
        public string? Title { get; init; }

        public string? Artist { get; init; }

        public string? AlbumTitle { get; init; }

        public string? AlbumArtist { get; init; }

        public TimeSpan? Duration { get; init; }

        public NowPlayingTrack ToTrack()
        {
            var title = Trimmed(Title);
            var artist = Trimmed(Artist) ?? Trimmed(AlbumArtist);

            if (title != null && LooksLikeAFileName(title))
            {
                var guessed = FileNameGuess.Parse(title);
                title = guessed.Title ?? title;
                artist ??= guessed.Artist;
            }

            if (artist == null && title != null)
            {
                var split = NowPlayingText.Parse(title);
                if (split.Artist != null)
                {
                    artist = split.Artist;
                    title = split.Title;
                }
            }

            return new NowPlayingTrack
            {
                Title = title,
                Artist = artist,
                Album = Trimmed(AlbumTitle),
                Duration = Duration > TimeSpan.Zero ? Duration : null
            };
        }

        private static bool LooksLikeAFileName(string value)
        {
            var dot = value.LastIndexOf('.');
            if (dot <= 0 || dot == value.Length - 1)
                return false;

            var extension = value[(dot + 1)..].ToLowerInvariant();
            return extension is "mp3" or "flac" or "m4a" or "aac" or "ogg" or "opus" or "wav" or "wma" or "aiff" or "ape";
        }

        private static string? Trimmed(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
