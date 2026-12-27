using System;
using KlangHub.Platform.Casting.Shared;

namespace KlangHub.Platform.Casting.Snapcast
{
    public sealed class SnapcastDiscovery : IDeviceDiscovery
    {
        private const string ServiceType = "_snapcast._tcp";
        private readonly MdnsDiscovery mdns;

        public event EventHandler<CastDeviceDescriptor>? DeviceDiscovered;

        public SnapcastDiscovery(MdnsDiscovery mdnsIn)
        {
            mdns = mdnsIn;
            mdns.ServiceFound += OnServiceFound;
        }

        public void Start() => mdns.Start(ServiceType);

        public void Stop() => mdns.Stop();

        public void Dispose() => mdns.Dispose();

        private void OnServiceFound(MdnsService service)
        {
            var descriptor = ToDescriptor(service);
            if (descriptor != null)
                DeviceDiscovered?.Invoke(this, descriptor);
        }

        internal static CastDeviceDescriptor? ToDescriptor(MdnsService service)
        {
            if (service == null || string.IsNullOrEmpty(service.Address) || service.Port <= 0)
                return null;

            var id = $"{service.Address}:{service.Port}";
            var name = !string.IsNullOrEmpty(service.Instance) ? service.Instance
                     : !string.IsNullOrEmpty(service.HostName) ? service.HostName
                     : id;
            return new CastDeviceDescriptor(id, name, ProviderId.Snapcast, false);
        }
    }
}
