using KlangHub.Communication;
using KlangHub.Core.Casting;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class ReceiverAppIdShapeTests
    {
        [Fact]
        public void What_was_typed_is_what_goes_on_the_wire()
        {
            var messages = new ChromeCastMessages { ReceiverAppId = "ABCD1234" };

            var payload = messages.GetLaunchMessage(3).PayloadUtf8;

            Assert.Contains("\"appId\":\"ABCD1234\"", payload);
        }

        [Theory]
        [InlineData("  ABCD1234  ")]
        [InlineData("\tABCD1234\r\n")]
        public void Whitespace_around_a_pasted_id_is_taken_off_and_nothing_else_is(string entered)
        {
            var messages = new ChromeCastMessages { ReceiverAppId = entered };

            var payload = messages.GetLaunchMessage(3).PayloadUtf8;

            Assert.Contains("\"appId\":\"ABCD1234\"", payload);
            Assert.DoesNotContain("chars", payload);
        }

        [Theory]
        [InlineData("ABCD1234")]
        [InlineData("abcd1234")]
        [InlineData("CC1AD845")]
        [InlineData("  ABCD1234  ")]
        public void Eight_letters_and_digits_are_a_usable_id(string entered)
        {
            Assert.True(CastReceiver.IsWellFormed(entered));
        }

        [Theory]
        [InlineData("ABCD123")]
        [InlineData("ABCD12345")]
        [InlineData("<custom, 8 chars>")]
        [InlineData("ABCD-123")]
        [InlineData("ABCD 123")]
        [InlineData("https://example.invalid/receiver/")]
        public void Anything_that_is_not_eight_letters_and_digits_is_not(string entered)
        {
            Assert.False(CastReceiver.IsWellFormed(entered));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public void An_empty_field_is_not_malformed_it_simply_means_the_default_receiver(string? entered)
        {
            Assert.False(CastReceiver.IsWellFormed(entered));
            Assert.True(CastReceiver.IsEmpty(entered));
        }

        [Fact]
        public void With_no_id_at_all_the_launch_is_still_googles_default_receiver()
        {
            var payload = new ChromeCastMessages { ReceiverAppId = "" }.GetLaunchMessage(3).PayloadUtf8;

            Assert.Contains("\"appId\":\"CC1AD845\"", payload);
        }
    }
}
