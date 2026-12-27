using System;
using System.Collections.Generic;
using System.Linq;
using KlangHub.Core.Streaming;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace KlangHub.Platform.Audio
{
    public sealed class PcRoomPlayer : IDisposable
    {
        private const int LatencyMs = 60;

        private sealed class Source : IWaveProvider
        {
            private readonly PcRoomReader reader;

            public Source(PcRoomReader readerIn, AudioFormat format)
            {
                reader = readerIn;
                WaveFormat = new WaveFormat(format.SampleRate, format.BitsPerSample, format.Channels);
            }

            public WaveFormat WaveFormat { get; }

            public int Read(Span<byte> buffer)
            {
                reader.Read(buffer, LatencyMs / 1000.0);
                return buffer.Length;
            }
        }

        private readonly WasapiPlayer player;

        public PcRoomPlayer(string deviceId, PcRoomReader reader, AudioFormat format)
        {
            using var enumerator = new MMDeviceEnumerator();
            var device = enumerator.GetDevice(deviceId);
            player = new WasapiPlayerBuilder().WithDevice(device).WithLatency(LatencyMs).Build();
            player.Init(new Source(reader, format));
            player.Play();
        }

        public bool Playing => player.PlaybackState == NAudio.Wave.PlaybackState.Playing;

        public static IReadOnlyList<(string Id, string Name)> Outputs()
        {
            using var enumerator = new MMDeviceEnumerator();
            return enumerator.EnumerateAudioEndPoints(DataFlow.Render, NAudio.CoreAudioApi.DeviceState.Active)
                .Select(d => (d.ID, d.FriendlyName)).ToList();
        }

        public void Dispose() => player.Dispose();
    }
}
