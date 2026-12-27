namespace KlangHub.Core.NowPlaying
{
    public sealed record NowPlayingTrack
    {
        public string? Title { get; init; }

        public string? Artist { get; init; }

        public string? Album { get; init; }

        public System.TimeSpan? Duration { get; init; }

        public string? FilePath { get; init; }

        public string? Format { get; init; }

        public int? SampleRate { get; init; }

        public int? BitDepth { get; init; }

        public byte[]? CoverBytes { get; init; }

        public bool IsEmpty =>
            string.IsNullOrWhiteSpace(Title) &&
            string.IsNullOrWhiteSpace(Artist) &&
            string.IsNullOrWhiteSpace(Album) &&
            string.IsNullOrWhiteSpace(FilePath) &&
            Duration == null;
    }
}
