using System;
using System.Net;
using System.Linq;
using System.Collections.Generic;
using System.Net.Sockets;
using NAudio.Wave;
using KlangHub.Communication;
using KlangHub.Classes;
using KlangHub.Application.Interfaces;
using KlangHub.Discover;

namespace KlangHub.Application
{
    public class Devices : IDevices
    {
        private readonly List<IDevice> deviceList = new List<IDevice>();
        private Action<Device>? onAddDeviceCallback;
        private Action<IDevice>? onRemoveDeviceCallback;
        private bool AutoStart;
        private bool StartLastUsedDevices;
        private IMainForm mainForm = null!;
        private IApplicationLogic applicationLogic = null!;
        private readonly ApplicationBuffer applicationBuffer = new ApplicationBuffer();
        private readonly ILogger logger = null!;
        private bool isMuted;
        private List<string> ignoreIpAddresses = null!;

        private readonly DiscoveryThrottle discoveryThrottle = new();

        public Devices()
        {

        }

        public Devices(Logger loggerIn)
        {
            logger = loggerIn;
        }

        public void OnDeviceAvailable(DiscoveredDevice discoveredDevice)
        {
            if (deviceList == null || discoveredDevice == null)
                return;

            if (discoveredDevice.Port == 0 || discoveredDevice.Port == 10001)
            {
                logger?.Log($"Discovery: ignoring '{discoveredDevice.Name}' ({discoveredDevice.IPAddress}) - port {discoveredDevice.Port}.");
                return;
            }

            if (ignoreIpAddresses.Contains(discoveredDevice.IPAddress))
                return;

            if (!discoveredDevice.AddedByDeviceInfo && !discoveredDevice.IsGroup)
            {
                var fingerprint = $"{discoveredDevice.IPAddress}:{discoveredDevice.Port}|" +
                                  CastTxt.IdentityFingerprint(discoveredDevice.Headers);
                var key = !string.IsNullOrEmpty(discoveredDevice.Id)
                    ? discoveredDevice.Id
                    : $"{discoveredDevice.IPAddress}:{discoveredDevice.Port}";
                if (!discoveryThrottle.ShouldAct(key, fingerprint))
                    return;

                logger?.Log($"Discovery: '{discoveredDevice.Name}' ({discoveredDevice.IPAddress}) - fetching eureka_info.");
                var mdnsId = discoveredDevice.Id;
                var mdnsTxt = discoveredDevice.Headers;
                applicationLogic.StartTask(DeviceInformation.GetDeviceInformation(
                    discoveredDevice, e => SetDeviceInformation(e, mdnsId, mdnsTxt), () => AddFromMdnsFallback(discoveredDevice), logger!));
            }
            else
            {
                lock(deviceList)
                {
                    var existingDevice = GetDevice(discoveredDevice);
                    if (existingDevice == null)
                    {
                        var newDevice = new Device(logger, applicationLogic);
                        newDevice.Initialize(discoveredDevice, e => SetDeviceInformation(e), StopGroup, applicationLogic.StartTask, IsGroupStatusBlank, AutoMute);
                        deviceList.Add(newDevice);
                        logger?.Log($"Device added: '{discoveredDevice.Name}' ({discoveredDevice.IPAddress}:{discoveredDevice.Port}){(discoveredDevice.IsGroup ? " [group]" : string.Empty)}.");
                        onAddDeviceCallback?.Invoke(newDevice);

                        var wasPlaying = applicationLogic.WasPlaying(discoveredDevice);
                        if ((AutoStart && !newDevice.IsGroup()) || (StartLastUsedDevices && wasPlaying))
                            newDevice.ResumePlaying();
                    }
                    else
                    {
                        if (string.IsNullOrEmpty(discoveredDevice.Id))
                            discoveredDevice.Id = existingDevice.GetDiscoveredDevice()?.Id!;
                        existingDevice.Initialize(discoveredDevice, e => SetDeviceInformation(e), StopGroup, applicationLogic.StartTask, IsGroupStatusBlank, AutoMute);
                    }
                }
            }
        }

