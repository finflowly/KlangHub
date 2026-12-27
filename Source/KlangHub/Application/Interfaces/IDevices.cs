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
        void AddStreamingConnection(Socket socket, string httpRequest, SupportedStreamFormat streamFormat);
        void OnGetStatus();

        void SendStageUpdate(KlangHub.Core.NowPlaying.StageUpdate update);
        void OnRecordingDataAvailable(byte[] dataToSend, AudioFormat format, int reduceLagThreshold, SupportedStreamFormat streamFormat);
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
