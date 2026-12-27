using KlangHub.Application;
using KlangHub.Application.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace KlangHub.Rest
{
    public static class RestApiHandler
    {
        private static readonly string errorBadRequest = RestPayload.Error("400 Bad Request", "1");
        private static readonly string errorForbidden = RestPayload.Error("403 Forbidden", "4", "Web pages may not control the speakers");
        private static readonly string errorNotSupported = RestPayload.Error("400 Bad Request", "2", "Action not supported");
        private static readonly string errorDeviceNotFound = RestPayload.Error("404 Not Found", "3", "Device not found");
        private static readonly string errorSceneNotFound = RestPayload.Error("404 Not Found", "5", "Scene not found");
        private static readonly string errorWrongVolume = RestPayload.Error("400 Bad Request", "3", "Volume should be an integer between 0 and 100 (/volume/<device>/<volume>)");

        public static void Process(Socket socket, string request, IDevices devices, ILogger logger, Action restartRecording,
            Func<IDevice, IPlaybackSession> resolveSession, KlangHub.Comfort.IRoomsRemote? remote = null)
        {
            if (request == null || socket == null)
                return;

            string response;
            try
            {
                if (!RestCaller.MayControlTheSpeakers(request))
                {
                    logger.Log("RestApiHandler: refused - the request comes from a web page, not from this computer's own tools.");
                    socket.Send(RestPayload.Http("403 Forbidden", errorForbidden));
                    return;
                }

                var req = request.Split('\r');
                if (req.Length == 0)
                    return;

                var requestAction = req[0].Split(' ');
                if (requestAction.Length < 2 || string.IsNullOrEmpty(requestAction[1]))
                    return;

                var action = WebUtility.UrlDecode(requestAction[1].ToLowerInvariant());
                logger.Log($"RestApiHandler: {action}");
                if (action.StartsWith("/start"))
                    response = Start(action.Replace("/start", ""), devices, resolveSession);
                else if (action.StartsWith("/stop"))
                    response = Stop(action.Replace("/stop", ""), devices, resolveSession);
                else if (action.StartsWith("/volume"))
                    response = Volume(action.Replace("/volume", ""), devices, resolveSession);
                else if (action.StartsWith("/togglemute"))
                    response = ToggleMute(action.Replace("/togglemute", ""), devices, resolveSession);
                else if (action.StartsWith("/list"))
                    response = List(devices);
                else if (action.StartsWith("/scene/") && remote != null)
                    response = remote.StartScene(action["/scene/".Length..]) ? RestPayload.Done(action) : errorSceneNotFound;
                else if (action.StartsWith("/sleep/") && remote != null && int.TryParse(action["/sleep/".Length..], out var minutes) && minutes is >= 0 and <= 600)
                {
                    remote.Sleep(minutes);
                    response = RestPayload.Done(action);
                }
                else if (action.StartsWith("/restartrecording"))
                    response = RestartRecording(restartRecording);
                else
                    response = errorNotSupported;

                socket.Send(RestPayload.Http(ok: !response.StartsWith("{\"errors"), response));
            }
            catch (Exception ex)
            {
                logger.Log(ex.Message);
                socket.Send(RestPayload.Http(ok: false, errorBadRequest));
            }
        }

        private static string RestartRecording(Action restartRecording)
        {
            restartRecording?.Invoke();
            return RestPayload.Done("/restartrecording");
        }

        private static string List(IDevices devices)
        {
            return RestPayload.DeviceList(devices.GetDeviceList().Select(device => new RestDevice(
                device.GetFriendlyName(),
                device.GetDeviceState().ToString(),
                device.GetVolumeLevel().ToString(),
                device.GetHost(),
                device.GetPort().ToString(),
                device.IsGroup().ToString())));
        }

        private static string ToggleMute(string action, IDevices devices, Func<IDevice, IPlaybackSession> resolveSession)
        {
            if (string.IsNullOrEmpty(action.Replace("/", "")))
            {
                foreach (var device in devices.GetDeviceList())
                    Control(device, resolveSession, s => s.SetMuted(!s.Volume.Muted), d => d.VolumeMute());
            }
            else
            {
                var device = GetDevice(devices, action);
                if (device == null)
                    return errorDeviceNotFound;

                Control(device, resolveSession, s => s.SetMuted(!s.Volume.Muted), d => d.VolumeMute());
            }

            return RestPayload.Done("/togglemute" + action);
        }

        private static string Volume(string action, IDevices devices, Func<IDevice, IPlaybackSession> resolveSession)
        {
            var device = GetDevice(devices, action);
            if (device == null)
                return errorDeviceNotFound;

            var deviceVolume = action.Split('/')?.Length > 2 ? action.Split('/')[2] : null;
            if (string.IsNullOrEmpty(deviceVolume))
                return errorWrongVolume;

            if (!int.TryParse(deviceVolume, out int level))
                return errorWrongVolume;

            if (level < 0 || level > 100)
                return errorWrongVolume;

            level = Math.Min(level, Classes.SpeakerPrefs.GetMaxVolume(device.GetDeviceId()));
            Control(device, resolveSession, s => s.SetVolume(level / 100.0f), d => d.VolumeSet(level / 100.0f));

            return RestPayload.Done("/volume" + action);
        }

        private static string Stop(string action, IDevices devices, Func<IDevice, IPlaybackSession> resolveSession)
        {
            if (string.IsNullOrEmpty(action.Replace("/", "")))
            {
                foreach (var device in devices.GetDeviceList())
                    Control(device, resolveSession, s => s.Stop(), d => d.Stop(true));
            }
            else
            {
                var device = GetDevice(devices, action);
                if (device == null)
                    return errorDeviceNotFound;

                Control(device, resolveSession, s => s.Stop(), d => d.Stop(true));
            }

            return RestPayload.Done("/stop" + action);
        }

        private static string Start(string action, IDevices devices, Func<IDevice, IPlaybackSession> resolveSession)
        {
            if (string.IsNullOrEmpty(action.Replace("/", "")))
            {
                foreach (var device in devices.GetDeviceList())
                    Control(device, resolveSession, s => s.TogglePlayStop(), d => d.OnClickPlayStop());
            }
            else
            {
                var device = GetDevice(devices, action);
                if (device == null)
                    return errorDeviceNotFound;

                Control(device, resolveSession, s => s.TogglePlayStop(), d => d.OnClickPlayStop());
            }

            return RestPayload.Done("/start" + action);
        }

        private static void Control(IDevice device, Func<IDevice, IPlaybackSession> resolveSession,
            Func<IPlaybackSession, Task> viaSession, Action<IDevice> viaDevice)
        {
            if (resolveSession == null) { viaDevice(device); return; }
            var session = resolveSession(device);
            if (session != null) _ = viaSession(session);
        }

        private static IDevice? GetDevice(IDevices devices, string action)
        {
            if (action.IndexOf("/") != 0)
                return null;

            var deviceName = action.Split('/')?.Length > 0 ? action.Split('/')[1] : null;
            if (string.IsNullOrEmpty(deviceName))
                return null;

            var deviceList = devices.GetDeviceList();
            foreach (var device in deviceList)
            {
                if (device.GetFriendlyName().ToLowerInvariant() == deviceName)
                    return device;
            }

            return null;
        }
    }
}