        public void ForgetDiscoveryThrottle() => discoveryThrottle.ForgetAll();

        private void StopGroup(IDevice deviceIn)
        {
            if (deviceIn == null)
                return;

            if (deviceIn.IsGroup())
            {
                StopGroupDevices(deviceIn);
            }
            else
            {
                StopGroups(deviceIn, true);
            }
        }

        private void StopGroups(IDevice deviceIn, bool change)
        {
            if (deviceList == null || deviceIn == null)
                return;

            var eurekaIn = deviceIn.GetEureka();
            if (eurekaIn == null || eurekaIn?.Multizone?.Groups == null)
                return;

            foreach (var group in eurekaIn.Multizone.Groups)
            {
                foreach (var device in deviceList)
                {
                    if (group.Name == device.GetFriendlyName())
                    {
                        device.Stop(true && change);
                    }
                }
            }
        }

        private void StopGroupDevices(IDevice deviceIn)
        {
            if (deviceList == null || deviceIn == null)
                return;

            foreach (var device in deviceList)
            {
                var deviceEureka = device.GetEureka();
                if (deviceEureka == null || deviceEureka?.Multizone?.Groups == null)
                    continue;

                foreach (var group in deviceEureka.Multizone.Groups)
                {
                    if (group.Name == deviceIn.GetFriendlyName())
                    {
                        device.Stop(false);
                        StopGroups(device, false);
                    }
                }
            }
        }

        private IDevice? GetDevice(DiscoveredDevice discoveredDevice)
        {
            if (discoveredDevice == null)
                return null;

            if (discoveredDevice.IsGroup)
                return deviceList.FirstOrDefault(d => d.GetDiscoveredDevice()?.Id == discoveredDevice.Id);

            var mac = discoveredDevice.Eureka?.GetMacAddress();
            if (HasRealMac(mac))
                return deviceList.FirstOrDefault(d =>
                {
                    var dmac = d.GetDiscoveredDevice()?.Eureka?.GetMacAddress();
                    return HasRealMac(dmac) && dmac == mac;
                });
            if (!string.IsNullOrEmpty(discoveredDevice.Id))
            {
                var byId = deviceList.FirstOrDefault(d => !d.IsGroup()
                    && SameStableId(d.GetDiscoveredDevice(), discoveredDevice));
                if (byId != null)
                    return byId;
            }

            return deviceList.FirstOrDefault(d => SamePlaceholderEndpoint(d.GetDiscoveredDevice(), discoveredDevice));
        }

        internal static bool HasRealMac(string? mac) =>
            !string.IsNullOrEmpty(mac) && mac != "00:00:00:00:00:00";

        internal static bool SamePlaceholderEndpoint(DiscoveredDevice? existing, DiscoveredDevice? incoming) =>
            existing != null && incoming != null
            && existing.IPAddress == incoming.IPAddress
            && existing.Port == incoming.Port;

        internal static bool SameStableId(DiscoveredDevice? existing, DiscoveredDevice? incoming) =>
            existing != null && incoming != null
            && !string.IsNullOrEmpty(incoming.Id)
            && existing.Id == incoming.Id;

        private void SetDeviceInformation(DeviceEureka eurekaIn, string? mdnsId = null, string? mdnsTxt = null)
        {
            logger?.Log($"eureka: name='{eurekaIn?.GetName()}' ip={eurekaIn?.GetIpAddress()} mac={eurekaIn?.GetMacAddress()} id={mdnsId}");
            var discoveredDevice = new DiscoveredDevice
            {
                IPAddress = eurekaIn!.GetIpAddress(),
                MACAddress = eurekaIn.GetMacAddress(),
                Name = eurekaIn.GetName(),
                Port = 8009,
                Protocol = "",
                Usn = null!,
                IsGroup = false,
                AddedByDeviceInfo = true,
                Id = mdnsId!,
                Eureka = eurekaIn
            };

            if (!string.IsNullOrEmpty(mdnsTxt) && mdnsTxt!.IndexOf("Google Cast Group", StringComparison.OrdinalIgnoreCase) < 0)
                discoveredDevice.Headers = mdnsTxt;

            OnDeviceAvailable(discoveredDevice);
        }

