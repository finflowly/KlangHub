using NAudio.Wave;
using System;
using System.IO;
using KlangHub.Platform.Audio;

namespace KlangHub.Streaming
{
    public class WavGenerator
    {
        private WaveFormat waveFormat = new WaveFormat(44100, 2);
        private WaveOut? player;

        public void PlaySilenceLoop(string deviceName, int sampleRate, int nrOfChannels)
        {
            waveFormat = new WaveFormat(sampleRate, nrOfChannels);
            Play(GenerateSilence(1), deviceName);
        }

        public void Stop()
        {
            var finished = player;
            player = null;
            if (finished == null)
                return;

            try
            {
                finished.Stop();
                finished.Dispose();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
        }

        private void Play(LoopStream stream, string deviceName)
        {
            if (stream == null)
                return;

            Stop();

            try
            {
                player = new WaveOut();
                if (!string.IsNullOrEmpty(deviceName))
                {
                    for (int i = -1; i < WaveOut.DeviceCount; i++)
                    {
                        var capabilities = WaveOut.GetCapabilities(i);
                        if (deviceName.StartsWith(capabilities.ProductName))
                            player.DeviceNumber = i;
                    }
                }
                player.Init(new WaveChannel32(stream, 0.0f, 0));
                player.Play();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
        }

        private LoopStream GenerateSilence(uint nrSeconds)
        {
            return CreateStream(GetSilence(nrSeconds));
        }

        public byte[] GetSilenceBytes(uint seconds)
        {
            var silence = GetSilence(seconds);
            var result = new byte[silence.AudioSamples.Length * sizeof(short)];
            Buffer.BlockCopy(silence.AudioSamples, 0, result, 0, result.Length);
            return result;
        }

        private WaveDataChunk GetSilence(uint nrSeconds)
        {
            var data = new WaveDataChunk();
            var numSamples = waveFormat.SampleRate * waveFormat.Channels * nrSeconds;
            data.AudioSamples = new short[numSamples];
            data.Length = (uint)(data.AudioSamples.Length * (waveFormat.BitsPerSample / 8));
            return data;
        }

        private LoopStream GenerateSineWave(uint nrSeconds)
        {
            var data = new WaveDataChunk();
            var numSamples = waveFormat.SampleRate * waveFormat.Channels * nrSeconds;
            data.AudioSamples = new short[numSamples];
            var amplitude = 32760;
            var freq = 440.0f;

            double t = (Math.PI * 2 * freq) / (waveFormat.SampleRate * waveFormat.Channels);

            for (uint i = 0; i < numSamples - waveFormat.Channels; i++)
            {
                for (int channel = 0; channel < waveFormat.Channels; channel++)
                {
                    data.AudioSamples[i + channel] = Convert.ToInt16(amplitude * Math.Sin(t * i));
                }
            }
            data.Length = (uint)(data.AudioSamples.Length * (waveFormat.BitsPerSample / 8));

            return CreateStream(data);
        }

        private LoopStream CreateStream(WaveDataChunk data)
        {
            if (data == null)
                return null!;

            var stream = new MemoryStream();
            var writer = new BinaryWriter(stream);

            var header = new AudioHeader();
            writer.Write(header.GetRiffHeader(waveFormat.ToAudioFormat(), data.Length));

            foreach (short dataPoint in data.AudioSamples)
            {
                writer.Write(dataPoint);
            }

            writer.Seek(4, SeekOrigin.Begin);
            var streamsize = (uint)writer.BaseStream.Length;
            writer.Write(streamsize - 8);
            writer.Flush();
            stream.Position = 0;

            return new LoopStream(stream, waveFormat);
        }

        public void Dispose()
        {
            Stop();
        }
    }

    public class LoopStream : WaveStream
    {
        readonly MemoryStream memoryStream;
        readonly WaveFormat format;

        public LoopStream(MemoryStream source, WaveFormat formatIn)
        {
            memoryStream = source;
            format = formatIn;
        }

        public override WaveFormat WaveFormat
        {
            get { return format; }
        }

        public override long Length
        {
            get { return long.MaxValue / 32; }
        }

        public override long Position
        {
            get
            {
                return memoryStream.Position;
            }
            set
            {
                memoryStream.Position = value;
            }
        }

        public override bool HasData(int count)
        {
            return true;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = 0;
            while (read < count)
            {
                var required = count - read;
                var readThisTime = memoryStream.Read(buffer, offset + read, required);
                if (readThisTime < required)
                {
                    memoryStream.Position = 0;
                }

                if (memoryStream.Position >= memoryStream.Length)
                {
                    memoryStream.Position = 0;
                }
                read += readThisTime;
            }
            return read;
        }

        protected override void Dispose(bool disposing)
        {
            memoryStream.Dispose();
            base.Dispose(disposing);
        }
    }

    public class WaveDataChunk
    {
        public uint Length;
        public short[] AudioSamples;

        public WaveDataChunk()
        {
            AudioSamples = new short[0];
            Length = 0;
        }
    }

}
