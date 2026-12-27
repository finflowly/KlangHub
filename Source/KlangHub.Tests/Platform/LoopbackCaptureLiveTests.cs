using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using KlangHub.Core.Audio;
using KlangHub.Core.Diagnostics;
using KlangHub.Core.Models;
using KlangHub.Platform.Audio;
using KlangHub.Streaming;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class LoopbackCaptureLiveTests
    {
        [Theory]
        [InlineData(SupportedStreamFormat.Flac)]
        [InlineData(SupportedStreamFormat.Mp3_320)]
        [InlineData(SupportedStreamFormat.Wav_16bit)]
        public void This_computer_really_hands_over_its_own_sound(SupportedStreamFormat format)
        {
            Assert.SkipUnless(Environment.GetEnvironmentVariable("KLANGHUB_CAPTURE_LIVE") == "1",
                "Set KLANGHUB_CAPTURE_LIVE=1 to let this record what the computer is playing for two seconds.");

            var log = new ConcurrentQueue<string>();
            var logger = Substitute.For<ILogger>();
            logger.When(l => l.Log(Arg.Any<string>())).Do(c => log.Enqueue(c.Arg<string>()));
            logger.When(l => l.Log(Arg.Any<Exception>(), Arg.Any<string>())).Do(c => log.Enqueue("ex " + c.Arg<Exception>()));

            using var engine = new LoopbackCaptureEngine(logger);
            var standard = engine.GetDefaultDevice();
            var silence = new WavGenerator();
            long bytes = 0;
            engine.DataAvailable += (_, frame) => Interlocked.Add(ref bytes, frame.Data.Length);

            silence.PlaySilenceLoop(standard.Name, standard.SampleRate, standard.Channels);
            silence.PlaySilenceLoop(standard.Name, standard.SampleRate, standard.Channels);
            engine.Start(new AudioCaptureSettings(standard.Id, format, false));
            Thread.Sleep(1000);
            engine.Restart();
            Thread.Sleep(1000);
            silence.Dispose();

            Assert.True(!log.Any(l => l.StartsWith("ex ")), string.Join(Environment.NewLine, log));
            Assert.True(Interlocked.Read(ref bytes) > 100_000, $"{bytes} bytes{Environment.NewLine}{string.Join(Environment.NewLine, log)}");
        }

        [Fact]
        public void A_single_app_can_be_heard_alone()
        {
            Assert.SkipUnless(Environment.GetEnvironmentVariable("KLANGHUB_CAPTURE_LIVE") == "1",
                "Set KLANGHUB_CAPTURE_LIVE=1 to let this record one app for two seconds.");
            var log = new ConcurrentQueue<string>();
            var logger = Substitute.For<ILogger>();
            logger.When(l => l.Log(Arg.Any<string>())).Do(c => log.Enqueue(c.Arg<string>()));
            logger.When(l => l.Log(Arg.Any<Exception>(), Arg.Any<string>())).Do(c => log.Enqueue("ex " + c.Arg<Exception>()));
            var app = SoundingApps.Names(logger).FirstOrDefault();
            Assert.SkipWhen(app == null, "No app has opened a sound output right now.");

            using var engine = new LoopbackCaptureEngine(logger);
            long bytes = 0;
            engine.DataAvailable += (_, frame) => Interlocked.Add(ref bytes, frame.Data.Length);
            engine.Start(new AudioCaptureSettings(string.Empty, SupportedStreamFormat.Flac_16bit, false, app));
            Thread.Sleep(2000);

            Assert.True(!log.Any(l => l.StartsWith("ex ")), string.Join(Environment.NewLine, log));
            Assert.True(Interlocked.Read(ref bytes) > 100_000, $"{bytes} bytes{Environment.NewLine}{string.Join(Environment.NewLine, log)}");
        }

        [Fact]
        public void An_app_that_is_not_running_gives_silence_in_real_time_and_not_the_whole_computer()
        {
            using var engine = new LoopbackCaptureEngine(Substitute.For<ILogger>()) { AppFinder = _ => null };
            long bytes = 0;
            var loud = false;
            engine.DataAvailable += (_, frame) =>
            {
                Interlocked.Add(ref bytes, frame.Data.Length);
                loud |= frame.Data.Any(b => b != 0);
            };
            engine.Start(new AudioCaptureSettings(string.Empty, SupportedStreamFormat.Flac_16bit, false, "not-running"));
            Thread.Sleep(1000);
            engine.Stop();

            Assert.False(loud);
            Assert.InRange(Interlocked.Read(ref bytes), 48000 * 6 / 2, 48000 * 6 * 3 / 2);
        }
    }
}
