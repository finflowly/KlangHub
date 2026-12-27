using System;
using KlangHub.Discover.Interfaces;
using Tmds.MDns;
using System.Linq;
using System.Timers;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace KlangHub.Discover
{
    public class DiscoverDevices : IDiscoverDevices
    {
        public const int Interval = 2000;
        public const int MaxNumberOfTries = 15;
        private const string serviceType = "_googlecast._tcp";
        private const string serviceTypeEmbedded = "_googlezone._tcp";
        private const string serviceTypeAirplay = "_airplay._tcp";
        private const string serviceTypeRaop = "_raop._tcp";
        private Action<DiscoveredDevice> onDiscovered = null!;
        private List<DiscoveredDevice>? discoveredDevices;
        private Timer? timer;
        private List<MsdnIps>? msdnIps;

        private readonly List<ServiceBrowser> browsers = new();
        private bool browsing;
        private readonly ILogger? logger;

        internal int BrowserCount => browsers.Count;

        internal virtual void StartBrowser(ServiceBrowser browser, string serviceType)
            => browser.StartBrowse(serviceType);

        private readonly Ipv4Recovery ipv4Recovery = new Ipv4Recovery();

        public DiscoverDevices(ILogger? loggerIn = null)
        {
            logger = loggerIn;
        }

        public void Discover(Action<DiscoveredDevice> onDiscoveredIn)
        {
            if (onDiscoveredIn == null)
                return;

            onDiscovered = onDiscoveredIn;

            if (timer == null)
            {
                discoveredDevices = new List<DiscoveredDevice>();
                timer = new Timer
                {
                    Interval = 500,
                    Enabled = true
                };
                timer.Elapsed += new ElapsedEventHandler(OnAddDevice);
                timer.Start();
                msdnIps = new List<MsdnIps>();
            }

            MdnsSearch();
        }

        public void MdnsSearch()
        {
            if (browsing)
                return;
            browsing = true;

            foreach (var type in new[] { serviceType, serviceTypeEmbedded })
            {
                var browser = new ServiceBrowser();
                browser.ServiceAdded += OnServiceAdded;
                browser.ServiceRemoved += OnServiceRemoved;
                browser.ServiceChanged += OnServiceChanged;
                StartBrowser(browser, type);
                browsers.Add(browser);
            }

            foreach (var coLocated in new[] { serviceTypeAirplay, serviceTypeRaop })
            {
                var correlationBrowser = new ServiceBrowser();
                correlationBrowser.ServiceAdded += OnCorrelationService;
                correlationBrowser.ServiceChanged += OnCorrelationService;
                StartBrowser(correlationBrowser, coLocated);
                browsers.Add(correlationBrowser);
            }
        }

        private void OnCorrelationService(object? sender, ServiceAnnouncementEventArgs e)
        {
            if (e?.Announcement?.Addresses == null || e.Announcement.Addresses.Count == 0)
                return;

            var ipv4 = e.Announcement.Addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)?.ToString();
            if (ipv4 == null)
                return;

            ipv4Recovery.Record(null, ipv4, e.Announcement.Addresses);

            var hosts = e.Announcement.Addresses
                .Where(a => a.AddressFamily == AddressFamily.InterNetworkV6)
                .Select(a => a.ToString());
            logger?.Log($"mDNS-bridge [{e.Announcement.Type}] learned IPv4 {ipv4} for hosts=[{string.Join(", ", hosts)}]");
        }

        private void OnServiceChanged(object? sender, ServiceAnnouncementEventArgs e)
        {
            ProcessAnnouncement(e, "chg");
        }

        private void OnServiceRemoved(object? sender, ServiceAnnouncementEventArgs e)
        {
        }

        private void OnServiceAdded(object? sender, ServiceAnnouncementEventArgs e)
        {
            ProcessAnnouncement(e, "add");
        }

        private void ProcessAnnouncement(ServiceAnnouncementEventArgs e, string source)
        {
            if (e == null || e.Announcement == null || e.Announcement.Addresses == null || e.Announcement.Addresses.Count == 0
                || e.Announcement.Txt == null || discoveredDevices == null)
                return;

            var addresses = e.Announcement.Addresses.Select(a => a.ToString()).ToList();
            var ipv4 = e.Announcement.Addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)?.ToString();
            var ipv6 = e.Announcement.Addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetworkV6)?.ToString();
            var id = e.Announcement.Txt.Where(x => x.ToString().StartsWith("id=")).FirstOrDefault()?.Replace("id=", "");

            ipv4Recovery.Record(id, ipv4, e.Announcement.Addresses);

            var recoverySource = string.Empty;
            var recovered = ipv4 == null ? ipv4Recovery.Recover(id, ipv6, out recoverySource) : null;
            var primary = ipv4 ?? recovered;

            var fnDbg = e.Announcement.Txt.FirstOrDefault(x => x.ToString().StartsWith("fn="))?.Replace("fn=", "");
            var how = primary == null
                ? (ipv6 != null ? "SKIPPED (IPv6-only, IPv4 not yet recovered)" : "SKIPPED (no address)")
                : ipv4 != null ? primary
                : $"{primary} (IPv4 recovered from {recoverySource})";
            logger?.Log($"mDNS [{source}][{e.Announcement.Type}] fn='{fnDbg}' addrs=[{string.Join(", ", addresses)}] -> {how}");
            if (primary == null)
                return;

            if (!addresses.Contains(primary))
                addresses.Add(primary);

            var discoveredDevice = new DiscoveredDevice
            {
                IPAddress = primary,
                Addresses = addresses,
                Protocol = e.Announcement.Type,
                Port = e.Announcement.Port,
                Name = (e.Announcement.Txt.Where(x => x.ToString().StartsWith("fn=")).FirstOrDefault()?.Replace("fn=", ""))!,
                Headers = JsonSerializer.Serialize(e.Announcement.Txt),
                Usn = e.Announcement.Hostname,
                Id = id!,
            };

            if (discoveredDevice.Name != null
                && discoveredDevice.Usn != null
                && discoveredDevice.Headers != null
                && (discoveredDevice.Protocol.IndexOf(serviceType) >= 0
                    || discoveredDevice.Protocol.IndexOf(serviceTypeEmbedded) >= 0))
            {
                lock (discoveredDevices)
                {
                    discoveredDevices.Add(discoveredDevice);
                }
            }
        }

        private void OnAddDevice(object? sender, ElapsedEventArgs e)
        {
            if (discoveredDevices == null)
                return;

            lock (discoveredDevices)
            {
                if (discoveredDevices.Count > 0)
                {
                    var discoveredDevice = discoveredDevices[0];
                    onDiscovered(discoveredDevice);
                    discoveredDevices.RemoveAt(0);
                }
            }
        }

        public void Dispose()
        {
            timer?.Close();
            timer?.Dispose();
        }
    }

    internal class MsdnIps
    {
        public DateTime Added { get; set; }
        public IPEndPoint Endpoint { get; set; } = null!;
    }
}
