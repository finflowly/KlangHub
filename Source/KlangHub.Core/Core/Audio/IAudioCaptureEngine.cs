using System;
using System.Collections.Generic;

namespace KlangHub.Core.Audio
{
    public sealed class AudioDeviceListEventArgs : EventArgs
    {
        public IReadOnlyList<AudioCaptureDevice> Devices { get; }
        public AudioCaptureDevice DefaultDevice { get; }

        public AudioDeviceListEventArgs(IReadOnlyList<AudioCaptureDevice> devices, AudioCaptureDevice defaultDevice)
        {
            Devices = devices;
            DefaultDevice = defaultDevice;
        }
    }

    public interface IAudioCaptureEngine : IDisposable
    {
        event EventHandler<AudioFrame> DataAvailable;

        event EventHandler<byte[]> LevelSampled;

        event EventHandler<AudioDeviceListEventArgs> DevicesChanged;

        event EventHandler<IReadOnlyList<OutputLevel>> OutputsMeasured;

        bool WatchOutputsClosely { get; set; }

        IReadOnlyList<AudioCaptureDevice> GetDevices();

        AudioCaptureDevice GetDefaultDevice();

        void Start(AudioCaptureSettings settings);

        bool Apply(AudioCaptureSettings settings);

        void Stop();

        void Restart();
    }
}
