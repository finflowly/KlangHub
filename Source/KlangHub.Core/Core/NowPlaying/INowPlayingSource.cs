using System;

namespace KlangHub.Core.NowPlaying
{
    public interface INowPlayingSource : IDisposable
    {
        MetadataSource Source { get; }

        event EventHandler<NowPlayingTrack>? Reported;

        void Start();
    }
}
