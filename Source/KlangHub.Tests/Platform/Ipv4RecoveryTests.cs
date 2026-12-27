using System;
using System.Collections.Generic;
using System.Net;
using KlangHub.Discover;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class Ipv4RecoveryTests
    {
        private const string EnchantIpv6 = "fd1a:89fe:f83b:3dad:81cd:c71c:3d0e:b4c4";

        private static IEnumerable<IPAddress> Addrs(params string[] addrs)
        {
            var list = new List<IPAddress>();
            foreach (var a in addrs) list.Add(IPAddress.Parse(a));
            return list;
        }

        [Fact]
        public void Recovers_ipv4_by_device_id_when_it_self_advertised_ipv4_earlier()
        {
            var r = new Ipv4Recovery();
            r.Record("enchant-id", "192.168.1.154", Addrs("192.168.1.154", EnchantIpv6));

            var ip = r.Recover("enchant-id", EnchantIpv6 + "%8", out var source);

            Assert.Equal("192.168.1.154", ip);
            Assert.Equal("id", source);
        }

        [Fact]
        public void Recovers_ipv4_from_the_hosted_group_via_shared_ipv6_host()
        {
            var r = new Ipv4Recovery();
            r.Record("group-id", "192.168.1.154", Addrs("192.168.1.154", EnchantIpv6));

            var ip = r.Recover("enchant-id", EnchantIpv6 + "%8", out var source);

            Assert.Equal("192.168.1.154", ip);
            Assert.Equal("group", source);
        }

        [Fact]
        public void Recovers_ipv4_from_a_co_located_airplay_service_via_shared_ipv6_host()
        {
            var r = new Ipv4Recovery();
            r.Record(null, "192.168.1.154", Addrs("192.168.1.154", EnchantIpv6));

            var ip = r.Recover("enchant-cast-id", EnchantIpv6 + "%8", out var source);

            Assert.Equal("192.168.1.154", ip);
            Assert.Equal("group", source);
        }

        [Fact]
        public void Zone_id_is_ignored_when_matching_the_ipv6_host()
        {
            var r = new Ipv4Recovery();
            r.Record(null, "192.168.1.154", Addrs("fd1a::1%8"));

            Assert.Equal("192.168.1.154", r.Recover(null, "fd1a::1%5", out var source));
            Assert.Equal("group", source);
        }

        [Fact]
        public void Returns_null_on_a_miss()
        {
            var r = new Ipv4Recovery();
            r.Record("known", "192.168.1.50", Addrs("192.168.1.50"));

            Assert.Null(r.Recover("unknown", "fd1a::99%8", out var source));
            Assert.Equal(string.Empty, source);
        }

        [Fact]
        public void Record_learns_nothing_from_an_ipv6_only_announcement()
        {
            var r = new Ipv4Recovery();
            r.Record("enchant-id", null, Addrs("fd1a::1%8"));

            Assert.Null(r.Recover("enchant-id", "fd1a::1%8", out _));
        }

        [Theory]
        [InlineData("fd1a::1%8", "fd1a::1")]
        [InlineData("fd1a::1", "fd1a::1")]
        [InlineData("192.168.1.154", "192.168.1.154")]
        public void Normalize_strips_the_zone_id(string input, string expected)
        {
            Assert.Equal(expected, Ipv4Recovery.Normalize(input));
        }

        [Fact]
        public void A_learned_mapping_expires_after_the_ttl_so_a_dhcp_move_cannot_misroute()
        {
            var clock = new[] { new DateTime(2026, 7, 5, 10, 0, 0, DateTimeKind.Utc) };
            var r = new Ipv4Recovery(TimeSpan.FromSeconds(120), () => clock[0]);
            r.Record("enchant-id", "192.168.1.154", Addrs("fd1a::1"));

            Assert.Equal("192.168.1.154", r.Recover("enchant-id", "fd1a::1%8", out _));
            Assert.Equal("192.168.1.154", r.Recover(null, "fd1a::1%8", out _));

            clock[0] = clock[0].AddSeconds(121);

            Assert.Null(r.Recover("enchant-id", "fd1a::1%8", out var s1));
            Assert.Equal(string.Empty, s1);
            Assert.Null(r.Recover(null, "fd1a::1%8", out _));
        }
    }
}
