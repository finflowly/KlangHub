using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using KlangHub.Core.Audio;
using KlangHub.Core.Diagnostics;
using KlangHub.Core.Models;
using KlangHub.Platform.Audio;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class LoopbackCaptureEngineLockTests
    {
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);
        private static readonly AudioCaptureSettings Settings = new(null!, SupportedStreamFormat.Wav, false);
        private static readonly AudioCaptureDevice Headphones = new("a", "Headphones", AudioFlow.Render, 48000, 2);

        private static LoopbackCaptureEngine NewEngine(AudioCaptureDevice? standard) => new(Substitute.For<ILogger>())
        {
            CaptureStarter = () => true,
            DeviceLister = () => new List<AudioCaptureDevice> { Headphones },
            DefaultFinder = () => standard
        };

        [Fact]
        public void The_window_may_change_the_capture_while_it_is_told_about_the_devices()
        {
            using var engine = NewEngine(Headphones);
            var free = false;
            engine.DevicesChanged += (_, _) => free = Task.Run(() => engine.Apply(Settings)).Wait(Patience);

            engine.Start(Settings);

            Assert.True(free, "the capture engine stayed locked while the window was being told about the devices");
        }

        [Fact]
        public void The_same_holds_for_a_restart()
        {
            using var engine = NewEngine(Headphones);
            engine.Start(Settings);
            var free = false;
            engine.DevicesChanged += (_, _) => free = Task.Run(() => engine.Apply(Settings)).Wait(Patience);

            engine.Restart();

            Assert.True(free, "the capture engine stayed locked during a restart");
        }

        [Fact]
        public void Without_a_default_device_the_first_one_stands_in()
        {
            using var engine = NewEngine(null);
            AudioCaptureDevice? announced = null;
            engine.DevicesChanged += (_, args) => announced = args.DefaultDevice;

            engine.Start(Settings);

            Assert.Same(Headphones, announced);
        }

        [Fact]
        public void A_window_that_fails_to_listen_does_not_keep_the_capture_from_starting()
        {
            using var engine = NewEngine(Headphones);
            var started = false;
            engine.CaptureStarter = () => started = true;
            engine.DevicesChanged += (_, _) => throw new InvalidOperationException();

            engine.Start(Settings);

            Assert.True(started);
        }

        [Fact]
        public void One_failing_listener_does_not_end_the_audio_loop()
        {
            using var engine = NewEngine(Headphones);
            engine.LevelSampled += (_, _) => throw new InvalidOperationException();

            Assert.Null(Record.Exception(() => engine.Deliver(new byte[4])));
        }
    }
}
