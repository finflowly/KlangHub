using System;
using System.Linq;
using KlangHub.Communication.Classes;
using KlangHub.ProtocolBuffer;
using KlangHub.Communication.Interfaces;
using System.Threading.Tasks;
using KlangHub.Application;
using KlangHub.Core.Casting;
using KlangHub.Core.NowPlaying;
using System.Threading;
using System.Text.Json;
using KlangHub.Core.Streaming;

namespace KlangHub.Communication
{
    public class DeviceCommunication : IDeviceCommunication
    {
        private IDevice device = null!;
        private Action<byte[]> sendMessage = null!;
        private Func<bool> isDeviceConnected = null!;
        private readonly ICastHost applicationLogic;
        private readonly ILogger logger;
        private readonly IChromeCastMessages chromeCastMessages;
        private string chromeCastDestination;
        private readonly string chromeCastSource;
        private string chromeCastApplicationSessionNr = null!;
        private int chromeCastMediaSessionId;
        private int requestId;
        private VolumeSetItem? lastVolumeSetItem;
        private VolumeSetItem? nextVolumeSetItem;

        private readonly object volumeGate = new object();
        private volatile bool Connected = false;
        private volatile bool IsDisposed = false;
        private UserMode userMode = UserMode.Stopped;

        private readonly ReconnectGate reconnectGate = new();
        private int loadCount;
        private string? loadedSession;
        private volatile bool ourSessionIsInFront;
        private volatile bool pendingStatusMessage = false;
        private DateTime lastReceivedMessage = DateTime.MinValue;
        private string? statusText;
        private DateTime? awaitingApprovalSince;
        private readonly BackoffPolicy reconnectBackoff = new BackoffPolicy(baseSeconds: 5.0, maxSeconds: 30.0);

        private string stageToken = string.Empty;

        private volatile bool stageIsOnTheOtherEnd;

        private volatile bool stageStillNeedsTheTrack;

        private bool? stageWasPlaying;

        public DeviceCommunication(ICastHost applicationLogicIn, ILogger loggerIn)
        {
            applicationLogic = applicationLogicIn;
            logger = loggerIn;
            chromeCastMessages = new ChromeCastMessages();
            chromeCastDestination = string.Empty;
            chromeCastSource = string.Format("client-8{0}", new Random().Next(10000, 99999));
            requestId = 0;
        }

        public void LaunchAndLoadMedia()
        {
            if (device == null || IsDisposed)
                return;

            if (device.GetDeviceState() == DeviceState.Undefined)
            {
                GetStatus();
                WaitDeviceStatusReceived(20);
            }

            pendingStatusMessage = false;
            device.SetDeviceState(DeviceState.LaunchingApplication, null);
            Connect();

            WaitDeviceConnected(Launch);
        }

        private bool WaitDeviceStatusReceived(int nrWaitMsec = 5)
        {
            var attempt = 0;
            while (pendingStatusMessage && attempt++ < nrWaitMsec)
            {
                Task.Delay(100).Wait();
            }

            if (pendingStatusMessage)
                return false;

            return true;
        }

        private void WaitDeviceConnected(Action callback, int nrWaitMsec = 5)
        {
            var attempt = 0;
            while (!isDeviceConnected() && attempt++ < nrWaitMsec)
            {
                Task.Delay(100).Wait();
            }

            if (isDeviceConnected())
                callback();
        }

        public void Connect(string? sourceId = null, string? destinationId = null)
        {
            if (chromeCastMessages == null || IsDisposed)
                return;

            SendMessage(chromeCastMessages.GetConnectMessage(sourceId, destinationId));
        }

        public void Launch()
        {
            if (chromeCastMessages == null || IsDisposed)
                return;

            var configured = CastReceiver.AppId?.Trim() ?? string.Empty;

            if (configured.Length > 0 && !CastReceiver.IsWellFormed(configured))
            {
                logger.Log($"ex : [{device?.GetHost()}:{device?.GetPort()}] not launching - the receiver app id in the "
                           + $"settings is {configured.Length} characters; a Cast application id is exactly "
                           + $"{CastReceiver.Length} letters and digits. Nothing was sent to the device");
                device?.SetDeviceState(DeviceState.ReceiverIdInvalid, null);
                return;
            }

            logger.Log(configured.Length == 0
                ? $"[{device?.GetHost()}:{device?.GetPort()}] launching Google's default receiver (no app id set)"
                : $"[{device?.GetHost()}:{device?.GetPort()}] launching KlangHub's own receiver "
                  + $"(custom app id {KlangHub.Core.Diagnostics.LogLine.DescribeAppId(configured)})");

            SendMessage(chromeCastMessages.GetLaunchMessage(GetNextRequestId()));
        }

