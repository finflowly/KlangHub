using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CUETools.Codecs;
using CUETools.Codecs.FLAKE;
using KlangHub.Core.Audio;
using KlangHub.Core.Diagnostics;
using KlangHub.Platform.Audio;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class FlacEncoderTests
    {
        private static readonly byte[] FlacMagic = { 0x66, 0x4C, 0x61, 0x43 };

        private static byte[] Pcm16(int channels, int frames, Func<int, short> gen)
        {
            var bytes = new byte[frames * channels * 2];
            int p = 0;
            for (int i = 0; i < frames; i++)
            {
                short s = gen(i);
                for (int c = 0; c < channels; c++)
                {
                    bytes[p++] = (byte)(s & 0xFF);
                    bytes[p++] = (byte)((s >> 8) & 0xFF);
                }
            }
            return bytes;
        }

        private static byte[] Pcm24(int channels, int frames, Func<int, int> gen)
        {
            var bytes = new byte[frames * channels * 3];
            int p = 0;
            for (int i = 0; i < frames; i++)
            {
                int s = gen(i) & 0xFFFFFF;
                for (int c = 0; c < channels; c++)
                {
                    bytes[p++] = (byte)(s & 0xFF);
                    bytes[p++] = (byte)((s >> 8) & 0xFF);
                    bytes[p++] = (byte)((s >> 16) & 0xFF);
                }
            }
            return bytes;
        }

        [Fact]
        public void Encode_emits_a_flac_stream_starting_with_the_fLaC_magic()
        {
            var logger = Substitute.For<ILogger>();
            var enc = new FlacEncoder(new AudioFormat(44100, 16, 2), logger, compressionLevel: 5);

            enc.Encode(Pcm16(2, 22050, i => (short)(i % 2000 - 1000)));
            enc.Dispose();

            var outBytes = enc.Read();

            Assert.True(outBytes.Length >= 4, "expected FLAC output bytes");
            Assert.Equal(FlacMagic, outBytes.Take(4).ToArray());
        }

        [Fact]
        public void Encode_of_silence_compresses_far_below_raw_pcm()
        {
            var logger = Substitute.For<ILogger>();
            var enc = new FlacEncoder(new AudioFormat(48000, 16, 2), logger);

            var pcm = new byte[48000 * 2 * 2];
            enc.Encode(pcm);
            enc.Dispose();

            var flac = enc.Read();

            Assert.Equal(FlacMagic, flac.Take(4).ToArray());
            Assert.True(flac.Length > 0 && flac.Length < pcm.Length / 4,
                $"expected real FLAC compression, got {flac.Length} bytes from {pcm.Length} PCM bytes");
        }

        [Fact]
        public void Encoded_flac_decodes_losslessly_back_to_the_original_pcm()
        {
            var logger = Substitute.For<ILogger>();
            var format = new AudioFormat(44100, 16, 2);
            const int frames = 44100;

            var pcm = Pcm16(2, frames, i => (short)(((i * 7) % 4000) - 2000));

            byte[] flac;
            using (var enc = new FlacEncoder(format, logger, compressionLevel: 5))
            {
                enc.Encode(pcm);
                enc.Dispose();
                flac = enc.Read();
            }

            flac[22] = (byte)((frames >> 24) & 0xFF);
            flac[23] = (byte)((frames >> 16) & 0xFF);
            flac[24] = (byte)((frames >> 8) & 0xFF);
            flac[25] = (byte)(frames & 0xFF);

            var decoded = new List<byte>(pcm.Length);
            using (var ms = new MemoryStream(flac))
            {
                var reader = new FlakeReader(null, ms);
                var buff = new AudioBuffer(new AudioPCMConfig(16, 2, 44100), 0x10000);
                while (reader.Read(buff, -1) > 0)
                    decoded.AddRange(buff.Bytes.Take(buff.ByteLength));
            }

            Assert.Equal(pcm.Length, decoded.Count);
            Assert.Equal(pcm, decoded.ToArray());
        }

        [Fact]
        public void Encoded_24bit_flac_decodes_losslessly_back_to_the_original_pcm()
        {
            var logger = Substitute.For<ILogger>();
            var format = new AudioFormat(48000, 24, 2);
            const int frames = 48000;

            var pcm = Pcm24(2, frames, i => ((i * 131) % 1600000) - 800000);

            byte[] flac;
            using (var enc = new FlacEncoder(format, logger, compressionLevel: 5))
            {
                enc.Encode(pcm);
                enc.Dispose();
                flac = enc.Read();
            }

            flac[22] = (byte)((frames >> 24) & 0xFF);
            flac[23] = (byte)((frames >> 16) & 0xFF);
            flac[24] = (byte)((frames >> 8) & 0xFF);
            flac[25] = (byte)(frames & 0xFF);

            var decoded = new List<byte>(pcm.Length);
            using (var ms = new MemoryStream(flac))
            {
                var reader = new FlakeReader(null, ms);
                var buff = new AudioBuffer(new AudioPCMConfig(24, 2, 48000), 0x10000);
                while (reader.Read(buff, -1) > 0)
                    decoded.AddRange(buff.Bytes.Take(buff.ByteLength));
            }

            Assert.Equal(pcm.Length, decoded.Count);
            Assert.Equal(pcm, decoded.ToArray());
        }
    }
}
