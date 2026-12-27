using KlangHub.Core.Casting;
using Xunit;

namespace KlangHub.Tests.Core
{
    public class VolumeLevelTests
    {
        [Theory]
        [InlineData("fixed")]
        [InlineData("FIXED")]
        [InlineData("Fixed")]
        public void A_device_whose_volume_is_fixed_is_recognised(string controlType)
            => Assert.True(VolumeLevel.IsFixed(controlType));

        [Theory]
        [InlineData("attenuation")]
        [InlineData("master")]
        [InlineData("")]
        [InlineData(null)]
        public void Any_other_control_type_is_not(string? controlType)
            => Assert.False(VolumeLevel.IsFixed(controlType));

        [Fact]
        public void Two_levels_a_rounding_error_apart_are_the_same_level()
        {
            Assert.True(VolumeLevel.Same(0.13999999f, 0.14f));
            Assert.True(VolumeLevel.Same(0.20000005f, 0.20f));
        }

        [Fact]
        public void Two_levels_a_step_apart_are_not()
        {
            Assert.False(VolumeLevel.Same(0.14f, 0.16f));
            Assert.False(VolumeLevel.Same(0f, 1f));
        }

        [Fact]
        public void A_level_is_snapped_to_the_nearest_step_the_device_accepts()
        {
            Assert.Equal(0.14f, VolumeLevel.Quantise(0.138f, 0.02f), 5);
            Assert.Equal(0.20f, VolumeLevel.Quantise(0.21f, 0.05f), 5);
            Assert.Equal(0.50f, VolumeLevel.Quantise(0.5f, 0.05f), 5);
        }

        [Fact]
        public void A_device_that_reports_no_step_gets_the_level_unchanged()
        {
            Assert.Equal(0.37f, VolumeLevel.Quantise(0.37f, 0f), 5);
            Assert.Equal(0.37f, VolumeLevel.Quantise(0.37f, -1f), 5);
        }

        [Theory]
        [InlineData(1.5f, 1f)]
        [InlineData(-0.2f, 0f)]
        [InlineData(float.NaN, 0f)]
        public void A_level_outside_the_range_is_brought_back_into_it(float given, float expected)
            => Assert.Equal(expected, VolumeLevel.Quantise(given, 0.05f), 5);

        [Fact]
        public void A_level_above_the_cap_is_pushed_back_down()
        {
            Assert.True(VolumeLevel.ShouldPushDownToCap(reportedPercent: 80, capPercent: 60, isFixed: false, attemptsSoFar: 0));
        }

        [Fact]
        public void A_level_at_or_below_the_cap_is_left_alone()
        {
            Assert.False(VolumeLevel.ShouldPushDownToCap(60, 60, false, 0));
            Assert.False(VolumeLevel.ShouldPushDownToCap(30, 60, false, 0));
        }

        [Fact]
        public void A_device_that_cannot_change_its_volume_is_not_pushed_at_all()
        {
            Assert.False(VolumeLevel.ShouldPushDownToCap(80, 60, isFixed: true, attemptsSoFar: 0));
        }

        [Fact]
        public void A_device_that_will_not_come_down_is_stopped_being_asked()
        {
            Assert.True(VolumeLevel.ShouldPushDownToCap(80, 60, false, attemptsSoFar: 2));
            Assert.False(VolumeLevel.ShouldPushDownToCap(80, 60, false, attemptsSoFar: 3));
            Assert.False(VolumeLevel.ShouldPushDownToCap(80, 60, false, attemptsSoFar: 99));
        }

        [Fact]
        public void Snapping_never_leaves_the_range_either()
        {
            Assert.Equal(1f, VolumeLevel.Quantise(0.99f, 0.05f), 5);
            Assert.Equal(0f, VolumeLevel.Quantise(0.01f, 0.05f), 5);
        }
    }
}