        public void LoadMedia()
        {
            if (applicationLogic == null || chromeCastMessages == null || device == null || IsDisposed)
                return;

            Interlocked.Increment(ref loadCount);
            loadedSession = chromeCastApplicationSessionNr;
            device.SetDeviceState(DeviceState.LoadingMedia, null);

            stageToken = StageToken.Create();
            stageWasPlaying = null;
            stageStillNeedsTheTrack = true;

            SendMessage(chromeCastMessages.GetLoadMessage(applicationLogic.GetStreamingUrl(), chromeCastSource, chromeCastDestination, GetNextRequestId(), applicationLogic.GetStreamMediaInfo(device.GetDeviceId()), stageToken));
        }

        public void PauseMedia()
        {
            if (chromeCastMessages == null || device == null || IsDisposed)
                return;

            device.SetDeviceState(DeviceState.Paused, null);
            SendMessage(chromeCastMessages.GetPauseMessage(chromeCastApplicationSessionNr, chromeCastMediaSessionId, GetNextRequestId(), chromeCastSource, chromeCastDestination, stageToken));
        }

        public void PlayMedia()
        {
            if (chromeCastMessages == null || IsDisposed)
                return;

            SendMessage(chromeCastMessages.GetPlayMessage(chromeCastApplicationSessionNr, chromeCastMediaSessionId, GetNextRequestId(), chromeCastSource, chromeCastDestination, stageToken));
        }

        public void VolumeSet(Volume volumeSetting)
        {
            if (volumeSetting == null || IsDisposed)
                return;

            nextVolumeSetItem = new VolumeSetItem { Setting = volumeSetting };
            SendVolumeSet();
        }

        private void SendVolumeSet()
        {
            if (chromeCastMessages == null || IsDisposed)
                return;

            if (!Connected)
                return;

            VolumeSetItem sending;
            lock (volumeGate)
            {
                var readyForTheNextOne = lastVolumeSetItem == null
                    || DateTime.UtcNow.Subtract(lastVolumeSetItem.SendAt) > TimeSpan.FromSeconds(1);

                if (nextVolumeSetItem == null || !readyForTheNextOne)
                    return;

                sending = nextVolumeSetItem;
                sending.RequestId = GetNextRequestId();
                sending.SendAt = DateTime.UtcNow;
                lastVolumeSetItem = sending;
                nextVolumeSetItem = null;
            }

            SendMessage(chromeCastMessages.GetVolumeSetMessage(sending.Setting, sending.RequestId));
        }

        public void VolumeMute(bool muted)
        {
            if (chromeCastMessages == null || IsDisposed)
                return;

            if (!Connected)
                return;

            SendMessage(chromeCastMessages.GetVolumeMuteMessage(muted, GetNextRequestId()));
        }

        public void Pong()
        {
            if (chromeCastMessages == null || IsDisposed)
                return;

            if (!Connected)
                return;

            SendMessage(chromeCastMessages.GetPongMessage());
        }

        public void GetStatus()
        {
            if (chromeCastMessages == null || device == null || IsDisposed)
                return;

            var deviceState = device.GetDeviceState();
            if (!pendingStatusMessage)
            {
                pendingStatusMessage = true;
                if (deviceState == DeviceState.Playing ||
                    deviceState == DeviceState.Buffering ||
                    deviceState == DeviceState.Paused)
                {
                    SendMessage(chromeCastMessages.GetMediaStatusMessage(GetNextRequestId(), chromeCastSource, chromeCastDestination));
                }
                else
                {
                    GetReceiverStatus();
                }
            }
            else
            {
                logger.Log($"[{device.GetHost()}:{device.GetPort()}] Last received message: {lastReceivedMessage}");
                device.SetDeviceState(DeviceState.Undefined);
                device.CloseConnection();
                if (NoContactFor(15 * 60))
                    pendingStatusMessage = false;
            }

            deviceState = GiveUpOnAnApprovalNobodyAnswered(deviceState);

            if (userMode == UserMode.Playing)
            {
                switch (ResumeDecision.ForState(deviceState))
                {
                    case ResumeAction.Reconnect:
                        ResumeAfterConnectionLoss();
                        break;
                    case ResumeAction.RelaunchAfterBackoff:
                        var deviceStateBefore = deviceState;
                        var loadCountBefore = Volatile.Read(ref loadCount);
                        Task.Delay(reconnectBackoff.NextDelay()).Wait();
                        if (device.GetDeviceState() == deviceStateBefore && Volatile.Read(ref loadCount) == loadCountBefore)
                            ResumeAfterConnectionLoss();
                        break;
                    case ResumeAction.None:
                    default:
                        break;
                }
            }
        }

