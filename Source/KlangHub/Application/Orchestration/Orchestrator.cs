using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using KlangHub.Classes;
using KlangHub.Platform.Audio;
using KlangHub.Application.Interfaces;
using KlangHub.Streaming.Interfaces;
using KlangHub.Rest;

namespace KlangHub.Application.Orchestration
{
    public sealed class Orchestrator
    {
        private readonly IDevices devices;
        private readonly IStreamingRequestsListener streamingRequestListener;
        private readonly ICastProvider castProvider;
        private readonly IDeviceStatusTimer deviceStatusTimer;
        private readonly ILogger logger;
        private readonly TasksToCancel taskList = new TasksToCancel();
        private readonly RestApi restApi = new RestApi();

        public event Action<IDevice>? DeviceAdded;
        public event Action<IDevice>? DeviceRemoved;

        private readonly ChromecastAudioSink chromecastSink;
        private readonly IAudioSink[] audioSinks;
        private string streamTitle = Properties.Strings.ChromeCast_StreamTitle;
        private bool autoRestart = false;

        public Orchestrator(IDevices devicesIn, IStreamingRequestsListener streamingRequestListenerIn,
            ICastProvider castProviderIn, IDeviceStatusTimer deviceStatusTimerIn, ILogger loggerIn)
        {
            devices = devicesIn;
            streamingRequestListener = streamingRequestListenerIn;
            castProvider = castProviderIn;
            deviceStatusTimer = deviceStatusTimerIn;
            logger = loggerIn;
            chromecastSink = new ChromecastAudioSink(devicesIn, loggerIn);
            audioSinks = new IAudioSink[] { chromecastSink };
            devices.SetCallback(RaiseDeviceAdded);
            devices.SetRemoveCallback(RaiseDeviceRemoved);
        }

        private void RaiseDeviceAdded(IDevice device) => DeviceAdded?.Invoke(device);

        private void RaiseDeviceRemoved(IDevice device) => DeviceRemoved?.Invoke(device);

        public void TogglePlayStop(CastDeviceDescriptor descriptor)
        {
            try
            {
                castProvider.CreateSession(descriptor).TogglePlayStop();
            }
            catch (InvalidOperationException ex)
            {
                logger.Log(ex, "Orchestrator.TogglePlayStop");
            }
        }

        public void RequestDeviceStatus(IDevice deviceIn)
        {
            if (castProvider != null && deviceIn is IPlaybackSession playbackSession)
                castProvider.CreateSession(playbackSession.Device).RequestStatus();
            else
                deviceIn.OnGetStatus();
        }

        public IPlaybackSession ResolveSession(IDevice device)
        {
            if (castProvider == null || !(device is IPlaybackSession playbackSession))
                return null!;
            try { return castProvider.CreateSession(playbackSession.Device); }
            catch (InvalidOperationException) { return null!; }
        }

        public void StartStatusPolling()
        {
            deviceStatusTimer.StartPollingDevice(devices.OnGetStatus);
        }

        public void StartRestApi(Action restartRecording)
        {
            StartTask(() =>
            {
                restApi.StartListening(
                    (socket, req, devs, log, restart) => RestApiHandler.Process(socket, req, devs, log, restart, ResolveSession),
                    logger, devices, restartRecording);
            });
        }

        public void Start(Action restartRecording)
        {
            ScanForDevices();
            StartStatusPolling();
            var ipAddress = Network.GetIp4Address();
            if (ipAddress == null)
            {
                logger.Log(Properties.Strings.MessageBox_NoIPAddress);
                return;
            }
            StartStreamingListener(ipAddress);
            StartRestApi(restartRecording);
        }

        public void OnStreamingRequestConnect(Socket socketIn, string httpRequestIn)
            => chromecastSink.AcceptStreamingConnection(socketIn, httpRequestIn);

        public void OnRecordingDataAvailable(AudioFrame frame)
        {
            foreach (var sink in audioSinks)
                sink.Write(frame);
        }

        public void ClearMp3Buffer() => chromecastSink.ClearEncoder();

        public void SetStreamFormat(SupportedStreamFormat formatIn) => chromecastSink.SetStreamFormat(formatIn);

        public void SetLagThreshold(int lagThresholdIn) => chromecastSink.SetLagThreshold(lagThresholdIn);

        public SupportedStreamFormat GetStreamFormat() => chromecastSink.StreamFormat;

        public void ScanForDevices()
        {
            if (devices == null || castProvider == null)
                return;

            devices.ForgetDiscoveryThrottle();
            castProvider.Discovery.Start();
        }

        public void StartStreamingListener(IPAddress ipAddress)
        {
            StartTask(() =>
            {
                streamingRequestListener.StartListening(ipAddress, OnStreamingRequestConnect, logger);
            });
        }

        public void ChangeIPAddressUsed(IPAddress ipAddressIn)
        {
            if (devices == null || streamingRequestListener == null)
                return;

            logger.Log($"Change IP4 address: {ipAddressIn}");
            devices.Stop();
            streamingRequestListener.StopListening();
            ScanForDevices();
            StartTask(() =>
            {
                streamingRequestListener.StartListening(ipAddressIn, OnStreamingRequestConnect, logger);
            });
            var cancellationTokenSource = new CancellationTokenSource();
            StartTask(() =>
            {
                Task.Delay(2500).Wait();

                if (cancellationTokenSource.IsCancellationRequested)
                    return;

                devices.Start();
            }, cancellationTokenSource);
        }

        public string GetStreamingUrl()
        {
            if (streamingRequestListener == null)
                return null!;

            return streamingRequestListener.GetStreamimgUrl();
        }

        public string GetStreamTitle() => streamTitle;

        public string GetArtworkUrl()
        {
            var baseUrl = GetStreamingUrl();
            if (string.IsNullOrEmpty(baseUrl))
                return string.Empty;

            var lang = Classes.ArtworkRenderer.Culture.TwoLetterISOLanguageName;
            var path = "artwork.png?" + Streaming.ArtworkHttp.SecretQuery + "&lang=" + lang;

            var cover = Platform.NowPlaying.CurrentCover.Fingerprint;
            if (!string.IsNullOrEmpty(cover))
                path += "&cover=" + cover;
            return baseUrl.EndsWith("/") ? baseUrl + path : baseUrl + "/" + path;
        }

        public void SetStreamTitle(string title) => streamTitle = title;

        public bool GetAutoRestart() => autoRestart;

        public void SetAutoRestart(bool autoRestartIn) => autoRestart = autoRestartIn;

        public void StartTask(Action action, CancellationTokenSource? cancellationTokenSource = null)
        {
            taskList.Add(action, cancellationTokenSource);
        }

        public void StopAndDisposeStreaming()
        {
            restApi.Dispose();
            streamingRequestListener?.StopListening();
            streamingRequestListener?.Dispose();
            chromecastSink.DisposeEncoder();
        }

        public void DisposeTaskList()
        {
            taskList?.Dispose();
        }
    }
}
