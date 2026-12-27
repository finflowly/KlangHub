using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KlangHub.Application;
using KlangHub.Application.Orchestration;
using KlangHub.Communication;
using KlangHub.Core.Audio;
using KlangHub.Core.Diagnostics;
using KlangHub.Core.Models;
using KlangHub.Platform.Audio;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Orchestration
{
    public class ChromecastAudioSinkTests
    {
        private static (IDevice device, MemoryStream received) ASpeaker()
        {
            var received = new MemoryStream();
            var device = Substitute.For<IDevice>();
            device.GetDeviceId().Returns("a");
            device.HasStream.Returns(true);
            device.GetDeviceState().Returns(DeviceState.Playing);
            device.When(d => d.OnRecordingDataAvailable(Arg.Any<byte[]>(), Arg.Any<AudioFormat>(), Arg.Any<int>(), Arg.Any<SupportedStreamFormat>()))
                .Do(c => received.Write(c.Arg<byte[]>()));
            return (device, received);
        }

        private static ChromecastAudioSink ASink() => new(Substitute.For<IDevices>(), Substitute.For<ILogger>());

        private static byte[] Noise(int bytes)
        {
            var pcm = new byte[bytes];
            new System.Random(3).NextBytes(pcm);
            return pcm;
        }

        [Fact]
        public void Wav_format_forwards_the_pcm_data_byte_identical()
        {
            var sink = ASink();
            sink.Playout.StartupSeconds = 2;
            var pcm = Noise(44100 * 4 * 2);
            sink.Write(new AudioFrame(pcm, 44100, 16, 2));
            var (device, received) = ASpeaker();

            sink.Playout.Join(device, SupportedStreamFormat.Wav);

            Assert.True(received.ToArray().SequenceEqual(pcm));
        }

        [Fact]
        public void Mp3_format_output_is_byte_identical_to_a_reference_encoder()
        {
            var sink = ASink();
            sink.Playout.StartupSeconds = 2;
            var pcm = Noise(44100 * 4 * 2);
            sink.Write(new AudioFrame(pcm, 44100, 16, 2));
            var (device, received) = ASpeaker();

            sink.Playout.Join(device, SupportedStreamFormat.Mp3_320);

            using var reference = new Mp3Encoder(new AudioFormat(44100, 16, 2), SupportedStreamFormat.Mp3_320, Substitute.For<ILogger>());
            var expected = new List<byte>();
            for (var at = 0; at < pcm.Length; at += 44100 * 2)
            {
                reference.Encode(pcm.AsSpan(at, 44100 * 2).ToArray());
                expected.AddRange(reference.Read());
            }

            Assert.NotEmpty(expected);
            Assert.Equal(expected, received.ToArray());
        }

        [Fact]
        public void A_speaker_with_its_own_format_gets_it_and_the_others_the_general_one()
        {
            var sink = ASink();
            sink.SetStreamFormat(SupportedStreamFormat.Flac);
            var (stubborn, _) = ASpeaker();
            var (other, _) = ASpeaker();
            sink.FormatOverride = d => ReferenceEquals(d, stubborn) ? SupportedStreamFormat.Mp3_320 : null;

            Assert.Equal(SupportedStreamFormat.Mp3_320, sink.FormatFor(stubborn));
            Assert.Equal(SupportedStreamFormat.Flac, sink.FormatFor(other));
        }
    }
}