        private DeviceState GiveUpOnAnApprovalNobodyAnswered(DeviceState deviceState)
        {
            if (deviceState != DeviceState.AwaitingUserApproval || awaitingApprovalSince == null)
                return deviceState;

            if (!LaunchApproval.HasWaitedTooLong(DateTime.Now - awaitingApprovalSince.Value))
                return deviceState;

            logger.Log($"[{device.GetHost()}:{device.GetPort()}] no answer to the launch prompt within {LaunchApproval.ApprovalWindow.TotalMinutes:0} minutes - giving up on it");
            awaitingApprovalSince = null;
            device.SetDeviceState(DeviceState.LoadCancelled, null);
            return DeviceState.LoadCancelled;
        }

        private bool NoContactFor(int nrSeconds)
        {
            return ContactSilence.LongerThan(lastReceivedMessage, DateTime.Now, TimeSpan.FromSeconds(nrSeconds));
        }

        public string GetStatusText()
        {
            return statusText!;
        }

        private void GetReceiverStatus()
        {
            if (chromeCastMessages == null || IsDisposed)
                return;

            ConnectionConnect();
            SendMessage(chromeCastMessages.GetReceiverStatusMessage(GetNextRequestId()));
        }

        private void ConnectionConnect()
        {
            if (chromeCastMessages == null || IsDisposed)
                return;

            if (!Connected)
            {
                SendMessage(chromeCastMessages.GetConnectMessage(null, null));
                WaitDeviceConnected(new Action(() => { Connected = true; }));
            }
        }

        public void Stop(bool changeUserMode = false)
        {
            if (chromeCastMessages == null || device == null || IsDisposed)
                return;

            if (changeUserMode)
                userMode = UserMode.Stopped;

            var deviceState = device.GetDeviceState();

            if (deviceState == DeviceState.Buffering)
                device.SendSilence();

            SendMessage(chromeCastMessages.GetStopMessage(chromeCastApplicationSessionNr, chromeCastMediaSessionId, GetNextRequestId(), chromeCastSource, chromeCastDestination));

            if (changeUserMode && !string.IsNullOrEmpty(chromeCastApplicationSessionNr))
                SendMessage(chromeCastMessages.GetQuitApplicationMessage(chromeCastApplicationSessionNr, GetNextRequestId()));
        }

        public int GetNextRequestId()
        {
            return Interlocked.Increment(ref requestId);
        }

        private readonly System.Collections.Concurrent.ConcurrentDictionary<int, double> positionQuestions = new();

        public void RequestPosition()
        {
            if (chromeCastMessages == null || device == null || IsDisposed || !Connected
                || string.IsNullOrEmpty(chromeCastDestination))
                return;

            if (positionQuestions.Count > 20)
                positionQuestions.Clear();

            var id = GetNextRequestId();
            positionQuestions[id] = MonotonicClock.Now;
            SendMessage(chromeCastMessages.GetMediaStatusMessage(id, chromeCastSource, chromeCastDestination), quietly: true);
        }

        public bool ReloadMedia()
        {
            if (device == null || IsDisposed || userMode != UserMode.Playing || !Connected || !ourSessionIsInFront
                || string.IsNullOrEmpty(chromeCastDestination))
                return false;

            LoadMedia();
            return true;
        }

        public void SendMessage(CastMessage castMessage) => SendMessage(castMessage, quietly: false);

