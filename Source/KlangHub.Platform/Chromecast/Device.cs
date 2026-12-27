using System;
using System.Linq;
using System.Net.Sockets;
using NAudio.Wave;
using KlangHub.Communication;
using KlangHub.Communication.Classes;
using KlangHub.Streaming.Interfaces;
using KlangHub.Communication.Interfaces;
using KlangHub.Classes;
using KlangHub.Streaming;
using KlangHub.ProtocolBuffer;
using KlangHub.Discover;
using System.Threading.Tasks;
using System.Threading;
using System.Text.Json;
using KlangHub.Platform.Casting.Chromecast;
using KlangHub.Core.Streaming;
using PlaybackState = KlangHub.Core.Casting.PlaybackState;

namespace KlangHub.Application
{
    public class Device : IDevice, IPlaybackSession
    {
        private readonly IDeviceCommunication deviceCommunication;
        private IStreamingConnection? streamingConnection;
        private readonly IDeviceConnection deviceConnection;
        private readonly DiscoveredDevice discoveredDevice;
        private Volume volumeSetting;

        private float? pendingVolume;
        private DateTime pendingVolumeSince;
        private readonly ILogger logger;
        private DateTime lastGetStatus;
        private bool devicePlayedWhenStopped;
        private bool wasPlayingWhenConnectError;
        private DeviceEureka eureka = null!;
        private Action<DeviceEureka> setDeviceInformationCallback = null!;
        private Action<Action, CancellationTokenSource?> startTask = null!;
        private Func<IDevice, bool> isGroupStatusBlank = null!;
        private Action<bool> autoMute = null!;
        private DateTime? lastLoadMessageTime;
        private DateTime? addStreamingConnectionTime;

        private readonly BackoffPolicy reconnectBackoff = new BackoffPolicy(baseSeconds: 15.0, maxSeconds: 60.0);
        private DateTime nextReconnectAttempt = DateTime.MinValue;

        private bool isDisposed;

        delegate void SetDeviceStateCallback(DeviceState state, string? text = null);

        public Device(ILogger loggerIn, ICastHost applicationLogicIn)
        {
            logger = loggerIn;
            deviceConnection = new DeviceConnection(logger);
            deviceCommunication = new DeviceCommunication(applicationLogicIn, logger);
            deviceConnection.SetCallback(GetHost, GetPort, SetDeviceState, OnReceiveMessage, StartTask);
            discoveredDevice = new DiscoveredDevice
            {
                DeviceState = DeviceState.NotConnected
            };
            volumeSetting = new Volume
            {
                controlType = "attenuation",
                level = 0.0f,
                muted = false,
                stepInterval = 0.05f
            };
        }

