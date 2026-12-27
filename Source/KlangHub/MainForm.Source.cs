using System;
using System.Collections.Generic;
using KlangHub.Core.Audio;

namespace KlangHub
{
    public partial class MainForm
    {
        private readonly SourceChooser sourceChooser = new();
        private List<AudioCaptureDevice> sources = new();
        private AudioCaptureDevice? currentSource;
        private string? pinnedSource, standardSource;
        private bool? followSound;
        private bool sourceStarted;
        private UserControls.SourceList? sourceList;

        public void SetSource(string? deviceId, bool? follow)
        {
            pinnedSource = string.IsNullOrEmpty(deviceId) ? null : deviceId;
            followSound = follow ?? (pinnedSource == null ? true : null);
            if (sourceStarted) UseWantedSource(null);
        }

        public bool? GetFollowSound() => followSound;

        public string? GetPinnedSource() => followSound == true ? null : pinnedSource;

        public string GetRecordingDeviceID() => currentSource?.Id!;

        public void AddRecordingDevices(List<AudioCaptureDevice> devices, AudioCaptureDevice standard)
        {
            if (devices == null || devices.Count == 0)
                return;

            if (InvokeRequired)
            {
                Invoke(new Action(() => AddRecordingDevices(devices, standard)));
                return;
            }
            if (IsDisposed) return;

            standardSource = standard?.Id;
            sources = devices;
            followSound ??= pinnedSource == standardSource;
            UseWantedSource(null);
        }

        private void UseWantedSource(string? heard)
        {
            if (sources.Count == 0)
                return;

            var wanted = followSound == true ? heard ?? currentSource?.Id : pinnedSource;
            var outputs = sources.FindAll(d => d.Flow == AudioFlow.Render);
            var next = (followSound == true ? outputs : sources).Find(d => d.Id == wanted)
                ?? outputs.Find(d => d.Id == standardSource) ?? (outputs.Count > 0 ? outputs[0] : null);
            if (!sourceStarted || next?.Id != currentSource?.Id)
            {
                currentSource = next;
                sourceStarted = true;
                captureEngine.Apply(BuildCaptureSettings());
                PlaySilence();
                logger.Log($"Sound source: {next?.Name ?? "none"}{(followSound == true ? " (automatic)" : string.Empty)}");
            }

            var usual = next == null || next.Id == standardSource;
            Text = usual ? Properties.Strings.MainForm_Text : $"{Properties.Strings.MainForm_Text} - {next!.Name}";
            applicationLogic.SetRecordingDevice(usual ? null : next);
            sourceList?.Mark(followSound == true ? null : pinnedSource, next?.Id);
        }

        private void PickSource(string? deviceId)
        {
            followSound = deviceId == null;
            pinnedSource = deviceId;
            UseWantedSource(null);
        }

        private void OnOutputsMeasured(object? sender, IReadOnlyList<OutputLevel> levels)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            try { BeginInvoke(() => FollowOutputs(levels, DateTime.UtcNow)); }
            catch (InvalidOperationException) { }
        }

        internal void FollowOutputs(IReadOnlyList<OutputLevel> levels, DateTime now)
        {
            if (IsDisposed || !sourceStarted)
                return;

            if (sourceList is { Visible: true })
                sourceList.Measure(levels);

            var heard = sourceChooser.Choose(levels, currentSource?.Id, applicationLogic.PcRoomOutput, now);
            if (followSound == true && string.IsNullOrEmpty(applicationLogic.OnlyThisApp) && heard != currentSource?.Id)
                UseWantedSource(heard);
        }

        private AudioCaptureSettings BuildCaptureSettings()
            => new((currentSource?.Id)!, GetSelectedStreamFormat(), GetConvertMultiChannelToStereo(), applicationLogic.OnlyThisApp);

        private void PlaySilence()
        {
            wavGenerator.Stop();
            if (currentSource is not { } device)
                return;

            wavGenerator.PlaySilenceLoop(device.Name, device.SampleRate, device.Channels);
        }
    }
}
