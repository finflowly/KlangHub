using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Core.Audio;
using KlangHub.Look;
using KlangHub.UserControls;
using Xunit;

namespace KlangHub.Tests.Ui
{
    public class LookTests
    {
        public static TheoryData<string> Cultures() => new(MainForm.SupportedCultures);

        private static string Text(string key, string culture)
            => Properties.Strings.ResourceManager.GetString(key, CultureInfo.GetCultureInfo(culture)) ?? string.Empty;

        [Theory]
        [MemberData(nameof(Cultures))]
        public void Section_names_are_written_like_words_and_not_shouted(string culture)
        {
            foreach (var key in new[]
            {
                "Section_Sound_Text", "Section_Tv_Text", "Section_Control_Text", "Label_RecordingDevice_Text", "Source_Auto_Text",
                "Keys_Title_Text", "Popup_SpeakerOptions_Text",
            })
            {
                var text = Text(key, culture);
                Assert.NotEmpty(text);
                Assert.NotEqual(text.ToUpperInvariant(), text);
                Assert.True(char.IsUpper(text[0]), text);
            }
        }

        [Theory]
        [MemberData(nameof(Cultures))]
        public void The_stage_says_how_many_of_how_many_are_playing(string culture)
        {
            var text = string.Format(Text("Stage_PlayingOn_Text", culture), 37, 52);

            Assert.Contains("37", text);
            Assert.Contains("52", text);
            if (culture != "en")
                Assert.NotEqual(Text("Stage_PlayingOn_Text", "en"), Text("Stage_PlayingOn_Text", culture));
        }

        [Theory]
        [InlineData(16, new byte[] { 0x00, 0x40, 0x00, 0x00 }, 0.5f)]
        [InlineData(16, new byte[] { 0x00, 0x80 }, 1f)]
        [InlineData(24, new byte[] { 0xFF, 0x00, 0xC0 }, 0.5f)]
        [InlineData(32, new byte[] { 0xFF, 0xFF, 0x00, 0x20 }, 0.25f)]
        [InlineData(24, new byte[] { 0x01, 0x02 }, 0f)]
        [InlineData(8, new byte[] { 0x7F }, 0f)]
        public void The_peak_is_read_in_the_width_the_sound_arrives_in(int bits, byte[] pcm, float expected)
            => Assert.Equal(expected, AudioLevel.Peak(pcm, bits), 3);

        [Fact]
        public void Louder_is_never_drawn_lower()
        {
            Assert.Equal(0f, AudioLevel.ToHeight(0f));
            Assert.Equal(1f, AudioLevel.ToHeight(1f), 3);
            var heights = Enumerable.Range(1, 100).Select(i => AudioLevel.ToHeight(i / 100f)).ToArray();
            Assert.Equal(heights.OrderBy(h => h), heights);
        }

        [Fact]
        public void The_wave_keeps_the_loudest_moment_and_fades_when_the_sound_stops()
        {
            var wave = new AudioWave();
            wave.Feed(0.2f);
            wave.Feed(1f);
            wave.Feed(0.1f);
            wave.Advance();
            wave.Advance();
            wave.Advance();

            var latest = wave.Latest(4);
            Assert.Equal(0f, latest[0]);
            Assert.Equal(1f, latest[1], 3);
            Assert.True(latest[2] < latest[1] && latest[3] < latest[2] && latest[3] > 0f);
        }

        [Fact]
        public void Silence_that_is_heard_is_drawn_as_silence()
        {
            var wave = new AudioWave();
            wave.Feed(1f);
            wave.Advance();
            wave.Feed(0f);
            wave.Advance();

            Assert.Equal(0f, wave.Latest(1)[0]);
        }

        [Theory]
        [InlineData("Wohnzimmer", "TCL C735 TV", false, Glyph.Television)]
        [InlineData("SHIELD", null, false, Glyph.Television)]
        [InlineData("Samsung HW-Q995GD", null, false, Glyph.Soundbar)]
        [InlineData("Enchant 1300", "Enchant 1300", false, Glyph.Speaker)]
        [InlineData("Marcel TVs neighbour", "Nest Audio", false, Glyph.Speaker)]
        [InlineData("Fernseher und Küche", null, true, Glyph.Group)]
        public void A_device_gets_the_picture_of_what_it_is(string name, string? model, bool group, Glyph expected)
            => Assert.Equal(expected, DeviceLook.Of(name, model, group));