        public void Initialize(DiscoveredDevice discoveredDeviceIn, Action<DeviceEureka> setDeviceInformationCallbackIn
            , Action<IDevice> stopGroupIn, Action<Action, CancellationTokenSource?> startTaskIn, Func<IDevice, bool> isGroupStatusBlankIn
            , Action<bool> autoMuteIn)
        {
            setDeviceInformationCallback = setDeviceInformationCallbackIn;
            startTask = startTaskIn;
            isGroupStatusBlank = isGroupStatusBlankIn;
            autoMute = autoMuteIn;

            if (discoveredDevice == null || deviceCommunication == null || deviceConnection == null ||
                discoveredDeviceIn == null || setDeviceInformationCallbackIn == null || stopGroupIn == null || isDisposed)
                return;

            var ipChanged = discoveredDevice.IPAddress != discoveredDeviceIn.IPAddress;

            if (ipChanged ||
                discoveredDevice.Name != discoveredDeviceIn.Name ||
                discoveredDevice.Port != discoveredDeviceIn.Port ||
                JsonSerializer.Serialize(discoveredDevice.Eureka?.Multizone?.Groups)
                    != JsonSerializer.Serialize(discoveredDeviceIn.Eureka?.Multizone?.Groups)
               )
            {
                logger.Log($"Discovered device: {discoveredDeviceIn?.Name} {discoveredDeviceIn?.IPAddress}:{discoveredDeviceIn?.Port} {JsonSerializer.Serialize(discoveredDeviceIn?.Eureka?.Multizone?.Groups)} {discoveredDeviceIn?.Id}");
            }

            if (discoveredDeviceIn!.Headers != null) discoveredDevice.Headers = discoveredDeviceIn.Headers;
            if (discoveredDeviceIn.IPAddress != null) discoveredDevice.IPAddress = discoveredDeviceIn.IPAddress;
            if (discoveredDeviceIn.MACAddress != null) discoveredDevice.MACAddress = discoveredDeviceIn.MACAddress;
            if (discoveredDeviceIn.Id != null) discoveredDevice.Id = discoveredDeviceIn.Id;
            if (discoveredDeviceIn.Name != null) discoveredDevice.Name = discoveredDeviceIn.Name;
            if (discoveredDeviceIn.Port != 0) discoveredDevice.Port = discoveredDeviceIn.Port;
            if (discoveredDeviceIn.Protocol != null) discoveredDevice.Protocol = discoveredDeviceIn.Protocol;
            if (discoveredDeviceIn.Usn != null) discoveredDevice.Usn = discoveredDeviceIn.Usn;
            discoveredDevice.AddedByDeviceInfo = discoveredDeviceIn.AddedByDeviceInfo;
            if (discoveredDeviceIn.Eureka != null) discoveredDevice.Eureka = discoveredDeviceIn.Eureka;
            if (discoveredDeviceIn.Group != null) discoveredDevice.Group = discoveredDeviceIn.Group;

            MergeAddress(discoveredDevice.IPAddress);
            if (discoveredDeviceIn.Addresses != null)
                foreach (var a in discoveredDeviceIn.Addresses)
                    MergeAddress(a);

            deviceCommunication.SetCallback(this, deviceConnection.SendMessage, deviceConnection.IsConnected);
            if (ipChanged && GetDeviceState() == DeviceState.Playing)
            {
                StartTask(ResumePlaying);
            }
        }

        private void SetDeviceInformation(DeviceEureka eurekaIn)
        {
            eureka = eurekaIn;
            setDeviceInformationCallback?.Invoke(eureka);
        }

        public void OnClickPlayStop()
        {
            if (deviceCommunication == null || isDisposed)
                return;

            deviceCommunication.OnPlayStop_Click();
            lastGetStatus = DateTime.Now;
            autoMute(deviceCommunication.GetUserMode() == UserMode.Playing);
        }

        public void OnClickPlayPause(object sender, EventArgs e)
        {
            OnClickPlayStop();
        }

        public void Start()
        {
            if (devicePlayedWhenStopped || isDisposed)
            {
                ResumePlaying();
            }
        }

        public void OnRecordingDataAvailable(byte[] dataToSend, AudioFormat format, int reduceLagThreshold, SupportedStreamFormat streamFormat)
        {
            if (streamingConnection == null || dataToSend == null || dataToSend.Length == 0 || isDisposed)
                return;

            if (streamingConnection.IsConnected())
            {
                if (GetDeviceState() != DeviceState.NotConnected &&
                    GetDeviceState() != DeviceState.Paused)
                {
                    streamingConnection.SendData(dataToSend, format, reduceLagThreshold, streamFormat);
                }
            }
            else
            {
                if (deviceCommunication.GetUserMode() == UserMode.Playing)
                    dropouts.Dropped(DateTime.UtcNow);
                logger.Log($"Connection closed from {streamingConnection.GetRemoteEndPoint()} after {streamingConnection.Carried()}");
                NoteRepeatedDrop();
                streamingConnection.Dispose();
                streamingConnection = null;

                ResumeAfterConnectionLoss();
            }
        }

        private int dropCount;

        private void NoteRepeatedDrop()
        {
            dropCount++;
            if (dropCount != 3)
                return;

            logger.Log($"[{GetHost()}] has now dropped the audio stream {dropCount} times this session. " +
                       "If other speakers are playing the same stream without trouble, this is the device, " +
                       "not the network - a lighter format (16-bit, or a lower buffer) is the thing to try.");
        }

