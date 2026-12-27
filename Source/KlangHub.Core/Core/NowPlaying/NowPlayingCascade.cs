using System;

namespace KlangHub.Core.NowPlaying
{
    public readonly record struct CascadeResult(bool Changed, bool IsNewTrack);

    public sealed class NowPlayingCascade
    {
        private FieldValue<string> title;
        private FieldValue<string> artist;
        private FieldValue<string> album;
        private FieldValue<string> filePath;
        private FieldValue<string> format;
        private FieldValue<TimeSpan?> duration;
        private FieldValue<int?> sampleRate;
        private FieldValue<int?> bitDepth;

        public NowPlayingTrack Current { get; private set; } = new();

        public event EventHandler<NowPlayingTrack>? Changed;

        public CascadeResult Contribute(MetadataSource source, NowPlayingTrack contribution)
        {
            if (contribution == null || contribution.IsEmpty)
                return new CascadeResult(false, false);

            if (NowPlayingText.StationOf(contribution.Title) is { } station)
                contribution = contribution with { Title = station };

            var isNewTrack = DecideNewTrack(source, contribution);
            if (isNewTrack)
                Forget();

            Accept(ref title, source, contribution.Title);
            AcceptArtist(ref artist, source, contribution.Artist, title, contribution.Title);
            Accept(ref album, source, contribution.Album);
            Accept(ref filePath, source, contribution.FilePath);
            Accept(ref format, source, contribution.Format);
            AcceptValue(ref duration, source, contribution.Duration);
            AcceptValue(ref sampleRate, source, contribution.SampleRate);
            AcceptValue(ref bitDepth, source, contribution.BitDepth);

            var merged = new NowPlayingTrack
            {
                Title = title.Value,
                Artist = artist.Value,
                Album = album.Value,
                FilePath = filePath.Value,
                Format = format.Value,
                Duration = duration.Value,
                SampleRate = sampleRate.Value,
                BitDepth = bitDepth.Value
            };

            var changed = merged != Current;
            Current = merged;
            if (changed)
                Changed?.Invoke(this, merged);

            return new CascadeResult(changed, isNewTrack);
        }

        private bool DecideNewTrack(MetadataSource source, NowPlayingTrack contribution)
        {
            if (Current.IsEmpty)
                return true;

            if (source != MetadataSource.FileName)
                return TrackChange.IsNewTrack(Current, contribution);

            return TrackChange.IsNewTrack(
                new NowPlayingTrack { FilePath = filePath.Value },
                new NowPlayingTrack { FilePath = contribution.FilePath });
        }

        private void Forget()
        {
            title = default;
            artist = default;
            album = default;
            filePath = default;
            format = default;
            duration = default;
            sampleRate = default;
            bitDepth = default;
        }

        private static void AcceptArtist(ref FieldValue<string> field, MetadataSource source, string? value,
                                         FieldValue<string> heldTitle, string? offeredTitle)
        {
            if (source < heldTitle.Source &&
                field.Source == MetadataSource.None &&
                !string.IsNullOrWhiteSpace(offeredTitle) &&
                !string.Equals(offeredTitle.Trim(), (heldTitle.Value ?? string.Empty).Trim(),
                               StringComparison.OrdinalIgnoreCase))
                return;

            Accept(ref field, source, value);
        }

        private static void Accept(ref FieldValue<string> field, MetadataSource source, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;

            if (source >= field.Source)
                field = new FieldValue<string>(value.Trim(), source);
        }

        private static void AcceptValue<T>(ref FieldValue<T?> field, MetadataSource source, T? value)
            where T : struct
        {
            if (value == null)
                return;

            if (source >= field.Source)
                field = new FieldValue<T?>(value, source);
        }

        private readonly record struct FieldValue<T>(T? Value, MetadataSource Source);
    }
}
