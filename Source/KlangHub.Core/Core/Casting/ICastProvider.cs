using System;

namespace KlangHub.Core.Casting
{
    public interface ICastProvider : IDisposable
    {
        ProviderId Id { get; }

        CastProviderCapabilities Capabilities { get; }

        IDeviceDiscovery Discovery { get; }

        IPlaybackSession CreateSession(CastDeviceDescriptor device);
    }
}
