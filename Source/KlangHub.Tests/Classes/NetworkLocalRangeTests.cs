using System.Net;
using KlangHub.Classes;
using Xunit;

namespace KlangHub.Tests.Classes
{
    public class NetworkLocalRangeTests
    {
        [Theory]
        [InlineData("192.168.1.20")]
        [InlineData("192.168.255.255")]
        [InlineData("10.0.0.1")]
        [InlineData("10.255.255.254")]
        [InlineData("172.16.0.1")]
        [InlineData("172.31.255.254")]
        [InlineData("172.20.10.1")]
        public void An_address_from_a_private_range_is_local(string address)
            => Assert.True(Network.IsInLocalIpRange(IPAddress.Parse(address)));

        [Theory]
        [InlineData("172.15.0.1")]
        [InlineData("172.32.0.1")]
        [InlineData("172.0.0.1")]
        [InlineData("172.217.16.14")]
        [InlineData("8.8.8.8")]
        [InlineData("100.64.0.1")]
        [InlineData("169.254.10.5")]
        public void An_address_outside_them_is_not(string address)
            => Assert.False(Network.IsInLocalIpRange(IPAddress.Parse(address)));

        [Fact]
        public void A_string_that_merely_starts_the_same_way_is_not_local()
        {
            Assert.False(Network.IsInLocalIpRange(IPAddress.Parse("110.0.0.1")));
            Assert.False(Network.IsInLocalIpRange(IPAddress.Parse("192.169.1.1")));
        }

        [Fact]
        public void An_ipv6_address_is_not_answered_with_an_ipv4_rule()
        {
            Assert.False(Network.IsInLocalIpRange(IPAddress.Parse("fd1a::1")));
            Assert.False(Network.IsInLocalIpRange(IPAddress.IPv6Loopback));
        }

        [Fact]
        public void No_address_at_all_is_not_local()
            => Assert.False(Network.IsInLocalIpRange(null!));
    }
}
