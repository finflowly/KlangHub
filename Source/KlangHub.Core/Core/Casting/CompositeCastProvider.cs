using System;
using System.Collections.Generic;
using System.Linq;

namespace KlangHub.Core.Casting
{
    public sealed class CompositeCastProvider : ICastProvider
    {
        private readonly IReadOnlyDictionary<ProviderId, ICastProvider> providers;
        private readonly CompositeDeviceDiscovery discovery;

        public CompositeCastProvider(IEnumerable<ICastProvider> providersIn)
        {
            providers = providersIn.ToDictionary(p => p.Id);
            discovery = new CompositeDeviceDiscovery(providers.Values.Select(p => p.Discovery));
        }

        public ProviderId Id => ProviderId.Composite;

        public CastProviderCapabilities Capabilities => new CastProviderCapabilities(
            ConsumesLocalCapture: providers.Values.Any(p => p.Capabilities.ConsumesLocalCapture),
            SupportsGrouping: providers.Values.Any(p => p.Capabilities.SupportsGrouping),
            SupportsVolumeControl: providers.Values.Any(p => p.Capabilities.SupportsVolumeControl),
            RequiresPairing: providers.Values.Any(p => p.Capabilities.RequiresPairing));

        public IDeviceDiscovery Discovery => discovery;

        public IPlaybackSession CreateSession(CastDeviceDescriptor device)
        {
            if (device == null || !providers.TryGetValue(device.Provider, out var provider))
                throw new InvalidOperationException(
                    $"No cast provider registered for '{device?.Provider}' (device '{device?.Name}').");
            return provider.CreateSession(device);
        }

        public void Dispose()
        {
            foreach (var provider in providers.Values)
                provider.Dispose();
        }
    }

    internal sealed class CompositeDeviceDiscovery : IDeviceDiscovery
    {
        private readonly IReadOnlyList<IDeviceDiscovery> inner;

        public event EventHandler<CastDeviceDescriptor>? DeviceDiscovered;

        public CompositeDeviceDiscovery(IEnumerable<IDeviceDiscovery> innerIn)
        {
            inner = innerIn.ToList();
            foreach (var d in inner)
                d.DeviceDiscovered += (s, e) => DeviceDiscovered?.Invoke(this, e);
        }

        public void Start() { foreach (var d in inner) d.Start(); }

        public void Stop() { foreach (var d in inner) d.Stop(); }

        public void Dispose() { foreach (var d in inner) d.Dispose(); }
    }
}
