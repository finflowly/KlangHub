using System;
using System.Collections.Generic;
using System.Globalization;
using KlangHub.Core.Casting;
using KlangHub.Discover;

namespace KlangHub.Application
{
    public static class DeviceFacts
    {
        public static IReadOnlyList<DeviceFact> For(DiscoveredDevice? device)
        {
            var facts = new List<DeviceFact>();
            if (device == null)
                return facts;

            var txt = CastTxt.Parse(device.Headers);
            var eureka = device.Eureka;
            var info = eureka?.DeviceInfo;

            string? Txt(string key) => txt.TryGetValue(key, out var v) && v.Length != 0 ? v : null;
            void Add(DeviceFactKind kind, string? value)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    facts.Add(new DeviceFact(kind, value!.Trim()));
            }

            Add(DeviceFactKind.Type, device.IsGroup
                ? DeviceFact.TypeGroup
                : CastCapabilities.Has(Txt("ca"), CastCapability.VideoOut)
                    ? DeviceFact.TypeTelevision
                    : DeviceFact.TypeSpeaker);

            Add(DeviceFactKind.Model, device.ModelName ?? Txt("md"));
            Add(DeviceFactKind.Manufacturer, info?.Manufacturer);

            Add(DeviceFactKind.Firmware,
                eureka?.Cast_build_revision ?? eureka?.BuildInfo?.Cast_build_revision ?? eureka?.Build_version);
            Add(DeviceFactKind.CastProtocol, Txt("ve"));

            Add(DeviceFactKind.AudioFormats, "WAV/LPCM · FLAC · MP3 · AAC · Opus · Vorbis");

            if (info?.Capabilities != null)
            {
                Add(DeviceFactKind.HiResAudio, info.Capabilities.Hi_res_audio_supported ? DeviceFact.Yes : DeviceFact.No);
                Add(DeviceFactKind.Multiroom, info.Capabilities.Multizone_supported ? DeviceFact.Yes : DeviceFact.No);
            }

            var ssid = eureka?.Ssid ?? eureka?.Wifi?.Ssid;
            bool wired = (eureka?.Ethernet_connected ?? false) || (eureka?.Net?.Ethernet_connected ?? false);
            Add(DeviceFactKind.Network, wired ? DeviceFact.Ethernet : ssid);
            int signal = eureka?.Signal_level ?? eureka?.Wifi?.Signal_level ?? 0;
            if (!wired && signal != 0)
                Add(DeviceFactKind.Signal, signal.ToString(CultureInfo.InvariantCulture) + " dBm");

            Add(DeviceFactKind.Address, $"{device.IPAddress}:{device.Port}");
            Add(DeviceFactKind.MacAddress, RealMac(device.MACAddress) ?? RealMac(eureka?.Mac_address) ?? RealMac(info?.Mac_address));
            Add(DeviceFactKind.Serial, eureka?.Ssdp_udn ?? info?.Ssdp_udn ?? Txt("id"));
            Add(DeviceFactKind.Language, eureka?.Locale ?? eureka?.Settings?.Locale);

            double uptime = eureka?.Uptime ?? info?.Uptime ?? 0;
            if (uptime > 0)
                Add(DeviceFactKind.Uptime, uptime.ToString("F0", CultureInfo.InvariantCulture));

            if (eureka != null)
            {
                Add(DeviceFactKind.UpdatePending, eureka.Has_update ? DeviceFact.Yes : DeviceFact.No);
                Add(DeviceFactKind.ReleaseTrack, eureka.Release_track ?? eureka.BuildInfo?.Release_track);
            }

            Add(DeviceFactKind.Activity, Txt("rs"));
            return facts;
        }

        private static string? RealMac(string? mac)
            => string.IsNullOrWhiteSpace(mac) || mac!.Replace(":", "").Replace("-", "").TrimStart('0').Length == 0
                ? null
                : mac.Trim();
    }
}
