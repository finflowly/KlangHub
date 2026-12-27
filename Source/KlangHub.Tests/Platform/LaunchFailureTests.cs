using KlangHub.Communication;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class LaunchFailureTests
    {
        [Theory]
        [InlineData("NOT_ALLOWED")]
        [InlineData("not_allowed")]
        [InlineData("  NOT_ALLOWED  ")]
        public void The_device_refusing_the_application_is_recognised(string reason)
        {
            Assert.Equal(LaunchFailureReason.NotAllowed, LaunchFailure.Parse(reason));
        }

        [Theory]
        [InlineData("CANCELLED", LaunchFailureReason.Cancelled)]
        [InlineData("NOT_AVAILABLE", LaunchFailureReason.NotAvailable)]
        [InlineData("INVALID_PARAMETER", LaunchFailureReason.InvalidRequest)]
        [InlineData("INVALID_PARAMS", LaunchFailureReason.InvalidRequest)]
        public void The_other_answers_google_documents_are_recognised_too(string reason, LaunchFailureReason expected)
        {
            Assert.Equal(expected, LaunchFailure.Parse(reason));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("SOMETHING_NEW")]
        public void An_answer_we_do_not_know_is_still_a_failure(string? reason)
        {
            Assert.Equal(LaunchFailureReason.Unknown, LaunchFailure.Parse(reason));
        }

        [Fact]
        public void A_refusal_says_what_it_actually_means_for_a_custom_receiver()
        {
            var explanation = LaunchFailure.Explain(LaunchFailureReason.NotAllowed, usingCustomReceiver: true);

            Assert.Contains("test device", explanation);
            Assert.Contains("app id", explanation, System.StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void The_same_refusal_on_the_default_receiver_does_not_blame_an_app_id()
        {
            var explanation = LaunchFailure.Explain(LaunchFailureReason.NotAllowed, usingCustomReceiver: false);

            Assert.DoesNotContain("app id", explanation, System.StringComparison.OrdinalIgnoreCase);
        }

        [Theory]
        [InlineData(LaunchFailureReason.NotAllowed)]
        [InlineData(LaunchFailureReason.Cancelled)]
        [InlineData(LaunchFailureReason.NotAvailable)]
        [InlineData(LaunchFailureReason.InvalidRequest)]
        [InlineData(LaunchFailureReason.NotFound)]
        [InlineData(LaunchFailureReason.Unknown)]
        public void Every_reason_has_something_to_say(LaunchFailureReason reason)
        {
            Assert.False(string.IsNullOrWhiteSpace(LaunchFailure.Explain(reason, true)));
            Assert.False(string.IsNullOrWhiteSpace(LaunchFailure.Explain(reason, false)));
        }

        [Theory]
        [InlineData("NOT_FOUND")]
        [InlineData("not_found")]
        [InlineData("  NOT_FOUND  ")]
        public void A_device_that_does_not_know_the_id_says_so_in_its_own_words(string reason)
        {
            Assert.Equal(LaunchFailureReason.NotFound, LaunchFailure.Parse(reason));
            Assert.NotEqual(LaunchFailureReason.NotAllowed, LaunchFailure.Parse(reason));
        }

        [Fact]
        public void Not_found_never_sends_anybody_after_test_devices()
        {
            var explanation = LaunchFailure.Explain(LaunchFailureReason.NotFound, usingCustomReceiver: true);

            Assert.DoesNotContain("test device", explanation);
            Assert.Contains("eight characters", explanation);
        }

        [Fact]
        public void The_two_refusals_do_not_read_the_same()
        {
            Assert.NotEqual(LaunchFailure.Explain(LaunchFailureReason.NotFound, true),
                            LaunchFailure.Explain(LaunchFailureReason.NotAllowed, true));
        }

        [Fact]
        public void Each_refusal_puts_the_device_where_the_card_can_name_it()
        {
            Assert.Equal(DeviceState.ReceiverNotFound, LaunchFailure.NextState(LaunchFailureReason.NotFound));
            Assert.Equal(DeviceState.ReceiverNotAvailable, LaunchFailure.NextState(LaunchFailureReason.NotAllowed));
            Assert.Equal(DeviceState.ReceiverNotAvailable, LaunchFailure.NextState(LaunchFailureReason.Unknown));
        }
}
}
