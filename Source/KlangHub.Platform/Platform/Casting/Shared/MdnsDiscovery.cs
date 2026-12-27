using System;
using System.Collections.Generic;
using System.Linq;
using Tmds.MDns;

namespace KlangHub.Platform.Casting.Shared
{
    public sealed record MdnsService(
        string Instance,
        string HostName,
        string Address,
        int Port,
        IReadOnlyDictionary<string, string> Txt);

    public sealed class MdnsDiscovery : IDisposable
    {
        private readonly List<ServiceBrowser> browsers = new();
        private readonly ILogger? logger;
        private bool started;

        public event Action<MdnsService>? ServiceFound;

        public MdnsDiscovery(ILogger? loggerIn = null)
        {
            logger = loggerIn;
        }

        public void Start(params string[] serviceTypes)
        {
            if (started || serviceTypes == null)
                return;
            started = true;

            foreach (var type in serviceTypes)
            {
                try
                {
                    var browser = new ServiceBrowser();
                    browser.ServiceAdded += OnServiceAdded;
                    browser.ServiceChanged += OnServiceChanged;
                    browser.StartBrowse(type);
                    browsers.Add(browser);
                }
                catch (Exception)
                {
                }
            }
        }

        public void Stop() { }

        public void Dispose() { }

        private void OnServiceAdded(object? sender, ServiceAnnouncementEventArgs e) => Handle(e, "add");

        private void OnServiceChanged(object? sender, ServiceAnnouncementEventArgs e) => Handle(e, "chg");

        private void Handle(ServiceAnnouncementEventArgs? e, string source)
        {
            var a = e?.Announcement;
            if (a == null || a.Addresses == null || a.Addresses.Count == 0)
                return;

            logger?.Log($"mDNS-svc [{source}][{a.Type}] '{a.Instance}' host={a.Hostname} port={a.Port} addrs=[{string.Join(", ", a.Addresses.Select(x => $"{x}({x.AddressFamily})"))}]");

            ServiceFound?.Invoke(new MdnsService(
                Instance: a.Instance,
                HostName: a.Hostname,
                Address: a.Addresses[0].ToString(),
                Port: a.Port,
                Txt: ParseTxt(a.Txt)));
        }

        internal static IReadOnlyDictionary<string, string> ParseTxt(IList<string>? txt)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (txt == null)
                return dict;

            foreach (var entry in txt)
            {
                if (string.IsNullOrEmpty(entry))
                    continue;

                var i = entry.IndexOf('=');
                var key = i < 0 ? entry : entry.Substring(0, i);
                var value = i < 0 ? string.Empty : entry.Substring(i + 1);
                if (!dict.ContainsKey(key))
                    dict[key] = value;
            }
            return dict;
        }
    }
}
