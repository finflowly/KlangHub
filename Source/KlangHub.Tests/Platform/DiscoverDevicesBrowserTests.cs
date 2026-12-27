using KlangHub.Discover;
using Tmds.MDns;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class DiscoverDevicesBrowserTests
    {
        private sealed class OfflineDiscoverDevices : DiscoverDevices
        {
            internal override void StartBrowser(ServiceBrowser browser, string serviceType) { }
        }

        [Fact]
        public void MdnsSearch_browses_googlecast_googlezone_airplay_and_raop()
        {
            var discover = new OfflineDiscoverDevices();

            discover.MdnsSearch();

            Assert.Equal(4, discover.BrowserCount);
        }

        [Fact]
        public void MdnsSearch_does_not_stack_browsers_when_a_scan_repeats()
        {
            var discover = new OfflineDiscoverDevices();

            discover.MdnsSearch();
            discover.MdnsSearch();
            discover.MdnsSearch();

            Assert.Equal(4, discover.BrowserCount);
        }
    }
}
