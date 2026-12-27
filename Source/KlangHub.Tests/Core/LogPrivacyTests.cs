using System;
using KlangHub.Core.Diagnostics;
using Xunit;

namespace KlangHub.Tests.Core
{
    public class LogPrivacyTests
    {
        private static readonly DateTime T = new(2026, 9, 6, 11, 2, 3, 40, DateTimeKind.Local);

        private const string Launch =
            "out [192.168.1.5:8009] [LaunchingApplication]: {\"type\":\"LAUNCH\",\"appId\":\"ABCD1234\",\"requestId\":3}";

        [Fact]
        public void A_receiver_application_id_never_reaches_the_log()
        {
            var clean = LogLine.WithoutSecrets(Launch);

            Assert.DoesNotContain("ABCD1234", clean);
            Assert.Contains("\"type\":\"LAUNCH\"", clean);
            Assert.Contains("\"requestId\":3", clean);
        }

        [Fact]
        public void What_replaces_it_is_what_a_reader_actually_needs()
        {
            Assert.Contains("8 chars", LogLine.WithoutSecrets(Launch));
        }

        [Fact]
        public void Googles_own_receiver_id_is_not_a_secret_and_stays_readable()
        {
            var line = "out [192.168.1.5:8009] [LaunchingApplication]: {\"type\":\"LAUNCH\",\"appId\":\"CC1AD845\",\"requestId\":3}";

            Assert.Contains("CC1AD845", LogLine.WithoutSecrets(line));
        }

        [Fact]
        public void A_line_with_no_application_id_is_left_exactly_as_it_was()
        {
            const string status = "in [192.168.1.5:8009] [Playing]: {\"type\":\"MEDIA_STATUS\"}";

            Assert.Equal(status, LogLine.WithoutSecrets(status));
        }

        [Fact]
        public void A_refused_launch_is_a_failure_and_is_marked_as_one()
        {
            const string refused =
                "in [192.168.1.5:8009] [LaunchingApplication]: {\"requestId\":3,\"reason\":\"NOT_ALLOWED\",\"type\":\"LAUNCH_ERROR\"}";

            Assert.Equal(LogLine.Severity.Error, LogLine.SeverityOf(refused));
            Assert.Contains(" ERR ", LogLine.Format(refused, T));
        }

        [Fact]
        public void Failures_are_shown_even_when_the_wire_dump_is_switched_off()
        {
            const string refused = "in [x] [LaunchingApplication]: {\"type\":\"LAUNCH_ERROR\",\"reason\":\"NOT_ALLOWED\"}";
            const string chatter = "in [x] [Playing]: {\"type\":\"MEDIA_STATUS\",\"status\":[]}";

            Assert.True(LogLine.IsFailure(refused));
            Assert.False(LogLine.IsFailure(chatter));
        }

        [Fact]
        public void Redacting_twice_says_the_same_thing_as_redacting_once()
        {
            var once = LogLine.WithoutSecrets(Launch);
            var twice = LogLine.WithoutSecrets(once);

            Assert.Equal(once, twice);
            Assert.Contains("8 chars", twice);
            Assert.DoesNotContain("17 chars", twice);
        }

        [Fact]
        public void The_rendered_line_reports_the_length_that_was_actually_sent()
        {
            var line = LogLine.Format(LogLine.WithoutSecrets(Launch), T);

            Assert.Contains("8 chars", line);
            Assert.DoesNotContain("ABCD1234", line);
        }

        [Theory]
        [InlineData("ABCD1234", "<custom, 8 chars>")]
        [InlineData("  ABCD1234  ", "<custom, 8 chars>")]
        [InlineData("CC1AD845", "CC1AD845")]
        [InlineData("", "")]
        [InlineData(null, "")]
        public void The_header_describes_the_id_rather_than_quoting_it(string? entered, string expected)
        {
            Assert.Equal(expected, LogLine.DescribeAppId(entered));
        }

        [Theory]
        [InlineData("{\"type\":\"LOAD\",\"customData\":{\"stageToken\":\"s3cret-Value_1\"}}")]
        [InlineData("{\"type\":\"track\",\"token\":\"s3cret-Value_1\",\"title\":\"x\"}")]
        [InlineData("{\"url\":\"http://192.0.2.5:8080/artwork.png?k=s3cret-Value_1\\u0026lang=de\"}")]
        [InlineData("GET /artwork.png?lang=de&k=s3cret-Value_1 HTTP/1.1")]
        [InlineData("{\"url\":\"http://192.0.2.5:8080/artwork.png?lang=de\\u0026k=s3cret-Value_1\"}")]
        public void Session_secrets_never_reach_the_log(string line)
        {
            var once = LogLine.WithoutSecrets(line);

            Assert.DoesNotContain("s3cret", once);
            Assert.DoesNotContain("Value_1", once);
            Assert.Contains("<redacted>", once);
            Assert.Equal(once, LogLine.WithoutSecrets(once));
        }

        [Fact]
        public void Describing_an_already_described_id_does_not_grow_it()
        {
            Assert.Equal("<custom, 8 chars>", LogLine.DescribeAppId(LogLine.DescribeAppId("ABCD1234")));
        }
}
}