        [Theory]
        [InlineData(200)]
        [InlineData(640)]
        [InlineData(1045)]
        [InlineData(1900)]
        [InlineData(3700)]
        public void Cards_never_run_past_the_edge(int available)
        {
            var (columns, width) = MainForm.GridFor(available, 14, 300, 440);

            Assert.InRange(columns * (width + 14), 1, available);
            Assert.InRange(width, 1, 440);
        }

        [Theory]
        [InlineData("18:57:21.321 ERR ex Device.Load", "Ember")]
        [InlineData("18:57:21.321 WRN Disconnected", "Amber")]
        public void A_bad_line_stands_out_in_the_log(string line, string expected)
            => Assert.Equal(expected == "Ember" ? Theme.Ember : Theme.Amber, LogConsole.ColorOf(line));

        [Fact]
        public void A_short_line_does_not_break_the_log()
            => Assert.Equal(Theme.Ivory, LogConsole.ColorOf("x"));

        [Fact]
        public void The_phone_code_does_not_count_as_seen_when_it_is_scrolled_away()
        {
            var seen = new System.Collections.Generic.List<bool>();
            var thread = new System.Threading.Thread(() =>
            {
                using var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ClientSize = new Size(300, 300) };
                var page = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
                var code = new Label { Bounds = new Rectangle(0, 900, 100, 20), Text = "1234" };
                page.Controls.Add(code);
                window.Controls.Add(page);
                window.Show();
                seen.Add(KlangHub.Comfort.ComfortPanel.CodeCanBeSeen(code));
                page.AutoScrollPosition = new Point(0, 900);
                seen.Add(KlangHub.Comfort.ComfortPanel.CodeCanBeSeen(code));
            });
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
            thread.Join();

            Assert.Equal(new[] { false, true }, seen);
        }

        [Fact]
        public void The_phone_code_does_not_count_as_seen_in_a_hidden_or_minimized_window()
        {
            var seen = new System.Collections.Generic.List<bool>();
            var thread = new System.Threading.Thread(() =>
            {
                using var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
                var panel = new Panel();
                seen.Add(KlangHub.Comfort.ComfortPanel.CodeCanBeSeen(panel));
                window.Controls.Add(panel);
                window.Show();
                seen.Add(KlangHub.Comfort.ComfortPanel.CodeCanBeSeen(panel));
                window.WindowState = FormWindowState.Minimized;
                seen.Add(KlangHub.Comfort.ComfortPanel.CodeCanBeSeen(panel));
                window.WindowState = FormWindowState.Normal;
                window.Hide();
                seen.Add(KlangHub.Comfort.ComfortPanel.CodeCanBeSeen(panel));
            });
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Equal(new[] { false, true, false, false }, seen);
        }

        [Fact]
        public void The_rail_skips_a_page_that_is_not_shown_and_leaves_it_when_it_goes()
        {
            using var host = new Panel();
            using Panel rooms = new(), settings = new(), log = new();
            using var rail = new NavRail();
            rail.AddPage(rooms, "Rooms", Glyph.Rooms);
            rail.AddPage(settings, "Settings", Glyph.Settings);
            rail.AddPage(log, "Log", Glyph.Log);
            host.Controls.AddRange(new Control[] { rooms, settings, log, rail });

            rail.SetShown(log, false);
            Assert.True(rail.Step(-1));
            Assert.Same(settings, rail.SelectedPage);

            rail.SetShown(log, true);
            rail.Select(log);
            Assert.Same(log, rail.SelectedPage);
            rail.SetShown(log, false);
            Assert.Same(rooms, rail.SelectedPage);
        }

        [Theory]
        [InlineData(4096, 4096, true)]
        [InlineData(4097, 4096, false)]
        public void A_small_file_that_unpacks_to_a_huge_picture_is_refused(int width, int height, bool shown)
        {
            using var picture = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format1bppIndexed);
            using var stream = new System.IO.MemoryStream();
            picture.Save(stream, System.Drawing.Imaging.ImageFormat.Png);

            using var cover = NowPlayingStage.Shrink(stream.ToArray());
            Assert.Equal(shown, cover != null);
        }

        [Fact]
        public void A_picture_that_is_not_a_picture_leaves_the_rings()
        {
            using var stage = new NowPlayingStage();
            stage.SetSummary("Playing on 1 of 2 devices", "2 devices", "FLAC 24-bit", "lossless", true);
            stage.SetTrack(" Teardrop ", null, new byte[] { 1, 2, 3 });
            Assert.Equal("Teardrop", stage.Title);

            stage.SetSummary("Devices on your network", "2 devices", "FLAC 24-bit", "lossless", false);
            Assert.Equal("Devices on your network", stage.Title);
        }
    }
}
