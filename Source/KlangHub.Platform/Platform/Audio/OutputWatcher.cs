using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NAudio.CoreAudioApi;

namespace KlangHub.Platform.Audio
{
    internal sealed class OutputWatcher : IDisposable
    {
        private static readonly TimeSpan ListAge = TimeSpan.FromSeconds(3);

        private sealed record Endpoint(MMDevice Device, string Id, string Name, AudioFlow Flow, bool IsDefault, bool ForCalls);

        private readonly Action<IReadOnlyList<OutputLevel>> tell;
        private readonly ILogger logger;
        private readonly ManualResetEventSlim stop = new();
        private List<Endpoint> endpoints = new();
        private bool complained;

        public volatile bool Closely;

        public OutputWatcher(Action<IReadOnlyList<OutputLevel>> tellIn, ILogger loggerIn)
        {
            tell = tellIn;
            logger = loggerIn;
            new Thread(Watch) { Name = "Output Levels", IsBackground = true }.Start();
        }

        private void Watch()
        {
            var listed = DateTime.MinValue;
            while (!stop.Wait(Closely ? 80 : 500))
            {
                try
                {
                    if (DateTime.UtcNow - listed > ListAge)
                    {
                        List();
                        listed = DateTime.UtcNow;
                    }

                    tell(endpoints.Select(e => new OutputLevel(e.Id, e.Name, e.Flow, e.IsDefault, e.ForCalls, PeakOf(e.Device))).ToList());
                    complained = false;
                }
                catch (Exception ex)
                {
                    listed = DateTime.MinValue;
                    if (!complained)
                        logger.Log(ex, "OutputWatcher.Watch");
                    complained = true;
                }
            }

            Release();
        }

        private static float PeakOf(MMDevice device)
        {
            try { return device.AudioMeterInformation.MasterPeakValue; }
            catch (Exception) { return 0f; }
        }

        private void List()
        {
            using var enumerator = new MMDeviceEnumerator();
            var standard = IdOf(enumerator, Role.Multimedia);
            var calls = IdOf(enumerator, Role.Communications);
            var fresh = enumerator.EnumerateAudioEndPoints(DataFlow.All, NAudio.CoreAudioApi.DeviceState.Active)
                .Select(d => new Endpoint(d, d.ID, d.FriendlyName, d.DataFlow == DataFlow.Render ? AudioFlow.Render : AudioFlow.Capture,
                    d.ID == standard, d.ID == calls && calls != standard))
                .ToList();
            Release();
            endpoints = fresh;
        }

        private static string? IdOf(MMDeviceEnumerator enumerator, Role role)
        {
            try
            {
                using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, role);
                return device.ID;
            }
            catch (Exception) { return null; }
        }

        private void Release()
        {
            foreach (var endpoint in endpoints)
                endpoint.Device.Dispose();
            endpoints = new List<Endpoint>();
        }

        public void Dispose() => stop.Set();
    }
}