        private void AddFromMdnsFallback(DiscoveredDevice discoveredDevice)
        {
            if (discoveredDevice == null || string.IsNullOrEmpty(discoveredDevice.IPAddress))
                return;

            logger?.Log($"Adding '{discoveredDevice.Name}' ({discoveredDevice.IPAddress}) from mDNS - no eureka_info.");
            SetDeviceInformation(new DeviceEureka { Name = discoveredDevice.Name, Ip_address = discoveredDevice.IPAddress },
                discoveredDevice.Id, discoveredDevice.Headers);
        }

        public void VolumeUp()
        {
            if (deviceList == null)
                return;

            foreach (var device in deviceList)
            {
                device.VolumeUp();
            }
        }

        public void VolumeDown()
        {
            if (deviceList == null)
                return;

            foreach (var device in deviceList)
            {
                device.VolumeDown();
            }
        }

        public void VolumeMute()
        {
            if (deviceList == null)
                return;

            foreach (var device in deviceList)
            {
                device.VolumeMute();
            }
        }

        public void Stop(bool changeUserMode = false)
        {
            if (deviceList == null || applicationBuffer == null)
                return;

            foreach (var device in deviceList)
            {
                device.Stop(changeUserMode);
            }
            applicationBuffer.ClearBuffer();
        }

        public void Start()
        {
            if (deviceList == null)
                return;

            foreach (var device in deviceList)
            {
                device.Start();
            }
        }

        public void AddStreamingConnection(Socket socket, string httpRequest, SupportedStreamFormat streamFormatIn)
        {
            if (deviceList == null || socket == null || applicationBuffer == null)
                return;

            var remoteAddress = ((IPEndPoint)socket.RemoteEndPoint!).Address.ToString();
            foreach (var device in deviceList)
            {
                if (device.AddStreamingConnection(remoteAddress, socket, streamFormatIn))
                {
                    applicationBuffer.SendStartupBuffer(device, streamFormatIn);
                    break;
                }
            }
        }

        public void OnRecordingDataAvailable(byte[] dataToSend, AudioFormat format, int reduceLagThreshold, SupportedStreamFormat streamFormat)
        {
            if (deviceList == null || dataToSend == null || applicationBuffer == null)
                return;

            if (applicationBuffer.IsStartBufferSend())
            {
                foreach (var device in deviceList)
                {
                    device.OnRecordingDataAvailable(dataToSend, format, reduceLagThreshold, streamFormat);
                }
            }

            applicationBuffer.AddToBuffer(dataToSend, format, reduceLagThreshold, streamFormat);
        }