        private void SendMessage(CastMessage castMessage, bool quietly)
        {
            if (chromeCastMessages == null || IsDisposed)
                return;

            if (NoContactFor(60))
            {
                device.CloseConnection();
                return;
            }

            var byteMessage = chromeCastMessages.MessageToByteArray(castMessage);
            sendMessage?.Invoke(byteMessage);

            if (quietly)
                return;

            logger.Log($"out [{device.GetHost()}:{device.GetPort()}] [{device.GetDeviceState()}]: {KlangHub.Core.Diagnostics.LogLine.WithoutSecrets(castMessage.PayloadUtf8)}");
        }

        public void OnReceiveMessage(CastMessage castMessage)
        {
            if (castMessage == null || device == null || IsDisposed)
                return;

            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var received = MonotonicClock.Now;
            var message = JsonSerializer.Deserialize<PayloadMessageBase>(castMessage.PayloadUtf8, options)!;
            var mediaStatus = message.type == "MEDIA_STATUS"
                ? JsonSerializer.Deserialize<MessageMediaStatus>(castMessage.PayloadUtf8, options)
                : null;
            var asked = received;
            var isAnswer = mediaStatus != null && positionQuestions.TryRemove(mediaStatus.requestId, out asked);
            if (!isAnswer || mediaStatus!.status?.FirstOrDefault()?.playerState != "PLAYING")
                logger.Log($"in [{device.GetHost()}:{device.GetPort()}] [{device.GetDeviceState()}]: {KlangHub.Core.Diagnostics.LogLine.WithoutSecrets(castMessage.PayloadUtf8)}");

            if (message.type != "PING" && message.type != "PONG")
            {
                lastReceivedMessage = DateTime.Now;
                pendingStatusMessage = false;
            }

            switch (message.@type)
            {
                case "RECEIVER_STATUS":
                    OnReceiveReceiverStatus(JsonSerializer.Deserialize<MessageReceiverStatus>(castMessage.PayloadUtf8, options));
                    break;
                case "MEDIA_STATUS":
                    var stateBefore = device.GetDeviceState();
                    OnReceiveMediaStatus(mediaStatus);
                    ReportPlayback(mediaStatus, stateBefore, isAnswer ? (asked + received) / 2 : received);
                    break;
                case "PING":
                    Pong();
                    break;
                case "PONG":
                    break;
                case "CLOSE":
                    if (IsFarewellOfAnOldPlayer(castMessage.SourceId))
                        break;
                    OnReceiveCloseMessage();
                    break;
                case "LOAD_FAILED":
                    device.SetDeviceState(DeviceState.LoadFailed, null);
                    break;
                case "LOAD_CANCELLED":
                    device.SetDeviceState(DeviceState.LoadCancelled, null);
                    break;
                case "INVALID_REQUEST":
                    device.SetDeviceState(DeviceState.InvalidRequest, null);
                    break;
                case "STAGE_COMMAND":
                    OnStageCommand(castMessage, JsonSerializer.Deserialize<MessageStageCommand>(castMessage.PayloadUtf8, options));
                    break;
                case "LAUNCH_ERROR":
                    OnReceiveLaunchError(JsonSerializer.Deserialize<MessageLaunchError>(castMessage.PayloadUtf8, options));
                    break;
                case "LAUNCH_STATUS":
                    OnReceiveLaunchStatus(JsonSerializer.Deserialize<MessageLaunchStatus>(castMessage.PayloadUtf8, options));
                    break;
                default:
                    break;
            }
        }

        public void SendStageUpdate(StageUpdate update)
        {
            if (update == null || !CanReachOurStage())
                return;

            try
            {
                SendMessage(chromeCastMessages.GetStageTrackMessage(update, chromeCastSource, chromeCastDestination, stageToken));
            }
            catch (Exception ex)
            {
                logger.Log(ex, "DeviceCommunication.SendStageUpdate");
            }
        }

        public void SendStageState(bool playing)
        {
            if (!CanReachOurStage())
                return;

            try
            {
                SendMessage(chromeCastMessages.GetStageStateMessage(playing, chromeCastSource, chromeCastDestination, stageToken));
            }
            catch (Exception ex)
            {
                logger.Log(ex, "DeviceCommunication.SendStageState");
            }
        }

