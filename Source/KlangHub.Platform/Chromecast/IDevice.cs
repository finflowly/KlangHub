using System;
using System.Net.Sockets;
using KlangHub.Communication;
using KlangHub.Communication.Classes;
using KlangHub.ProtocolBuffer;
using KlangHub.Classes;
using KlangHub.Discover;
using System.Threading;

namespace KlangHub.Application
{
    public interface IDevice
    {
        void SetDeviceState(DeviceState disposed, string? text = null);
        void Initialize(DiscoveredDevice discoveredDevice, Action<DeviceEureka> deviceInformationCallback, Action<IDevice> stopGroup, Action<Action, CancellationTokenSource?> startTaskIn, Func<IDevice, bool> isGroupStatusBlankIn, Action<bool> autoMuteIn);
        bool AddStreamingConnection(string remoteAddress, Socket socket, SupportedStreamFormat streamFormat);
        void OnGetStatus();

        void SendStageUpdate(KlangHub.Core.NowPlaying.StageUpdate update);

        void SendStageState(bool playing);

        void SendStagePosition(KlangHub.Core.NowPlaying.StagePosition position);
        void OnRecordingDataAvailable(byte[] dataToSend, AudioFormat format, int reduceLagThreshold, SupportedStreamFormat streamFormat);
        void OnClickPlayPause(object sender, EventArgs e);
        string GetUsn();
        string GetHost();
        string GetFriendlyName();
        DeviceState GetDeviceState();
        void VolumeUp();
        void VolumeDown();
        void VolumeMute();
        void VolumeSet(float level);
        void Stop(bool changeUserMode);
        void Start();
        void OnReceiveMessage(CastMessage castMessage);
        int GetPort();
        DiscoveredDevice GetDiscoveredDevice();
        void SendSilence();
        bool IsGroup();
        bool IsConnected();
        void OnVolumeUpdate(Volume volume);
        void ResumePlaying();

        string GetDeviceId();
        bool HasStream { get; }
        void RequestPosition();
        void ReloadMedia(string reason);
        void OnPlaybackReport(KlangHub.Core.Streaming.PlaybackPhase phase, double position, double at);
        void OnPlaybackError();
        Action<IDevice, KlangHub.Core.Streaming.PlaybackPhase, double, double>? PlaybackReported { get; set; }
        KlangHub.Core.Streaming.DropoutSummary Dropouts();

        void ResumeAfterConnectionLoss();
        DeviceEureka GetEureka();
        void StartTask(Action action);
        void Dispose();
        bool IsStatusTextBlank();
        string GetStatusText();
        bool IsStatusTextBlankCheck(string statusText);
        UserMode GetUserMode();
        int GetVolumeLevel();
        bool IsDisposed();
        void OnClickPlayStop();
        void CloseConnection();
    }
}