        public void OnGetStatus()
        {
            if (deviceList == null)
                return;

            try
            {
                lock(deviceList)
                {
                    for (int i = deviceList.Count - 1; i >= 0; i--)
                    {
                        if (deviceList[i].GetDeviceState() == DeviceState.Disposed)
                        {
                            onRemoveDeviceCallback?.Invoke(deviceList[i]);
                            deviceList.RemoveAt(i);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Log(ex, "Devices.OnGetStatus");
            }

            IDevice[] snapshot;
            lock (deviceList)
            {
                snapshot = deviceList.ToArray();
            }

            foreach (var device in snapshot)
            {
                device.OnGetStatus();
            }
        }

        public void SendStageUpdate(KlangHub.Core.NowPlaying.StageUpdate update)
        {
            if (deviceList == null || update == null)
                return;

            try
            {
                IDevice[] snapshot;
                lock (deviceList)
                {
                    snapshot = deviceList.ToArray();
                }

                foreach (var device in snapshot)
                {
                    device.SendStageUpdate(update);
                }
            }
            catch (Exception ex)
            {
                logger.Log(ex, "Devices.SendStageUpdate");
            }
        }

        public void SetSettings(UserSettings settingsIn)
        {
            if (settingsIn == null)
                return;

            AutoStart = settingsIn.AutoStartDevices ?? false;
            StartLastUsedDevices = settingsIn.StartLastUsedDevices ?? false;
            applicationBuffer.SetExtraBufferInSeconds(settingsIn.ExtraBufferInSeconds ?? KlangHub.Core.Models.RecommendedDefaults.ExtraBufferSeconds);
        }

        public void Dispose()
        {
            if (deviceList == null)
                return;

            try
            {
                Stop(true);
                for (int i = deviceList.Count - 1; i >= 0; i--)
                {
                    var device = deviceList[i];
                    device?.SetDeviceState(DeviceState.Disposed);
                    device?.Dispose();
                }
                deviceList.Clear();
            }
            catch (Exception)
            {
            }
        }

        public void SetCallback(Action<Device> onAddDeviceCallbackIn)
        {
            onAddDeviceCallback = onAddDeviceCallbackIn;
        }

        public void SetRemoveCallback(Action<IDevice> onRemoveDeviceCallbackIn)
        {
            onRemoveDeviceCallback = onRemoveDeviceCallbackIn;
        }

        public void SetDependencies(IMainForm mainFormIn, IApplicationLogic applicationLogicIn)
        {
            mainForm = mainFormIn;
            applicationLogic = applicationLogicIn;
        }

        public List<DiscoveredDevice> GetHosts()
        {
            if (deviceList == null)
                return new List<DiscoveredDevice>();

            var hosts = new List<DiscoveredDevice>();
            foreach (var device in deviceList)
            {
                hosts.Add(device.GetDiscoveredDevice());
            }
            return hosts;
        }

        public void SetExtraBufferInSeconds(int bufferInSeconds)
        {
            applicationBuffer.SetExtraBufferInSeconds(bufferInSeconds);
        }

        private bool IsGroupStatusBlank(IDevice deviceIn)
        {
            if (deviceList == null || deviceIn == null)
                return true;

            foreach (var device in deviceList)
            {
                var eureka = device.GetEureka();
                if (eureka == null || eureka?.Multizone?.Groups == null)
                    return true;

                foreach (var group in eureka.Multizone.Groups)
                {
                    if (group.Name == deviceIn.GetFriendlyName())
                    {
                        var statusText = device.GetStatusText();
                        if (!device.IsStatusTextBlankCheck(statusText))
                            return false;
                    }
                }
            }

            return true;
        }

        public void AutoMute(bool playing)
        {
            applicationLogic.StartTask(() =>
            {
                if (mainForm.GetAutoMute())
                {
                    if (playing)
                    {
                        SystemVolume.Mute(true, mainForm.GetHandle());
                        isMuted = true;
                    }
                    else if (!playing && !IsAnyDevicePlaying() && isMuted)
                    {
                        SystemVolume.Mute(false, mainForm.GetHandle());
                        isMuted = false;
                    }
                }
            });
        }

        private bool IsAnyDevicePlaying()
        {
            foreach (var device in deviceList)
            {
                if (device.GetUserMode() == UserMode.Playing)
                    return true;
            }

            return false;
        }

        public List<IDevice> GetDeviceList()
        {
            return deviceList;
        }

        public void SetIgnoreIpAddresses(string ignoreIpAddressesDevicesIn)
        {
            ignoreIpAddresses = new List<string>();
            if (!string.IsNullOrWhiteSpace(ignoreIpAddressesDevicesIn))
            {
                ignoreIpAddresses.AddRange(ignoreIpAddressesDevicesIn.Split(';'));
            }
        }
    }
}
