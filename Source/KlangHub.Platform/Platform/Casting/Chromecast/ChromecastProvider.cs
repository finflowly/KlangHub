using System;

namespace KlangHub.Platform.Casting.Chromecast
{
    public sealed class ChromecastProvider : ICastProvider
    {
        private readonly ChromecastDeviceDiscovery discovery;

        private readonly Func<CastDeviceDescriptor, IPlaybackSession> resolveSession;

        public ChromecastProvider(
            ChromecastDeviceDiscovery discoveryIn,
            Func<CastDeviceDescriptor, IPlaybackSession> resolveSessionIn)
        {
            discovery = discoveryIn;
            resolveSession = resolveSessionIn;
        }

        public ProviderId Id => ProviderId.Chromecast;

        public CastProviderCapabilities Capabilities { get; } = new(
            ConsumesLocalCapture: true,
            SupportsGrouping: true,
            SupportsVolumeControl: true,
            DeliveryModel: DeliveryModel.PullHttp,
            RequiresPairing: false);

        public IDeviceDiscovery Discovery => discovery;

        public IPlaybackSession CreateSession(CastDeviceDescriptor device)
        {
            var session = resolveSession(device);
            if (session == null)
                throw new InvalidOperationException(
                    $"No active Chromecast device for '{device.Name}' (id '{device.Id}'); it may have gone offline.");
            return session;
        }

        public void Dispose()
        {
            discovery.Dispose();
        }
    }
}