        public void SendStageUpdate(KlangHub.Core.NowPlaying.StageUpdate update)
        {
            if (deviceCommunication == null || isDisposed)
                return;

            deviceCommunication.SendStageUpdate(update with { Zone = GetFriendlyName() });
        }

        public void SendStagePosition(KlangHub.Core.NowPlaying.StagePosition position)
        {
            if (deviceCommunication == null || isDisposed)
                return;

            deviceCommunication.SendStagePosition(position);
        }

        public void SendStageState(bool playing)
        {
            if (deviceCommunication == null || isDisposed)
                return;

            deviceCommunication.SendStageState(playing);
        }

        public void OnGetStatus()
        {
            if (deviceCommunication == null || isDisposed)
                return;

            DoFirewallCheck();

            if (GetDeviceState() != DeviceState.Disposed && (DateTime.Now - lastGetStatus).TotalSeconds > 5)
            {
                if (!ShouldRunPoll(GetDeviceState() == DeviceState.ConnectError, DateTime.Now, ref nextReconnectAttempt, reconnectBackoff))
                    return;

                deviceCommunication.GetStatus();
                GetDeviceInformation();
                lastGetStatus = DateTime.Now;
            }
        }

        internal static bool ShouldRunPoll(bool isConnectError, DateTime now, ref DateTime nextAttempt, BackoffPolicy backoff)
        {
            if (!isConnectError)
            {
                backoff.Reset();
                nextAttempt = DateTime.MinValue;
                return true;
            }

            if (now < nextAttempt)
                return false;

            nextAttempt = now + backoff.NextDelay();
            return true;
        }

        public void SetDeviceState(DeviceState state, string? statusText = null)
        {
            if (discoveredDevice == null || isDisposed)
                return;

            if (state != DeviceState.ConnectError && wasPlayingWhenConnectError)
            {
                wasPlayingWhenConnectError = false;
                ResumePlaying();
            }
            else if (state == DeviceState.ConnectError && GetDeviceState() == DeviceState.Playing)
            {
                wasPlayingWhenConnectError = true;
            }

            DoFirewallCheckSaveTimes(state);

            discoveredDevice.DeviceState = state;
            StateChanged?.Invoke(this, ChromecastStateMapper.ToPlaybackState(state));
        }

        public void VolumeSet(float level) => VolumeSet(level, DateTime.UtcNow);

        internal void VolumeSet(float level, DateTime now)
        {
            if (deviceCommunication == null || volumeSetting == null || isDisposed)
                return;

            if (VolumeLevel.IsFixed(volumeSetting.controlType))
                return;

            var wanted = VolumeLevel.Quantise(level, volumeSetting.stepInterval);
            volumeSetting.level = wanted;

            deviceCommunication.VolumeSet(volumeSetting);
            pendingVolume = wanted;
            pendingVolumeSince = now;
        }

        private float VolumeStep => volumeSetting is { stepInterval: > 0f } ? volumeSetting.stepInterval : 0.05f;

        public void VolumeUp() => VolumeUp(DateTime.UtcNow);

        internal void VolumeUp(DateTime now)
        {
            if (volumeSetting == null || isDisposed)
                return;

            VolumeSet(volumeSetting.level + VolumeStep, now);
        }

        public void VolumeDown() => VolumeDown(DateTime.UtcNow);

        internal void VolumeDown(DateTime now)
        {
            if (volumeSetting == null || isDisposed)
                return;

            VolumeSet(volumeSetting.level - VolumeStep, now);
        }

        public void VolumeMute()
        {
            if (deviceCommunication == null || volumeSetting == null || isDisposed)
                return;

            deviceCommunication.VolumeMute(!volumeSetting.muted);
        }

        public void Stop(bool changeUserMode = false)
        {
            if (deviceCommunication == null || isDisposed)
                return;

            switch (GetDeviceState())
            {
                case DeviceState.Playing:
                case DeviceState.LoadingMedia:
                case DeviceState.LoadingMediaCheckFirewall:
                case DeviceState.Buffering:
                case DeviceState.Paused:
                    devicePlayedWhenStopped = GetDeviceState() == DeviceState.Playing;
                    deviceCommunication.Stop(changeUserMode);
                    SetDeviceState(DeviceState.Closed);
                    break;
                default:
                    break;
            }
            autoMute(deviceCommunication.GetUserMode() == UserMode.Playing);
        }

