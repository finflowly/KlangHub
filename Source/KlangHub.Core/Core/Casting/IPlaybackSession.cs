using System;
using System.Threading.Tasks;

namespace KlangHub.Core.Casting
{
    public interface IPlaybackSession : IDisposable
    {
        CastDeviceDescriptor Device { get; }

        PlaybackState State { get; }

        string StatusText { get; }

        VolumeStatus Volume { get; }

        event EventHandler<PlaybackState> StateChanged;

        event EventHandler<VolumeStatus> VolumeChanged;

        Task Connect();

        Task Play();

        Task Pause();
        Task Stop();

        Task TogglePlayStop();

        Task SetVolume(float level);

        Task SetMuted(bool muted);

        Task RequestStatus();

        Task Disconnect();
    }
}
