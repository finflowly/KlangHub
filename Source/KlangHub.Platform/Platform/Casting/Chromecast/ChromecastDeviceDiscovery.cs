using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using KlangHub.Application;
using KlangHub.Discover;
using KlangHub.Discover.Interfaces;

namespace KlangHub.Platform.Casting.Chromecast
{
    public sealed class ChromecastDeviceDiscovery : IDeviceDiscovery
    {
        private readonly IDiscoverDevices inner;
        private readonly Dictionary<string, DiscoveredDevice> byId = new();
        private readonly object sync = new();

        public event EventHandler<CastDeviceDescriptor>? DeviceDiscovered;

        public ChromecastDeviceDiscovery(IDiscoverDevices innerIn)
        {
            inner = innerIn;
        }

        public void Start()
        {
            inner.Discover(OnDiscovered);
        }

        public void Stop() { }

        public bool TryGetDevice(string id, [MaybeNullWhen(false)] out DiscoveredDevice device)
        {
            lock (sync)
            {
                return byId.TryGetValue(id, out device);
            }
        }

        public void Dispose()
        {
            inner.Dispose();
        }

        internal static string? ModelOf(string? headers) => DiscoveredDevice.ParseModel(headers);

        private void OnDiscovered(DiscoveredDevice device)
        {
            if (device == null)
                return;

            var id = ChromecastDeviceId.From(device);
            if (string.IsNullOrEmpty(id))
                return;

            lock (sync)
            {
                byId[id] = device;
            }

            DeviceDiscovered?.Invoke(this, new CastDeviceDescriptor(id, device.Name, ProviderId.Chromecast, device.IsGroup)
            {
                Model = ModelOf(device.Headers),
                Details = DeviceFacts.For(device),
            });
        }
    }
}