        public void SendStagePosition(StagePosition position)
        {
            if (position == null || !CanReachOurStage() || device.GetDeviceState() != DeviceState.Playing)
                return;

            try
            {
                SendMessage(chromeCastMessages.GetStagePositionMessage(position.Seconds, position.Duration, chromeCastSource,
                                                                       chromeCastDestination, stageToken, position.Running), quietly: true);
            }
            catch (Exception ex)
            {
                logger.Log(ex, "DeviceCommunication.SendStagePosition");
            }
        }

        private void OnStageCommand(CastMessage castMessage, MessageStageCommand? message)
        {
            if (castMessage.Namespace == ChromeCastMessages.namespaceStage && StageToken.IsUsable(stageToken)
                && string.Equals(message?.token, stageToken, StringComparison.Ordinal)
                && PlayerCommands.Parse(message?.command) is { } command)
                applicationLogic?.OnStageCommand(command);
        }

        private bool CanReachOurStage() =>
            !IsDisposed
            && device != null
            && Connected
            && stageIsOnTheOtherEnd
            && !string.IsNullOrWhiteSpace(chromeCastDestination)
            && StageToken.IsUsable(stageToken);

        private void OnReceiveLaunchError(MessageLaunchError? launchErrorMessage)
        {
            if (device == null || IsDisposed)
                return;

            var reason = LaunchFailure.Parse(launchErrorMessage?.reason);
            var custom = !string.IsNullOrWhiteSpace(CastReceiver.AppId);

            logger.Log($"ex : [{device.GetHost()}:{device.GetPort()}] launch refused - {LaunchFailure.Explain(reason, custom)}");

            awaitingApprovalSince = null;
            device.SetDeviceState(LaunchFailure.NextState(reason), null);
        }

        private void OnReceiveLaunchStatus(MessageLaunchStatus? launchStatusMessage)
        {
            if (device == null || IsDisposed)
                return;

            var approval = LaunchApproval.Parse(launchStatusMessage?.status);
            var nextState = LaunchApproval.NextState(approval);
            if (nextState == null)
                return;

            awaitingApprovalSince = approval == LaunchApprovalStatus.Pending ? DateTime.Now : null;
            device.SetDeviceState(nextState.Value, null);
        }

        private bool IsFarewellOfAnOldPlayer(string? from)
            => device.GetDeviceState() is DeviceState.LaunchingApplication or DeviceState.LaunchedApplication
                || !string.IsNullOrEmpty(from) && from != "receiver-0"
                && !string.IsNullOrEmpty(chromeCastDestination) && from != chromeCastDestination;

        private void OnReceiveCloseMessage()
        {
            if (applicationLogic == null || device == null || IsDisposed)
                return;

            if (!(applicationLogic.GetAutoRestart()))
                userMode = UserMode.Stopped;

            var deviceState = device.GetDeviceState();
            if (deviceState == DeviceState.Playing ||
                deviceState == DeviceState.Buffering ||
                deviceState == DeviceState.Paused ||
                deviceState == DeviceState.LoadingMedia ||
                deviceState == DeviceState.LoadingMediaCheckFirewall)
            {
                Stop();
            }
            device.SetDeviceState(DeviceState.Closed, null);
            Connected = false;
            var cancellationTokeSource = new CancellationTokenSource();
            applicationLogic.StartTask(() => {
                for (int i = 0; i < 20; i++)
                {
                    Task.Delay(100).Wait();

                    if (cancellationTokeSource.IsCancellationRequested)
                        return;
                }

                GetReceiverStatus();
            }, cancellationTokeSource);
        }

        public void ResumeAfterConnectionLoss()
        {
            if (device == null || IsDisposed || userMode != UserMode.Playing)
                return;

            ResumePlaying();
        }

