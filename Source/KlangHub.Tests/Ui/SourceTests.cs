using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using KlangHub.Application;
using KlangHub.Application.Interfaces;
using KlangHub.Core.Audio;
using KlangHub.Core.Casting;
using KlangHub.Core.Diagnostics;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Ui
{
    public class SourceTests
    {
        private static readonly AudioCaptureDevice Desk = new("desk", "Desk", AudioFlow.Render, 48000, 2);
        private static readonly AudioCaptureDevice Tv = new("tv", "Tv", AudioFlow.Render, 48000, 2);

        private static void With(Action<MainForm, List<string>> check)
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var logic = Substitute.For<IApplicationLogic>();
                    logic.OnlyThisApp.Returns((string?)null);
                    logic.PcRoomOutput.Returns((string?)null);
                    var engine = Substitute.For<IAudioCaptureEngine>();
                    var used = new List<string>();
                    engine.When(e => e.Apply(Arg.Any<AudioCaptureSettings>())).Do(c => used.Add(c.Arg<AudioCaptureSettings>().DeviceId));
                    using var form = new MainForm(logic, Substitute.For<IDevices>(), engine, Substitute.For<ILogger>(), Substitute.For<ICastProvider>());
                    check(form, used);
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) throw new InvalidOperationException(failure.Message, failure);
        }

        private static void Hear(MainForm form, float desk, float tv)
        {
            var now = DateTime.UtcNow;
            for (var i = 0; i < 20; i++)
                form.FollowOutputs(new[]
                {
                    new OutputLevel("desk", "Desk", AudioFlow.Render, true, false, desk),
                    new OutputLevel("tv", "Tv", AudioFlow.Render, false, false, tv),
                }, now.AddSeconds(i * 0.5));
        }

        [Fact]
        public void A_first_start_follows_the_sound() => With((form, used) =>
        {
            form.SetSource(null, null);
            form.AddRecordingDevices(new() { Desk, Tv }, Desk);
            Hear(form, desk: 0, tv: 0.5f);

            Assert.Equal(new[] { "desk", "tv" }, used);
            Assert.True(form.GetFollowSound());
            Assert.Null(form.GetPinnedSource());
        });

        [Fact]
        public void An_output_chosen_in_an_earlier_version_stays_chosen() => With((form, used) =>
        {
            form.SetSource("tv", null);
            form.AddRecordingDevices(new() { Desk, Tv }, Desk);
            Hear(form, desk: 0.5f, tv: 0);

            Assert.Equal(new[] { "tv" }, used);
            Assert.False(form.GetFollowSound());
            Assert.Equal("tv", form.GetPinnedSource());
        });

        [Fact]
        public void An_earlier_version_that_used_the_windows_default_becomes_automatic() => With((form, used) =>
        {
            form.SetSource("desk", null);
            form.AddRecordingDevices(new() { Desk, Tv }, Desk);

            Assert.True(form.GetFollowSound());
            Assert.Single(used);
        });

        [Fact]
        public void A_chosen_output_that_is_unplugged_is_used_again_when_it_returns() => With((form, used) =>
        {
            form.SetSource("tv", false);
            form.AddRecordingDevices(new() { Desk, Tv }, Desk);
            form.AddRecordingDevices(new() { Desk }, Desk);
            Assert.Equal("tv", form.GetPinnedSource());
            form.AddRecordingDevices(new() { Desk, Tv }, Desk);

            Assert.Equal(new[] { "tv", "desk", "tv" }, used);
        });

        private static readonly AudioCaptureDevice Microphone = new("microphone", "Microphone", AudioFlow.Capture, 48000, 1);

        [Fact]
        public void A_microphone_is_never_sent_because_nothing_else_is_there() => With((form, used) =>
        {
            form.SetSource(null, true);
            form.AddRecordingDevices(new() { Desk, Microphone }, Desk);
            form.AddRecordingDevices(new() { Microphone }, Microphone);
            form.AddRecordingDevices(new() { Microphone }, Microphone);
            Assert.Equal(new[] { "desk", null }, used);

            form.AddRecordingDevices(new() { Microphone, Desk }, Desk);
            Assert.Equal(new[] { "desk", null, "desk" }, used);
        });

        [Fact]
        public void A_microphone_chosen_by_hand_is_used_and_left_when_automatic_is_chosen() => With((form, used) =>
        {
            form.SetSource("microphone", false);
            form.AddRecordingDevices(new() { Microphone, Desk }, Desk);
            form.SetSource(null, true);

            Assert.Equal(new[] { "microphone", "desk" }, used);
        });

        [Fact]
        public void Looking_at_the_outputs_again_does_not_interrupt_the_music() => With((form, used) =>
        {
            form.SetSource(null, true);
            for (var i = 0; i < 5; i++)
                form.AddRecordingDevices(new() { Desk, Tv }, Desk);

            Assert.Single(used);
        });
    }
}
