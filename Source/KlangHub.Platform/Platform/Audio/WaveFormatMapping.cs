using NAudio.Wave;
using KlangHub.Core.Audio;

namespace KlangHub.Platform.Audio
{
    public static class WaveFormatMapping
    {
        public static WaveFormat ToWaveFormat(this AudioFormat format)
            => new WaveFormat(format.SampleRate, format.BitsPerSample, format.Channels);

        public static AudioFormat ToAudioFormat(this WaveFormat format)
            => new AudioFormat(format.SampleRate, format.BitsPerSample, format.Channels);
    }
}