        public void ResumePlaying()
        {
            if (device == null || IsDisposed)
                return;

            userMode = UserMode.Playing;
            if (!reconnectGate.TryEnter())
                return;

            logger.Log($"[{device.GetHost()}:{device.GetPort()}] ResumePlaying");
            pendingStatusMessage = false;

            var cancellationTokenSource = new CancellationTokenSource();
            applicationLogic.StartTask(() =>
            {
                try
                {
                Task.Delay(2000).Wait();
                var deviceState = device.GetDeviceState();
                if (deviceState == DeviceState.Playing ||
                    deviceState == DeviceState.Buffering ||
                    deviceState == DeviceState.Paused ||
                    deviceState == DeviceState.LoadingMedia ||
                    deviceState == DeviceState.LoadingMediaCheckFirewall)
                {
                    Stop();
                }

                if (cancellationTokenSource.IsCancellationRequested)
                    return;

                if (deviceState != DeviceState.ConnectError)
                    device.SetDeviceState(DeviceState.NotConnected, null);
                Disconnect();
                Task.Delay(2000).Wait();

                if (cancellationTokenSource.IsCancellationRequested)
                    return;

                if (device.GetDeviceState() == DeviceState.NotConnected
                        || device.GetDeviceState() == DeviceState.Connected
                        || device.GetDeviceState() == DeviceState.Closed
                        || device.GetDeviceState() == DeviceState.Idle)
                {
                    device.OnGetStatus();
                    if (ourSessionIsInFront || device.IsStatusTextBlank())
                        WaitDeviceConnected(PlayStop, 50);
                }
                }
                finally
                {
                    reconnectGate.Leave();
                }
            }, cancellationTokenSource);
        }

        private void OnReceiveMediaStatus(MessageMediaStatus? mediaStatusMessage)
        {
            if (mediaStatusMessage == null || device == null || IsDisposed)
                return;

            Connected = true;

            chromeCastMediaSessionId = mediaStatusMessage!.status.Any() ? mediaStatusMessage.status.First().mediaSessionId : 1;

            if (device.IsConnected() && mediaStatusMessage.status.Any())
            {
                switch (mediaStatusMessage.status.First().playerState)
                {
                    case "IDLE":
                        device.SetDeviceState(DeviceState.Idle, null);
                        break;
                    case "BUFFERING":
                        device.SetDeviceState(DeviceState.Buffering, GetPlayingTime(mediaStatusMessage));
                        break;
                    case "PAUSED":
                        device.SetDeviceState(DeviceState.Paused, null);
                        TellStageWhetherItIsPlaying(false);
                        break;
                    case "PLAYING":
                        device.SetDeviceState(DeviceState.Playing, GetPlayingTime(mediaStatusMessage));
                        reconnectBackoff.Reset();
                        TellStageWhetherItIsPlaying(true);
                        TellStageWhatIsPlaying();
                        break;
                    default:
                        break;
                }
            }
        }

        private void ReportPlayback(MessageMediaStatus? message, DeviceState stateBefore, double at)
        {
            var status = message?.status?.FirstOrDefault();
            if (status == null || device == null || IsDisposed)
                return;

            var wasPlaying = stateBefore is DeviceState.Playing or DeviceState.Buffering;
            switch (status.playerState)
            {
                case "PLAYING":
                    device.OnPlaybackReport(PlaybackPhase.Playing, status.currentTime, at);
                    break;
                case "BUFFERING":
                    device.OnPlaybackReport(PlaybackPhase.Buffering, status.currentTime, at);
                    break;
                case "PAUSED":
                    device.OnPlaybackReport(PlaybackPhase.Paused, status.currentTime, at);
                    break;
                case "IDLE":
                    device.OnPlaybackReport(PlaybackPhase.Stopped, status.currentTime, at);
                    if (status.idleReason == "ERROR" && userMode == UserMode.Playing && wasPlaying)
                        device.OnPlaybackError();
                    break;
            }
        }

        private void TellStageWhatIsPlaying()
        {
            if (!stageStillNeedsTheTrack || !CanReachOurStage())
                return;

            var update = applicationLogic?.GetStageUpdate();
            if (update == null)
                return;

            stageStillNeedsTheTrack = false;
            SendStageUpdate(update with { Zone = device.GetFriendlyName(), NewTrack = true });
        }

        private void TellStageWhetherItIsPlaying(bool playing)
        {
            if (stageWasPlaying == playing)
                return;

            stageWasPlaying = playing;
            SendStageState(playing);
        }

        private string? GetPlayingTime(MessageMediaStatus mediaStatusMessage)
        {
            if (mediaStatusMessage == null || IsDisposed)
                return string.Empty;

            if (mediaStatusMessage.status != null && mediaStatusMessage.status.First() != null)
            {
                var minutes = ((int)(mediaStatusMessage.status.First().currentTime) % 3600) / 60;
                var hours = ((int)mediaStatusMessage.status.First().currentTime) / 3600;
                return $"{hours}:{minutes:D2}";
            }

            return null;
        }