        public bool AddStreamingConnection(string remoteAddress, Socket socket, SupportedStreamFormat streamFormat)
        {
            if (discoveredDevice == null || isDisposed)
                return false;

            addStreamingConnectionTime = DateTime.Now;

            if ((GetDeviceState() == DeviceState.LoadingMedia ||
                GetDeviceState() == DeviceState.LoadingMediaCheckFirewall ||
                GetDeviceState() == DeviceState.Buffering ||
                GetDeviceState() == DeviceState.Idle) &&
                MatchesAddress(remoteAddress))
            {
                var previous = streamingConnection;
                var connection = new StreamingConnection();
                connection.SetDependencies(socket, this, logger);
                connection.SendStartStreamingResponse(streamFormat);
                streamingConnection = connection;
                previous?.Dispose();
                watch.Restarted();
                return true;
            }

            return false;
        }

        private bool MatchesAddress(string remoteAddress)
        {
            if (discoveredDevice == null)
                return false;

            var normalized = Ipv4Recovery.Normalize(remoteAddress);
            if (Ipv4Recovery.Normalize(discoveredDevice.IPAddress) == normalized)
                return true;

            return discoveredDevice.Addresses != null
                && discoveredDevice.Addresses.Any(a => Ipv4Recovery.Normalize(a) == normalized);
        }

        private void MergeAddress(string? address)
        {
            if (discoveredDevice == null || string.IsNullOrEmpty(address))
                return;

            var normalized = Ipv4Recovery.Normalize(address);
            if (!discoveredDevice.Addresses.Any(a => Ipv4Recovery.Normalize(a) == normalized))
                discoveredDevice.Addresses.Add(address!);
        }

        public string GetUsn()
        {
            if (discoveredDevice == null || isDisposed)
                return string.Empty;

            return discoveredDevice.Usn;
        }

        public string GetHost()
        {
            if (discoveredDevice == null || isDisposed)
                return string.Empty;

            return discoveredDevice.IPAddress;
        }

        public string GetFriendlyName()
        {
            if (discoveredDevice == null || isDisposed)
                return string.Empty;

            return discoveredDevice.Name;
        }

        public DeviceState GetDeviceState()
        {
            if (discoveredDevice == null || isDisposed)
                return DeviceState.Disposed;

            return discoveredDevice.DeviceState;
        }

        public IDeviceConnection GetDeviceConnection()
        {
            return deviceConnection;
        }

        public void OnReceiveMessage(CastMessage castMessage)
        {
            if (deviceCommunication == null || isDisposed)
                return;

            deviceCommunication.OnReceiveMessage(castMessage);
        }

        public int GetPort()
        {
            if (discoveredDevice == null || isDisposed)
                return 0;

            return discoveredDevice.Port;
        }

        public DiscoveredDevice GetDiscoveredDevice()
        {
            return discoveredDevice;
        }

        public bool IsGroup()
        {
            if (discoveredDevice == null || isDisposed)
                return false;

            return discoveredDevice.IsGroup;
        }

        public bool IsConnected()
        {
            return !(GetDeviceState().Equals(DeviceState.NotConnected) ||
                GetDeviceState().Equals(DeviceState.ConnectError) ||
                GetDeviceState().Equals(DeviceState.Closed));
        }

        public void OnVolumeUpdate(Volume volume) => OnVolumeUpdate(volume, DateTime.UtcNow);

        internal void OnVolumeUpdate(Volume volume, DateTime now)
        {
            if (isDisposed || volume == null)
                return;

            var reported = volume.level;
            volumeSetting = volume;

            if (pendingVolume is float wanted)
            {
                if (VolumeLevel.Same(reported, wanted))
                {
                    pendingVolume = null;
                }
                else if (now - pendingVolumeSince > PendingVolumePatience)
                {
                    pendingVolume = null;
                }
                else
                {
                    volumeSetting.level = wanted;
                }
            }

            VolumeChanged?.Invoke(this, CurrentVolume());
        }

