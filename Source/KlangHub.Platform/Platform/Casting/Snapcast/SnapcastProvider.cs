using System;

namespace KlangHub.Platform.Casting.Snapcast
{
    public sealed class SnapcastProvider : ICastProvider
    {
        private readonly SnapcastDiscovery discovery;

        public SnapcastProvider(SnapcastDiscovery discoveryIn)
        {
            discovery = discoveryIn;
        }

        public ProviderId Id => ProviderId.Snapcast;

        public CastProviderCapabilities Capabilities { get; } = new(
            ConsumesLocalCapture: true,
            SupportsGrouping: true,
            SupportsVolumeControl: true,
            DeliveryModel: DeliveryModel.ServerFed,
            RequiresPairing: false);

        public IDeviceDiscovery Discovery => discovery;

        public IPlaybackSession CreateSession(CastDeviceDescriptor device) =>
            throw new NotSupportedException("Snapcast control sessions are not implemented yet (M4).");

        public void Dispose() => discovery.Dispose();
    }
}
