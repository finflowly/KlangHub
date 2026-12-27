using System;

namespace KlangHub.Core.Casting
{
    public interface IDeviceDiscovery : IDisposable
    {
        event EventHandler<CastDeviceDescriptor> DeviceDiscovered;

        void Start();
        void Stop();
    }
}