        private void OnReceiveReceiverStatus(MessageReceiverStatus? receiverStatusMessage)
        {
            if (receiverStatusMessage == null || device == null || IsDisposed)
                return;

            if (receiverStatusMessage?.status?.volume != null)
                device.OnVolumeUpdate(receiverStatusMessage.status.volume);

            var inFront = receiverStatusMessage?.status?.applications?.FirstOrDefault();
            ourSessionIsInFront = inFront != null
                && !string.IsNullOrEmpty(loadedSession)
                && inFront.sessionId == loadedSession;
            statusText = inFront?.statusText;
            statusText = statusText?.Replace("Default Media Receiver", string.Empty);
            var state = device.GetDeviceState();
            if (state == DeviceState.ConnectError || state == DeviceState.NotConnected || state == DeviceState.Closed)
            {
                device.SetDeviceState(DeviceState.Connected, null);
                Connected = true;
            }
            device.SetDeviceState(device.GetDeviceState(), $" {statusText}");

            if (receiverStatusMessage?.status != null && receiverStatusMessage.status.applications == null)
                stageIsOnTheOtherEnd = false;

            if (receiverStatusMessage != null && receiverStatusMessage.status != null && receiverStatusMessage.status.applications != null)
            {
                var deviceApplication = receiverStatusMessage.status.applications.Where(a => CastReceiver.IsOurApplication(a.appId));

                stageIsOnTheOtherEnd = receiverStatusMessage.status.applications
                    .Any(a => a.namespaces != null
                           && a.namespaces.Any(n => string.Equals(n?.name, ChromeCastMessages.namespaceStage, StringComparison.Ordinal)));

                if (deviceApplication.Any())
                {
                    chromeCastDestination = deviceApplication.First().transportId;
                    chromeCastApplicationSessionNr = deviceApplication.First().sessionId;

                    if (device.GetDeviceState().Equals(DeviceState.LaunchingApplication))
                    {
                        device.SetDeviceState(DeviceState.LaunchedApplication, null);
                        Connect(chromeCastSource, chromeCastDestination);
                        LoadMedia();
                    }
                }
            }

            if (lastVolumeSetItem != null && lastVolumeSetItem.RequestId == receiverStatusMessage!.requestId)
            {
                lastVolumeSetItem = null;
                SendVolumeSet();
            }
        }

        public void SetCallback(IDevice deviceIn, Action<byte[]> sendMessageIn, Func<bool> isDeviceConnectedIn)
        {
            device = deviceIn;
            sendMessage = sendMessageIn;
            isDeviceConnected = isDeviceConnectedIn;
            pendingStatusMessage = false;
        }

        public void OnPlayStop_Click()
        {
            if (userMode == UserMode.Stopped)
                userMode = UserMode.Playing;
            else
                userMode = UserMode.Stopped;

            PlayStop();
        }

        private void PlayStop()
        {
            switch (device.GetDeviceState())
            {
                case DeviceState.Buffering:
                case DeviceState.Playing:
                    Stop();
                    break;
                case DeviceState.LaunchingApplication:
                case DeviceState.LaunchedApplication:
                case DeviceState.LoadingMedia:
                case DeviceState.LoadingMediaCheckFirewall:
                case DeviceState.Idle:
                    LoadMedia();
                    break;
                case DeviceState.Paused:
                    PlayMedia();
                    break;
                case DeviceState.NotConnected:
                case DeviceState.Connected:
                case DeviceState.ConnectError:
                case DeviceState.Closed:
                case DeviceState.LoadCancelled:
                case DeviceState.LoadFailed:
                case DeviceState.InvalidRequest:
                case DeviceState.ReceiverNotAvailable:
                case DeviceState.ReceiverNotFound:
                case DeviceState.ReceiverIdInvalid:
                case DeviceState.Undefined:
                    LaunchAndLoadMedia();
                    break;
                case DeviceState.Disposed:
                    break;
                default:
                    break;
            }
        }

        public void Disconnect()
        {
            Connected = false;
        }

        public void Dispose()
        {
            IsDisposed = true;
            userMode = UserMode.Stopped;
        }

        public UserMode GetUserMode()
        {
            return userMode;
        }
    }
}
