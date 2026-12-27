using System;
using KlangHub.Core.Diagnostics;
using Xunit;

namespace KlangHub.Tests.Core
{
    public class LogBookTests
    {
        private static readonly DateTime T = new(2026, 12, 27, 19, 29, 0, DateTimeKind.Local);
        private const string Playing =
            "in [192.0.2.4:8009] [Playing]: {\"type\":\"MEDIA_STATUS\",\"status\":[{\"playerState\":\"PLAYING\",\"currentTime\":16.1}],\"requestId\":9}";

        private readonly LogBook book = new();

        private string? Line(string message, double seconds = 0, bool details = true) => book.Line(message, T.AddSeconds(seconds), details);

        [Theory]
        [InlineData("in [192.0.2.4:8009] [Playing]: {\"type\":\"PING\"}")]
        [InlineData("out [192.0.2.4:8009] [Playing]: {\"type\":\"PONG\"}")]
        [InlineData("out [192.0.2.4:8009] [Playing]: {\"requestId\":9,\"type\":\"GET_STATUS\"}")]
        [InlineData("in [192.0.2.4:8009] [Playing]: {\"requestId\":0,\"type\":\"DEVICE_UPDATED\"}")]
        [InlineData("in [192.0.2.4:8009] [Playing]: {\"requestId\":0,\"type\":\"MULTIZONE_STATUS\"}")]
        public void Routine_is_left_out(string message) => Assert.Null(Line(message));

        [Fact]
        public void A_speaker_goes_by_its_name_once_that_is_known()
        {
            Assert.Contains("192.0.2.4", Line("Device added: 'Soundbar' (192.0.2.4:8009)."));

            Assert.Contains("[Soundbar] stream starts", Line("[192.0.2.4] stream starts 12.00 s behind live"));
            Assert.Contains("[Soundbar] ResumePlaying", Line("[192.0.2.4:8009] ResumePlaying"));
            Assert.Contains("http://192.0.2.4:8008/", Line("asking http://192.0.2.4:8008/setup"));
        }

        [Fact]
        public void A_group_on_the_address_of_a_speaker_keeps_its_own_name()
        {
            Line("Device added: 'Soundbar' (192.0.2.4:8009).");
            Line("Device added: 'Everywhere' (192.0.2.4:32187) [group].");

            Assert.Contains("[Everywhere] ResumePlaying", Line("[192.0.2.4:32187] ResumePlaying"));
            Assert.Contains("[Soundbar] ResumePlaying", Line("[192.0.2.4:8009] ResumePlaying"));
        }

        [Fact]
        public void The_same_status_is_told_once_and_a_change_is_told_at_once()
        {
            Assert.NotNull(Line(Playing));
            Assert.Null(Line(Playing.Replace("16.1", "31.1").Replace("\"requestId\":9", "\"requestId\":12"), 15));
            Assert.Contains("BUFFERING", Line(Playing.Replace("PLAYING", "BUFFERING"), 16));
            Assert.Contains("PLAYING", Line(Playing, 17));
        }

        [Fact]
        public void A_failure_that_repeats_is_counted_instead_of_repeated()
        {
            const string failure = "ex [192.0.2.9]: Connect The operation has timed out.";

            Assert.NotNull(Line(failure));
            Assert.Null(Line(failure, 10));
            Assert.Null(Line(failure, 20));
            Assert.Contains("(2 more like it)", Line(failure, 70));
        }

        [Fact]
        public void Without_details_only_events_and_failures_remain()
        {
            Assert.Null(Line(Playing, details: false));
            Assert.Null(Line("mDNS [chg][_googlecast._tcp] fn='Soundbar'", details: false));
            Assert.NotNull(Line("sync: [192.0.2.4] moved by +577 ms", details: false));
            Assert.Contains(" ERR ", Line("in [192.0.2.4:8009] [Playing]: {\"type\":\"ERROR\",\"detailedErrorCode\":102}", details: false));
        }

        [Fact]
        public void Hardware_addresses_and_device_ids_are_shortened()
        {
            var line = Line("eureka: name='Soundbar' ip=192.0.2.4 mac=00:11:22:33:44:55 id=0123456789abcdef0123456789abcdef")!;
            Assert.DoesNotContain("33:44:55", line);
            Assert.DoesNotContain("89abcdef0123456789abcdef", line);
            Assert.Contains("01234567", line);

            Assert.DoesNotContain("-4567-", Line("Discovered device: x 01234567-89ab-4567-89ab-0123456789ab")!);
            Assert.DoesNotContain("001122334455", Line("mDNS-svc [add] '001122334455@Soundbar'")!);
        }

        [Fact]
        public void A_long_message_is_cut_but_a_failure_never_is()
        {
            var filler = new string('x', 900);
            Assert.True(Line("out [192.0.2.4:8009] [LoadingMedia]: {\"type\":\"LOAD\",\"x\":\"" + filler + "\"}")!.Length < 320);
            Assert.Contains(filler, Line("in [192.0.2.4:8009] [Playing]: {\"type\":\"ERROR\",\"x\":\"" + filler + "\"}"));
        }

        [Theory]
        [InlineData("now-playing: Somebody - Something")]
        [InlineData("Phone at 192.0.2.9 connected")]
        public void What_was_played_and_who_steered_it_needs_the_detailed_log(string message)
        {
            Assert.Null(new LogBook().Line(message, DateTime.Today, false));
            Assert.NotNull(new LogBook().Line(message, DateTime.Today, true));
        }

        [Fact]
        public void One_event_is_one_line()
        {
            Assert.DoesNotContain("\n", Line("ex : [Send] The connection\r\nwas aborted."));
        }

        [Fact]
        public void The_running_application_is_named_and_not_dumped()
        {
            var line = Line("in [192.0.2.4:8009] [Connected]: {\"requestId\":27,\"status\":{\"applications\":[{\"appId\":\"CC1AD845\"," +
                            "\"displayName\":\"Player\",\"iconUrl\":\"https://example.invalid/x\",\"sessionId\":\"6ad41d57\"}]," +
                            "\"volume\":{\"level\":0.03,\"muted\":false}},\"type\":\"RECEIVER_STATUS\"}")!;

            Assert.Contains("RECEIVER_STATUS app=Player", line);
            Assert.Contains("6ad41d57", line);
            Assert.Contains("vol=0.03", line);
            Assert.DoesNotContain("iconUrl", line);
        }

        [Theory]
        [InlineData("[192.0.2.4] loading the stream again: playback fell 6.0 s behind")]
        [InlineData("Capture lost: the audio output went away. Starting again.")]
        public void What_can_be_heard_is_a_warning(string message) => Assert.Contains(" WRN ", Line(message));
    }
}
