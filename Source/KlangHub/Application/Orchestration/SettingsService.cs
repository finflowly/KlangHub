using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using KlangHub.Classes;
using KlangHub.Application.Interfaces;
using KlangHub.Discover;
using KlangHub.Core.Models;

namespace KlangHub.Application.Orchestration
{
    public sealed class SettingsService
    {
        private UserSettings settings = new UserSettings();
        private readonly ILogger logger;

        public SettingsService(ILogger loggerIn)
        {
            logger = loggerIn;
        }

        public UserSettings Settings => settings;

        public void Upgrade()
        {
            try
            {
                var own = System.Configuration.ConfigurationManager.OpenExeConfiguration(
                    System.Configuration.ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath;
                var from = SettingsAdoption.Adopt(own);
                if (from != null)
                    logger.Log($"Settings taken over from {from}.");
            }
            catch (Exception ex)
            {
                logger.Log(ex, "SettingsService.Upgrade");
            }

            if (!settings.Upgraded ?? true)
            {
                settings.Upgrade();
                settings.Upgraded = true;
            }

            var before = settings.Generation ?? 0;
            if (before >= SettingsAdoption.Generation)
                return;

            settings.StreamFormat = SettingsAdoption.FormatAfterUpgrade(settings.StreamFormat, before);
            settings.Generation = SettingsAdoption.Generation;
            settings.Save();
        }

        public void Save() => settings.Save();

        public Platform.NowPlaying.NowPlayingOptions GetNowPlayingOptions() => new()
        {
            UseFileTags = settings.ReadFileTags ?? true,
            UseSystemMediaControls = settings.ReadWindowsNowPlaying ?? true,
            NowPlayingFilePath = settings.NowPlayingFilePath ?? string.Empty
        };

        public void MergeDiscoveredHosts(IDevices devices)
        {
            var discoveredDevices = settings.ChromecastDiscoveredDevices ?? new List<DiscoveredDevice>();

            discoveredDevices = RemoveOldEntries(discoveredDevices);

            foreach (var host in devices.GetHosts())
            {
                if (host.IsGroup)
                {
                    var discoveredDevice = discoveredDevices.Where(x => x.Id == host.Id);
                    if (!discoveredDevice.Any())
                    {
                        discoveredDevices.Add(host);
                    }
                    else
                    {
                        if (host.DeviceState == Communication.DeviceState.ConnectError)
                        {
                            discoveredDevices.Remove(discoveredDevice.First());
                        }
                        else
                        {
                            discoveredDevice.First().Name = host.Name;
                            discoveredDevice.First().IPAddress = host.IPAddress;
                            discoveredDevice.First().Port = host.Port;
                            discoveredDevice.First().DeviceState = host.DeviceState;
                        }
                    }
                }
                else
                {
                    var discoveredDevice = discoveredDevices.Where(x => x.MACAddress == host.MACAddress);
                    if (!discoveredDevice.Any())
                    {
                        discoveredDevices.Add(host);
                    }
                    else
                    {
                        discoveredDevice.First().DeviceState = host.DeviceState;
                    }
                }
            }
            settings.ChromecastDiscoveredDevices = discoveredDevices;
        }

        public void StartDeviceChecks(IDevices devices, Action<Action, CancellationTokenSource?> startTask)
        {
            if (settings.ChromecastDiscoveredDevices == null)
                return;

            settings.ChromecastDiscoveredDevices = RemoveOldEntries(settings.ChromecastDiscoveredDevices);
            for (int i = 0; i < settings.ChromecastDiscoveredDevices.Count; i++)
            {
                startTask(DeviceInformation.CheckDeviceIsOn(settings.ChromecastDiscoveredDevices[i], devices.OnDeviceAvailable, logger), null);
            }
        }

        public bool WasPlaying(DiscoveredDevice discoveredDevice)
        {
            if (settings.ChromecastDiscoveredDevices == null)
                return false;

            for (int i = 0; i < settings.ChromecastDiscoveredDevices.Count; i++)
            {
                if (settings.ChromecastDiscoveredDevices[i].Port == discoveredDevice.Port &&
                    settings.ChromecastDiscoveredDevices[i].Name == discoveredDevice.Name)
                {
                    return settings.ChromecastDiscoveredDevices[i].DeviceState == Communication.DeviceState.Playing ||
                        settings.ChromecastDiscoveredDevices[i].DeviceState == Communication.DeviceState.Buffering ||
                        settings.ChromecastDiscoveredDevices[i].DeviceState == Communication.DeviceState.LoadingMedia;
                }
            }

            return false;
        }

        private static List<DiscoveredDevice> RemoveOldEntries(List<DiscoveredDevice> discoveredDevices)
        {
            return discoveredDevices.Where(
                x => (x.IsGroup && !string.IsNullOrEmpty(x.Id)) || (!x.IsGroup && !string.IsNullOrEmpty(x.MACAddress))).ToList();
        }
    }
}
