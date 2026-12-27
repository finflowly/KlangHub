using KlangHub.Application;
using KlangHub.Discover;
using Xunit;

namespace KlangHub.Tests.Application
{
    public class DevicesTests
    {
        [Theory]
        [InlineData("A4:B1:C2:D3:E4:F5", true)]
        [InlineData("00:00:00:00:00:00", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void HasRealMac_rejects_the_all_zeros_placeholder(string? mac, bool expected)
        {
            Assert.Equal(expected, Devices.HasRealMac(mac));
        }

        [Fact]
        public void Placeholder_speaker_and_the_group_it_hosts_are_distinct_by_ip_port()
        {
            var speaker = new DiscoveredDevice { IPAddress = "192.168.1.154", Port = 8009 };
            var group = new DiscoveredDevice { IPAddress = "192.168.1.154", Port = 32223 };

            Assert.False(Devices.SamePlaceholderEndpoint(group, speaker));
            Assert.False(Devices.SamePlaceholderEndpoint(speaker, group));
        }

        [Fact]
        public void Placeholder_device_matches_itself_by_ip_port()
        {
            var a = new DiscoveredDevice { IPAddress = "192.168.1.154", Port = 8009 };
            var b = new DiscoveredDevice { IPAddress = "192.168.1.154", Port = 8009 };

            Assert.True(Devices.SamePlaceholderEndpoint(a, b));
        }

        [Theory]
        [InlineData("192.168.1.112", "192.168.1.57")]
        [InlineData("192.168.1.154", "192.168.1.201")]
        public void Placeholder_devices_at_different_ips_are_distinct(string ipA, string ipB)
        {
            var a = new DiscoveredDevice { IPAddress = ipA, Port = 8009 };
            var b = new DiscoveredDevice { IPAddress = ipB, Port = 8009 };

            Assert.False(Devices.SamePlaceholderEndpoint(a, b));
        }

        [Fact]
        public void SamePlaceholderEndpoint_is_false_for_null()
        {
            var a = new DiscoveredDevice { IPAddress = "192.168.1.154", Port = 8009 };

            Assert.False(Devices.SamePlaceholderEndpoint(null, a));
            Assert.False(Devices.SamePlaceholderEndpoint(a, null));
            Assert.False(Devices.SamePlaceholderEndpoint(null, null));
        }

        [Fact]
        public void Same_stable_id_at_a_new_endpoint_is_the_same_device()
        {
            var oldEntry = new DiscoveredDevice { IPAddress = "192.168.1.154", Port = 8009, Id = "enchant-uuid" };
            var moved = new DiscoveredDevice { IPAddress = "192.168.1.156", Port = 8009, Id = "enchant-uuid" };

            Assert.True(Devices.SameStableId(oldEntry, moved));
        }

        [Fact]
        public void Different_stable_ids_are_different_devices()
        {
            var googleTv = new DiscoveredDevice { IPAddress = "192.168.1.112", Port = 8009, Id = "googletv-uuid" };
            var tclTv = new DiscoveredDevice { IPAddress = "192.168.1.57", Port = 8009, Id = "tcltv-uuid" };

            Assert.False(Devices.SameStableId(googleTv, tclTv));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void No_incoming_id_never_matches_by_id_so_it_falls_back_to_ip_port(string? incomingId)
        {
            var existing = new DiscoveredDevice { IPAddress = "192.168.1.154", Port = 8009, Id = "some-uuid" };
            var incoming = new DiscoveredDevice { IPAddress = "192.168.1.154", Port = 8009, Id = incomingId! };

            Assert.False(Devices.SameStableId(existing, incoming));
        }

        [Fact]
        public void SameStableId_is_false_for_null()
        {
            var a = new DiscoveredDevice { IPAddress = "192.168.1.154", Port = 8009, Id = "x" };

            Assert.False(Devices.SameStableId(null, a));
            Assert.False(Devices.SameStableId(a, null));
            Assert.False(Devices.SameStableId(null, null));
        }
    }
}
