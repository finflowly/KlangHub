using System;

namespace KlangHub.Core.NowPlaying
{
    public sealed class PathFollower
    {
        private readonly Func<string, NowPlayingTrack> read;
        private string? lastPath;

        public PathFollower(Func<string, NowPlayingTrack> readIn)
        {
            read = readIn;
        }

        public NowPlayingTrack? Follow(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            var trimmed = path.Trim();
            if (string.Equals(trimmed, lastPath, StringComparison.OrdinalIgnoreCase))
                return null;

            lastPath = trimmed;
            return read(trimmed);
        }

        public void Reset() => lastPath = null;
    }
}
