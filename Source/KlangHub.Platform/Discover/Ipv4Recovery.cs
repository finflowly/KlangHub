using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace KlangHub.Discover
{
    internal sealed class Ipv4Recovery
    {
        public static readonly TimeSpan Ttl = TimeSpan.FromSeconds(120);

        private readonly ConcurrentDictionary<string, Entry> idToIpv4 = new ConcurrentDictionary<string, Entry>();
        private readonly ConcurrentDictionary<string, Entry> ipv6ToIpv4 = new ConcurrentDictionary<string, Entry>();
        private readonly TimeSpan ttl;
        private readonly Func<DateTime> now;

        public Ipv4Recovery() : this(Ttl, () => DateTime.UtcNow) { }

        internal Ipv4Recovery(TimeSpan ttlIn, Func<DateTime> nowIn)
        {
            ttl = ttlIn;
            now = nowIn;
        }

        private readonly struct Entry
        {
            public readonly string Ip;
            public readonly DateTime At;
            public Entry(string ip, DateTime at) { Ip = ip; At = at; }
        }

        public void Record(string? id, string? ipv4, IEnumerable<IPAddress> addresses)
        {
            if (string.IsNullOrEmpty(ipv4))
                return;

            var entry = new Entry(ipv4!, now());

            if (!string.IsNullOrEmpty(id))
                idToIpv4[id!] = entry;

            if (addresses != null)
                foreach (var a in addresses)
                    if (a != null && a.AddressFamily == AddressFamily.InterNetworkV6)
                        ipv6ToIpv4[Normalize(a.ToString())] = entry;
        }

        public string? Recover(string? id, string? ipv6, out string source)
        {
            if (!string.IsNullOrEmpty(id) && TryFresh(idToIpv4, id!, out var byId))
            {
                source = "id";
                return byId;
            }
            if (!string.IsNullOrEmpty(ipv6) && TryFresh(ipv6ToIpv4, Normalize(ipv6!), out var byHost))
            {
                source = "group";
                return byHost;
            }
            source = string.Empty;
            return null;
        }

        private bool TryFresh(ConcurrentDictionary<string, Entry> cache, string key, out string ip)
        {
            if (cache.TryGetValue(key, out var entry) && (now() - entry.At) <= ttl)
            {
                ip = entry.Ip;
                return true;
            }
            ip = string.Empty;
            return false;
        }

        public static string Normalize(string? address)
        {
            if (string.IsNullOrEmpty(address))
                return address ?? string.Empty;
            var pct = address!.IndexOf('%');
            return pct >= 0 ? address.Substring(0, pct) : address;
        }
    }
}