        internal static readonly TimeSpan PendingVolumePatience = TimeSpan.FromSeconds(3);

        private VolumeStatus CurrentVolume()
            => new VolumeStatus(volumeSetting.level, volumeSetting.muted, volumeSetting.stepInterval,
                                VolumeLevel.IsFixed(volumeSetting.controlType));

        public void SendSilence()
        {
            var silence = new WavGenerator().GetSilenceBytes(5);
            OnRecordingDataAvailable(silence, new AudioFormat(44100, 16, 2), 1000, SupportedStreamFormat.Mp3_320);
        }

        private readonly DiscoveryThrottle deviceInformationThrottle =
            new(System.TimeSpan.FromMinutes(2));

        private void GetDeviceInformation()
        {
            if (IsGroup())
                return;

            var key = discoveredDevice.Id;
            if (string.IsNullOrEmpty(key))
                key = $"{discoveredDevice.IPAddress}:{discoveredDevice.Port}";
            if (!deviceInformationThrottle.ShouldAct(key, null))
                return;

            startTask(DeviceInformation.GetDeviceInformation(discoveredDevice, SetDeviceInformation, null, logger), null);
        }

        private readonly PlaybackWatch watch = new();
        private readonly DropoutLedger dropouts = new();
        private double lastQuickReload = double.NegativeInfinity;

        internal const double SecondsBetweenQuickReloads = 30;

        public Action<IDevice, PlaybackPhase, double, double>? PlaybackReported { get; set; }

        public DropoutSummary Dropouts() => dropouts.Summary(DateTime.UtcNow);

        public string GetDeviceId() => ChromecastDeviceId.From(discoveredDevice);

        public bool HasStream => streamingConnection != null && !isDisposed;

        public void RequestPosition()
        {
            if (!isDisposed && GetDeviceState() == DeviceState.Playing)
                deviceCommunication.RequestPosition();
        }

        public void OnPlaybackReport(PlaybackPhase phase, double position, double at)
        {
            if (isDisposed)
                return;

            dropouts.Playing(phase == PlaybackPhase.Playing, DateTime.UtcNow);
            PlaybackReported?.Invoke(this, phase, position, at);

            if (!watch.Report(phase, position, at))
                return;

            dropouts.Dropped(DateTime.UtcNow);
            ReloadMedia(FormattableString.Invariant(
                $"playback fell {watch.LastSetback:F1} s behind, which usually comes seconds before the speaker gives up"));
        }

        public void OnPlaybackError()
        {
            if (isDisposed)
                return;

            dropouts.Dropped(DateTime.UtcNow);
            var now = MonotonicClock.Now;
            if (now - lastQuickReload < SecondsBetweenQuickReloads)
                return;

            lastQuickReload = now;
            ReloadMedia("the speaker reported a playback error");
        }

        public void ReloadMedia(string reason)
        {
            if (isDisposed)
                return;

            logger.Log($"[{GetHost()}:{GetPort()}] loading the stream again: {reason}");
            var previous = streamingConnection;
            if (!deviceCommunication.ReloadMedia())
            {
                ResumeAfterConnectionLoss();
                return;
            }

            if (ReferenceEquals(streamingConnection, previous))
                streamingConnection = null;
            previous?.Dispose();
        }

        public void ResumeAfterConnectionLoss()
        {
            if (isDisposed)
                return;

            deviceCommunication.ResumeAfterConnectionLoss();
        }

        public void ResumePlaying()
        {
            if (deviceCommunication == null || isDisposed)
                return;

            deviceCommunication.ResumePlaying();
            autoMute(deviceCommunication.GetUserMode() == UserMode.Playing);
        }

        public DeviceEureka GetEureka()
        {
            return eureka;
        }

        public void StartTask(Action action)
        {
            if (startTask == null)
                Task.Run(action);
            else
                startTask(action, null);
        }

