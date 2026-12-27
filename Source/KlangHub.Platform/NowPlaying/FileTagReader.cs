using System;
using System.IO;
using KlangHub.Core.NowPlaying;

namespace KlangHub.Platform.NowPlaying
{
    public static class FileTagReader
    {
        public static NowPlayingTrack Read(string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return new NowPlayingTrack();

            try
            {
                var track = new ATL.Track(path);

                if (track.Duration <= 0 && track.SampleRate <= 0)
                    return new NowPlayingTrack();

                return new NowPlayingTrack
                {
                    Title = Tagged(track.Title, path),
                    Artist = Blank(track.Artist),
                    Album = Blank(track.Album),
                    Duration = track.Duration > 0 ? TimeSpan.FromSeconds(track.Duration) : null,
                    Format = Blank(track.AudioFormat?.ShortName),
                    SampleRate = track.SampleRate > 0 ? (int)track.SampleRate : null,
                    BitDepth = track.BitDepth > 0 ? track.BitDepth : null,
                    FilePath = path
                };
            }
            catch (Exception)
            {
                return new NowPlayingTrack();
            }
        }

        private static string? Tagged(string? title, string path)
        {
            var trimmed = Blank(title);
            if (trimmed == null)
                return null;

            var fileName = Path.GetFileNameWithoutExtension(path);
            return string.Equals(trimmed, fileName, StringComparison.OrdinalIgnoreCase) ? null : trimmed;
        }

        private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
