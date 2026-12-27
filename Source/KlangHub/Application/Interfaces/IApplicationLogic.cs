using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using KlangHub.Classes;
using KlangHub.Discover;
using KlangHub.Streaming;
using NAudio.Wave;

namespace KlangHub.Application.Interfaces
{
    public interface IApplicationLogic : ICastHost
    {
        void Initialize();

        void NotifyMinimizedToTray();
        KlangHub.Comfort.ComfortService Comfort { get; }
        string? OnlyThisApp { get; set; }
        KlangHub.Comfort.ComfortPanel CreateComfortPanel(KlangHub.Comfort.ComfortPart part);
        string? PcRoomOutput { get; }
        void SetLagThreshold(int lagThreshold);
        void OnRecordingDataAvailable(AudioFrame frame);
        void OnStreamingRequestConnect(Socket handlerSocket, string httpRequest);
        void SetDependencies(IMainForm mainForm);
        void CloseApplication();
        void OnSetAutoRestart(bool autoRestart);
        void ChangeIPAddressUsed(IPAddress ipAddress);
        void ScanForDevices();
        void ResetSettings();
        void SetStreamFormat(SupportedStreamFormat format);
        void SetCulture(string culture);
        void SetStreamTitle(string title);

        void ApplyNowPlayingOptions();
        bool WasPlaying(DiscoveredDevice discoveredDevice);
        void SaveSettings();
        void SetRecordingDevice(AudioCaptureDevice? recordingDevice);
    }
}
