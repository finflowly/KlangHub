using System;
using System.Net.Sockets;
using KlangHub.Application.Interfaces;
using System.Collections.Generic;
using KlangHub.Classes;
using KlangHub.Discover;

namespace KlangHub.Application
{
    public interface IDevices
    {
        IDevice? AddStreamingConnection(Socket socket, string httpRequest, Func<IDevice, SupportedStreamFormat> formatFor);
        int ExtraBufferInSeconds { get; }
        void OnGetStatus();

        void SendStageUpdate(KlangHub.Core.NowPlaying.StageUpdate update);
        void OnDeviceAvailable(DiscoveredDevice discoveredDevice);
        void VolumeUp();
        void VolumeDown();
        void VolumeMute();
        void Start();
        void Stop(bool changeUserMode = false);
        void SetSettings(UserSettings settings);
        void SetCallback(Action<Device> onAddDeviceCallbackIn);

        void ForgetDiscoveryThrottle();
        void SetRemoveCallback(Action<IDevice> onRemoveDeviceCallbackIn);
        void Dispose();
        void SetDependencies(IMainForm mainFormIn, IApplicationLogic applicationLogicIn);
        List<DiscoveredDevice> GetHosts();
        void SetExtraBufferInSeconds(int bufferInSeconds);
        void AutoMute(bool mute);
        List<IDevice> GetDeviceList();
        void SetIgnoreIpAddresses(string ignoreIpAddressesDevicesIn);
    }
}
