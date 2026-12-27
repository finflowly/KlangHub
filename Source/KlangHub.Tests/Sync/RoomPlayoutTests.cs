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
using KlangHub.Core.Streaming;
using KlangHub.Platform.Audio;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Sync
{
    public class RoomPlayoutTests
    {
        private static readonly AudioFormat Format = new(1000, 24, 2);

        private sealed class Speaker
        {
            public IDevice Device { get; } = Substitute.For<IDevice>();
            public MemoryStream Received { get; } = new();
            public int Frames => (int)(Received.Length / 6);
            public DeviceState State { get; set; } = DeviceState.Playing;
            public bool HasStream { get; set; } = true;

            public Speaker(string id)
            {
                Device.GetDeviceId().Returns(id);
                Device.GetHost().Returns(id);
                Device.GetDeviceState().Returns(_ => State);
                Device.HasStream.Returns(_ => HasStream);
                Device.When(d => d.OnRecordingDataAvailable(Arg.Any<byte[]>(), Arg.Any<AudioFormat>(), Arg.Any<int>(), Arg.Any<SupportedStreamFormat>()))
                    .Do(c => Received.Write(c.Arg<byte[]>()));
            }

            public int FrameAt(int index)
            {
                var bytes = Received.ToArray();
                return bytes[index * 6] | bytes[index * 6 + 1] << 8 | bytes[index * 6 + 2] << 16;
            }
        }

        private sealed class Rig
        {
            public double Now = 1000;
            public int Written;
            public Dictionary<string, double> Trims { get; } = new();
            public Dictionary<string, double> StartDelays { get; } = new();
            public RoomPlayout Playout { get; }

            public Rig()
            {
                Playout = new RoomPlayout(Substitute.For<ILogger>(), () => Now)
                {
                    StartupSeconds = 12,
                    TrimSeconds = id => Trims.GetValueOrDefault(id),
                    StartDelay = id => StartDelays.TryGetValue(id, out var d) ? d : null,
                    RememberStartDelay = (id, d) => StartDelays[id] = d,
                };
            }

            public void Capture(double seconds)
            {
                for (var left = (int)Math.Round(seconds * 1000); left > 0; left -= 100)
                {
                    var frames = Math.Min(100, left);
                    var pcm = new byte[frames * 6];
                    for (var i = 0; i < frames; i++)
                    {
                        var number = Written + i;
                        for (var c = 0; c < 2; c++)
                        {
                            pcm[i * 6 + c * 3] = (byte)number;
                            pcm[i * 6 + c * 3 + 1] = (byte)(number >> 8);
                            pcm[i * 6 + c * 3 + 2] = (byte)(number >> 16);
                        }
                    }

                    Written += frames;
                    Now += frames / 1000.0;
                    Playout.Write(new AudioFrame(pcm, 1000, 24, 2), 1000);
                }
            }

            public void Measure(Speaker speaker, double startedPlayingAt, int times = 6)
            {
                for (var i = 0; i < times; i++)
                    Playout.Report(speaker.Device, PlaybackPhase.Playing, Now - startedPlayingAt - (times - 1 - i) * 2, Now - (times - 1 - i) * 2);
            }
        }

        [Fact]
        public void A_room_gets_the_cushion_first_and_then_the_live_music_without_a_seam()
        {
            var rig = new Rig();
            rig.Capture(20);
            var speaker = new Speaker("a");

            rig.Playout.Join(speaker.Device, SupportedStreamFormat.Wav_24bit);
            rig.Capture(3);

            Assert.InRange(speaker.Frames, 14_900, 15_100);
            var first = speaker.FrameAt(0);
            for (var i = 0; i < speaker.Frames; i += 97)
                Assert.Equal(first + i, speaker.FrameAt(i));
            Assert.Equal(rig.Written - 1, speaker.FrameAt(speaker.Frames - 1));
        }

        [Fact]
        public void Every_room_gets_its_own_encoder_in_its_own_format()
        {
            var rig = new Rig();
            var made = new List<(SupportedStreamFormat, AudioFormat)>();
            rig.Playout.EncoderFactory = (codec, format) =>
            {
                made.Add((codec, format));
                return Substitute.For<IAudioEncoder>();
            };
            rig.Capture(13);

            rig.Playout.Join(new Speaker("a").Device, SupportedStreamFormat.Flac_16bit);
            rig.Playout.Join(new Speaker("b").Device, SupportedStreamFormat.Flac);
            rig.Playout.Join(new Speaker("c").Device, SupportedStreamFormat.Mp3_320);

            Assert.Equal(new[]
            {
                (SupportedStreamFormat.Flac_16bit, new AudioFormat(1000, 16, 2)),
                (SupportedStreamFormat.Flac, new AudioFormat(1000, 24, 2)),
                (SupportedStreamFormat.Mp3_320, new AudioFormat(1000, 16, 2)),
            }, made);
        }

        [Fact]
        public void A_room_that_joins_later_starts_where_the_first_one_will_be()
        {
            var rig = new Rig();
            rig.Capture(20);
            var first = new Speaker("a");
            rig.Playout.Join(first.Device, SupportedStreamFormat.Wav_24bit);
            var firstStarted = rig.Now + 0.5;
            rig.Capture(20);
            rig.Measure(first, firstStarted);
            rig.StartDelays["b"] = 2;

            var second = new Speaker("b");
            rig.Playout.Join(second.Device, SupportedStreamFormat.Wav_24bit);

            var heardInTheFirstRoomThen = first.FrameAt(0) + (rig.Now + 2 - firstStarted) * 1000;
            Assert.InRange(second.FrameAt(0) - heardInTheFirstRoomThen, -5, 5);
        }

        [Fact]
        public void A_room_that_came_in_too_late_is_brought_into_step()
        {
            var rig = new Rig();
            rig.Capture(20);
            var a = new Speaker("a");
            var b = new Speaker("b");
            rig.Playout.Join(a.Device, SupportedStreamFormat.Wav_24bit);
            rig.Playout.Join(b.Device, SupportedStreamFormat.Wav_24bit);
            var joined = rig.Now;
            rig.Capture(14);
            rig.Measure(a, joined + 1);
            rig.Measure(b, joined + 2.5);

            rig.Playout.Tick();
            rig.Capture(5);

            Assert.Equal(a.Frames - 1500, b.Frames);
            Assert.Equal(0, rig.Playout.StatusOf(b.Device)!.Value, 2);
        }

        [Fact]
        public void A_delay_the_user_sets_moves_only_that_room()
        {
            var rig = new Rig();
            rig.Capture(20);
            var a = new Speaker("a");
            rig.Playout.Join(a.Device, SupportedStreamFormat.Wav_24bit);
            rig.Capture(1);
            var before = a.Frames;

            rig.Trims["a"] = 0.25;
            rig.Playout.TrimChanged("a");
            rig.Capture(1);

            Assert.Equal(before + 1250, a.Frames);
        }

        [Fact]
        public void A_paused_room_is_not_fed_and_goes_on_live()
        {
            var rig = new Rig();
            rig.Capture(20);
            var a = new Speaker("a");
            rig.Playout.Join(a.Device, SupportedStreamFormat.Wav_24bit);
            var before = a.Frames;

            a.State = DeviceState.Paused;
            rig.Capture(5);
            Assert.Equal(before, a.Frames);

            a.State = DeviceState.Playing;
            rig.Capture(1);
            Assert.Equal(before + 1000, a.Frames);
            Assert.Equal(rig.Written - 1, a.FrameAt(a.Frames - 1));
        }

        [Fact]
        public void A_room_whose_connection_is_gone_is_forgotten()
        {
            var rig = new Rig();
            rig.Capture(20);
            var a = new Speaker("a");
            rig.Playout.Join(a.Device, SupportedStreamFormat.Wav_24bit);

            a.HasStream = false;
            rig.Capture(1);

            Assert.Equal(0, rig.Playout.RoomCount);
        }

        [Fact]
        public void When_the_capture_changes_its_format_the_room_is_reloaded_instead_of_fed_garbage()
        {
            var rig = new Rig();
            rig.Capture(20);
            var a = new Speaker("a");
            rig.Playout.Join(a.Device, SupportedStreamFormat.Wav_24bit);
            var before = a.Frames;

            rig.Playout.Write(new AudioFrame(new byte[400], 1000, 16, 2), 1000);

            Assert.Equal(before, a.Frames);
            a.Device.Received(1).ReloadMedia(Arg.Any<string>());
        }

        [Fact]
        public void The_time_a_speaker_needs_to_start_is_learned()
        {
            var rig = new Rig();
            rig.Capture(20);
            var a = new Speaker("a");
            rig.Playout.Join(a.Device, SupportedStreamFormat.Wav_24bit);
            var joined = rig.Now;
            rig.Capture(14);
            rig.Measure(a, joined + 1.7);

            rig.Playout.Tick();

            Assert.Equal(1.7, rig.StartDelays["a"], 2);
        }

        [Fact]
        public void The_tick_asks_a_new_room_for_its_position()
        {
            var rig = new Rig();
            rig.Capture(20);
            var a = new Speaker("a");
            rig.Playout.Join(a.Device, SupportedStreamFormat.Wav_24bit);

            rig.Playout.Tick();

            a.Device.Received(1).RequestPosition();
        }

        [Fact]
        public void The_last_seconds_before_sleep_fade_in_the_music_and_not_in_the_speaker()
        {
            var rig = new Rig();
            rig.Capture(20);
            var a = new Speaker("a");
            rig.Playout.Join(a.Device, SupportedStreamFormat.Wav_24bit);

            rig.Playout.FadeOut(2);
            rig.Capture(3);

            Assert.Equal(0, a.FrameAt(a.Frames - 1));
            a.Device.DidNotReceive().VolumeSet(Arg.Any<float>());
            rig.Playout.FullLevel();
            rig.Capture(0.1);
            Assert.Equal(rig.Written - 1, a.FrameAt(a.Frames - 1));
        }
    }
}