        public void Dispose()
        {
            isDisposed = true;
            Stop();
            deviceCommunication?.Dispose();
            streamingConnection?.Dispose();
            deviceConnection?.Dispose();
        }

        public bool IsStatusTextBlank()
        {
            if (IsGroup())
            {
                return isGroupStatusBlank(this);
            }
            else
            {
                var statusText = GetStatusText();
                return IsStatusTextBlankCheck(statusText);
            }
        }

        public string GetStatusText()
        {
            return deviceCommunication.GetStatusText();
        }

        public bool IsStatusTextBlankCheck(string statusText)
        {
            return string.IsNullOrEmpty(statusText) || statusText?.IndexOf(Properties.Strings.ChromeCast_StreamTitle) >= 0;
        }

        public UserMode GetUserMode()
        {
            return deviceCommunication.GetUserMode();
        }

        public int GetVolumeLevel()
        {
            return (int)Math.Round(volumeSetting.level * 100, 0);
        }

        private void DoFirewallCheck()
        {
            if (lastLoadMessageTime.HasValue)
            {
                if (addStreamingConnectionTime.HasValue)
                {
                    if ((addStreamingConnectionTime.Value - lastLoadMessageTime.Value).TotalSeconds > 15)
                        SetDeviceState(DeviceState.LoadingMediaCheckFirewall);
                }
                else
                {
                    if ((DateTime.Now - lastLoadMessageTime.Value).TotalSeconds > 15)
                        SetDeviceState(DeviceState.LoadingMediaCheckFirewall);
                }
            }
        }

        private void DoFirewallCheckSaveTimes(DeviceState state)
        {
            if (state == DeviceState.LoadingMedia)
            {
                lastLoadMessageTime = DateTime.Now;
                addStreamingConnectionTime = null;
            }
            else if (state != DeviceState.Idle &&
                state != DeviceState.Buffering)
            {
                lastLoadMessageTime = null;
            }
        }

        public bool IsDisposed()
        {
            return isDisposed;
        }

        public void CloseConnection()
        {
            deviceConnection.ReConnect();
        }

        public event EventHandler<PlaybackState>? StateChanged;
        public event EventHandler<VolumeStatus>? VolumeChanged;

        CastDeviceDescriptor IPlaybackSession.Device =>
            new(ChromecastDeviceId.From(discoveredDevice), GetFriendlyName(), ProviderId.Chromecast, IsGroup())
            {
                Model = discoveredDevice?.ModelName,
                Details = DeviceFacts.For(discoveredDevice),
            };

        PlaybackState IPlaybackSession.State => ChromecastStateMapper.ToPlaybackState(GetDeviceState());

        string IPlaybackSession.StatusText => GetStatusText() ?? string.Empty;

        VolumeStatus IPlaybackSession.Volume => new(volumeSetting?.level ?? 0f, volumeSetting?.muted ?? false,
                                                    volumeSetting?.stepInterval ?? 0.05f,
                                                    VolumeLevel.IsFixed(volumeSetting?.controlType));

        Task IPlaybackSession.Connect() { deviceCommunication.Connect(); return Task.CompletedTask; }
        Task IPlaybackSession.Play() { ResumePlaying(); return Task.CompletedTask; }
        Task IPlaybackSession.Pause() { deviceCommunication.PauseMedia(); return Task.CompletedTask; }
        Task IPlaybackSession.Stop() { Stop(true); return Task.CompletedTask; }
        Task IPlaybackSession.TogglePlayStop() { OnClickPlayStop(); return Task.CompletedTask; }
        Task IPlaybackSession.SetVolume(float level) { VolumeSet(level); return Task.CompletedTask; }
        Task IPlaybackSession.SetMuted(bool muted) { deviceCommunication.VolumeMute(muted); return Task.CompletedTask; }
        Task IPlaybackSession.RequestStatus() { OnGetStatus(); return Task.CompletedTask; }
        Task IPlaybackSession.Disconnect() { deviceCommunication.Disconnect(); return Task.CompletedTask; }

        void IDisposable.Dispose() {  }
    }
}
