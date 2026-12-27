using KlangHub.Platform.Clementine;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class ClementineHostTests
    {
        [Fact]
        public void Tries_ipv6_localhost_first()
        {
            Assert.Equal("::1", ClementineRemoteSource.Hosts[0]);
        }

        [Fact]
        public void Still_tries_ipv4_localhost()
        {
            Assert.Contains("127.0.0.1", ClementineRemoteSource.Hosts);
        }

        [Fact]
        public void Uses_clementines_own_default_port()
        {
            Assert.Equal(5500, ClementineRemoteSource.Port);
        }
    }
}
