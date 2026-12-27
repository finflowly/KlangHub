using System;
using System.IO;
using KlangHub.Classes;
using KlangHub.Core.Models;
using KlangHub.Core.Streaming;
using KlangHub.UserControls;
using Xunit;

namespace KlangHub.Tests.Ui
{
    [Collection("SpeakerPrefs")]
    public sealed class SpeakerRoomSettingsTests : IDisposable
    {
        private readonly string file = Path.GetTempFileName();

        public SpeakerRoomSettingsTests()
        {
            File.Delete(file);
            SpeakerPrefs.UseFile(file);
        }

        public void Dispose()
        {
            SpeakerPrefs.UseFile(null);
            File.Delete(file);
        }

        [Fact]
        public void Format_and_delay_of_a_room_survive_a_restart()
        {
            SpeakerPrefs.SetFormat("a", SupportedStreamFormat.Mp3_320);
            SpeakerPrefs.SetDelayMs("a", 120);

            SpeakerPrefs.UseFile(file);

            Assert.Equal(SupportedStreamFormat.Mp3_320, SpeakerPrefs.GetFormat("a"));
            Assert.Equal(120, SpeakerPrefs.GetDelayMs("a"));
            Assert.Null(SpeakerPrefs.GetFormat("b"));
        }

        [Fact]
        public void Only_a_real_change_is_announced()
        {
            var told = 0;
            void Count(string id) => told++;
            SpeakerPrefs.FormatChanged += Count;
            SpeakerPrefs.SetFormat("a", null);
            SpeakerPrefs.SetFormat("a", SupportedStreamFormat.Flac);
            SpeakerPrefs.SetFormat("a", SupportedStreamFormat.Flac);
            SpeakerPrefs.FormatChanged -= Count;

            Assert.Equal(1, told);
        }

        [Fact]
        public void The_popup_shows_what_is_stored_and_returns_what_was_chosen()
        {
            using var shared = new SpeakerOptionsPopup("Speaker", 80, null);
            using var own = new SpeakerOptionsPopup("Speaker", 80, null, SupportedStreamFormat.Mp3_128, 45);

            Assert.Null(shared.StreamFormat);
            Assert.Equal(SupportedStreamFormat.Mp3_128, own.StreamFormat);
            Assert.Equal(45, own.DelayMs);
            own.SetDelay(5000);
            Assert.Equal(SpeakerOptionsPopup.DelayRangeMs, own.DelayMs);
        }

        [Fact]
        public void Dropouts_read_as_a_rate()
        {
            var fact = DropoutFact.For(new DropoutSummary(3, TimeSpan.FromHours(2), 1.5));

            Assert.Contains("3", fact.Value);
            Assert.Contains(1.5.ToString("0.0"), fact.Value);
        }
    }
}
