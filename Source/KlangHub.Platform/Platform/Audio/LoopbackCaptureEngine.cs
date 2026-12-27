using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Timers;
using KlangHub.Streaming;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace KlangHub.Platform.Audio
{
    public sealed class LoopbackCaptureEngine : IAudioCaptureEngine
    {
        private WasapiRecorder? soundIn;
        private bool isRecording = false;
        private WaveFormat? waveFormat;
        private DateTime latestDataAvailable;
        private System.Timers.Timer? dataAvailableTimer;
        private System.Timers.Timer? getDevicesTimer;
        private readonly ILogger logger;
        private BufferBlock bufferCaptured = null!, bufferSend = null!;
        private readonly object bufferSwapSync = new();
        private AudioCaptureSettings settings = null!;

        private readonly object startSync = new();
        private int scanning;

        internal Func<bool>? CaptureStarter { get; set; }
        internal Func<IReadOnlyList<AudioCaptureDevice>>? DeviceLister { get; set; }
        internal Func<AudioCaptureDevice?>? DefaultFinder { get; set; }

        private sealed class EventLoopState
        {
            public volatile bool Run = true;
            public int Active;
        }

        private EventLoopState? eventLoop;
        private int eventLoopStarted;

        public event EventHandler<AudioFrame>? DataAvailable;
        public event EventHandler<byte[]>? LevelSampled;
        public event EventHandler<AudioDeviceListEventArgs>? DevicesChanged;
        public event EventHandler<IReadOnlyList<OutputLevel>>? OutputsMeasured;

        private OutputWatcher? outputWatcher;
        private bool watchClosely;

        public bool WatchOutputsClosely
        {
            get => watchClosely;
            set
            {
                watchClosely = value;
                if (outputWatcher != null) outputWatcher.Closely = value;
            }
        }

        public LoopbackCaptureEngine(ILogger loggerIn)
        {
            logger = loggerIn;
        }

        public void Start(AudioCaptureSettings settingsIn)
        {
            if (settingsIn == null)
                return;

            settings = settingsIn;
            wanted = true;

            EnsureEventLoop();

            DoStart(null, null);

            if (DeviceLister == null)
                outputWatcher ??= new OutputWatcher(levels => OutputsMeasured?.Invoke(this, levels), logger) { Closely = watchClosely };

            getDevicesTimer = new System.Timers.Timer
            {
                Interval = 15000,
                Enabled = true
            };
            getDevicesTimer.Elapsed += new ElapsedEventHandler(DoStart);
            getDevicesTimer.Start();
        }

        private void DoStart(object? sender, ElapsedEventArgs? e)
        {
            if (Interlocked.Exchange(ref scanning, 1) != 0)
                return;

            try
            {
                ScanDevices();
                StartRecording();
            }
            catch (Exception ex)
            {
                logger.Log(ex, "LoopbackCaptureEngine.DoStart");
            }
            finally
            {
                Volatile.Write(ref scanning, 0);
            }
        }

        private void StartRecording()
        {
            lock (startSync)
            {
                var back = isRecording && ChosenIsBack();
                if (isRecording && !back && !AppChanged())
                    return;

                if (isRecording)
                    StopRecording();

                StartSilenceCheckTimer();
                StartConfiguredDevice();
            }
        }

        public bool Apply(AudioCaptureSettings settingsIn)
        {
            if (settingsIn == null)
                return false;

            lock (startSync)
            {
                settings = settingsIn;
                wanted = true;
                returnsTried = 0;
                StopRecording();
                StartSilenceCheckTimer();
                return StartConfiguredDevice();
            }
        }

        internal Func<string, int?> AppFinder { get; set; } = SoundingApps.FindRoot;

        private int? appProcess;
        private System.Threading.Timer? standIn;

        private bool AppChanged()
        {
            var app = settings?.OnlyThisApp;
            return !string.IsNullOrEmpty(app) && (standIn != null || appProcess != null) && AppFinder(app) != appProcess;
        }

        private bool StartAppCapture(string app)
        {
            var rate = 48000;
            var format = new WaveFormat(rate, settings.StreamFormat == SupportedStreamFormat.Wav_32bit ? 32
                : settings.StreamFormat is SupportedStreamFormat.Wav_16bit or SupportedStreamFormat.Wav ? 16 : 24, 2);
            appProcess = SoundingApps.Supported ? AppFinder(app) : null;
            if (appProcess is not { } id)
            {
                logger.Log(SoundingApps.Supported
                    ? $"{app} is not running. The speakers hear silence until it starts."
                    : "Transmitting a single app needs Windows 11.");
                StandInWithSilence(format);
                return true;
            }

            try
            {
                var recorder = System.Threading.Tasks.Task.Run(() => new WasapiRecorderBuilder()
                    .WithProcessLoopback((uint)id, ProcessLoopbackMode.IncludeTargetProcessTree)
                    .WithFormat(format)
                    .WithMmcssThreadPriority("Pro Audio")
                    .BuildAsync()).GetAwaiter().GetResult();
                Begin(recorder);
                logger.Log($"Transmitting only {app}: {waveFormat!.SampleRate} Hz, {waveFormat.BitsPerSample} bit");
            }
            catch (Exception ex)
            {
                logger.Log(ex, $"Capturing only {app}");
                StandInWithSilence(format);
            }

            return true;
        }

        private void StandInWithSilence(WaveFormat format)
        {
            waveFormat = format;
            PrepareBuffers(format);
            var started = Stopwatch.GetTimestamp();
            long sent = 0;
            var beat = new object();
            standIn = new System.Threading.Timer(_ =>
            {
                lock (beat)
                {
                    var due = (long)(Stopwatch.GetElapsedTime(started).TotalSeconds * format.SampleRate);
                    var frames = (int)Math.Min(due - sent, format.SampleRate / 4);
                    sent = due;
                    if (frames <= 0)
                        return;

                    latestDataAvailable = DateTime.UtcNow;
                    lock (bufferSwapSync)
                        bufferCaptured.Add(new byte[frames * format.BlockAlign]);
                }
            }, null, 50, 50);
            isRecording = true;
            EnsureEventLoop();
        }

        private void PrepareBuffers(WaveFormat format)
        {
            var bytesPerSecond = format.SampleRate * format.Channels * (format.BitsPerSample / 8);
            lock (bufferSwapSync)
            {
                bufferCaptured = new BufferBlock() { Data = new byte[bytesPerSecond / 2] };
                bufferSend = new BufferBlock() { Data = new byte[bytesPerSecond / 2] };
            }
        }

        private void Begin(WasapiRecorder recorder)
        {
            soundIn = recorder;
            waveFormat = recorder.WaveFormat;
            recorder.DataAvailable += OnDataAvailable;
            recorder.RecordingStopped += OnRecordingStopped;
            PrepareBuffers(recorder.WaveFormat);
            recorder.StartRecording();
            isRecording = true;
            EnsureEventLoop();
        }

        private string? capturedId;
        private int returnsTried;

        private bool ChosenIsBack()
        {
            var chosen = settings?.DeviceId;
            if (capturedId == null || capturedId == chosen || !string.IsNullOrEmpty(settings?.OnlyThisApp)
                || !CaptureOrder.ShouldReturn(capturedId, chosen, EnumerateEndpoints().Any(d => d.ID == chosen), returnsTried))
                return false;

            returnsTried++;
            return true;
        }

        private static string? StandardId()
        {
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                return device.ID;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private bool StartConfiguredDevice()
        {
            if (!string.IsNullOrEmpty(settings?.OnlyThisApp))
                return StartAppCapture(settings.OnlyThisApp);

            if (CaptureStarter != null)
                return CaptureStarter();

            var devices = EnumerateEndpoints();
            if (devices.Count == 0)
            {
                logger.Log(KlangHub.Properties.Strings.MessageBox_NoRecordingDevices);
                return false;
            }

            foreach (var id in CaptureOrder.For(devices.Select(d => (d.ID, ToAudioFlow(d.DataFlow))), settings?.DeviceId, StandardId()))
            {
                if (!TryStartCapture(devices.First(d => d.ID == id)))
                    continue;

                capturedId = id;
                return true;
            }

            logger.Log($"NO AUDIO: capture could not be started on any of the {devices.Count} endpoints. " +
                       "Nothing will be streamed until this succeeds - see the errors above for why.");
            return false;
        }

        private bool TryStartCapture(MMDevice recordingDevice)
        {
            if (recordingDevice == null)
                return false;

            try
            {
                WaveFormat mixFormat;
                using (var probe = recordingDevice.CreateAudioClient())
                    mixFormat = probe.MixFormat;

                WaveFormat captureFormat = mixFormat;
                var selectedFormat = settings.StreamFormat;
                var convertMultiChannelToStereo = settings.ConvertMultiChannelToStereo;
                var nrChannels = convertMultiChannelToStereo ? mixFormat.Channels : 2;
                var rate = System.Math.Min(mixFormat.SampleRate, 48000);
                switch (selectedFormat)
                {
                    case SupportedStreamFormat.Wav:
                        captureFormat = new WaveFormat(44100, 16, nrChannels);
                        break;
                    case SupportedStreamFormat.Mp3_320:
                    case SupportedStreamFormat.Mp3_128:
                        captureFormat = new WaveFormat(rate, 24, 2);
                        break;
                    case SupportedStreamFormat.Wav_16bit:
                        captureFormat = new WaveFormat(rate, 16, nrChannels);
                        break;
                    case SupportedStreamFormat.Wav_24bit:
                        captureFormat = new WaveFormat(rate, 24, nrChannels);
                        break;
                    case SupportedStreamFormat.Wav_32bit:
                        captureFormat = new WaveFormat(rate, 32, nrChannels);
                        break;
                    case SupportedStreamFormat.Flac:
                    case SupportedStreamFormat.Flac_16bit:
                        captureFormat = new WaveFormat(rate, 24, nrChannels);
                        break;
                    default:
                        break;
                }
                var builder = new WasapiRecorderBuilder()
                    .WithDevice(recordingDevice)
                    .WithFormat(captureFormat)
                    .WithMmcssThreadPriority("Pro Audio");

                if (recordingDevice.DataFlow == DataFlow.Render)
                    builder = builder.WithLoopbackCapture();

                Begin(builder.Build());
                logger.Log($"Stream format set to {waveFormat!.Encoding} {waveFormat.SampleRate} {waveFormat.BitsPerSample} bit");
                logger.Log($"Capture latency {soundIn!.LatencyMilliseconds:F1} ms, MMCSS \"Pro Audio\"");

                return true;
            }
            catch (Exception ex)
            {
                logger.Log(ex, "Error initializing the recording device:");
            }

            return false;
        }

        private void OnDataAvailable(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags,
                                     long devicePosition, long qpcPosition)
        {
            if (soundIn == null || soundIn.WaveFormat == null)
                return;

            latestDataAvailable = DateTime.UtcNow;
            lastCaptureQpc = qpcPosition;

            lock (bufferSwapSync)
                bufferCaptured.Add(buffer);
        }

        private long lastCaptureQpc;

        public IReadOnlyList<AudioCaptureDevice> GetDevices()
        {
            var devices = new List<AudioCaptureDevice>();
            foreach (var endpoint in EnumerateEndpoints())
            {
                try
                {
                    devices.Add(ToDevice(endpoint));
                }
                catch (Exception ex)
                {
                    logger.Log(ex, "LoopbackCaptureEngine.GetDevices: skipping an endpoint that does not answer");
                }
            }

            return devices;
        }

        public AudioCaptureDevice GetDefaultDevice()
        {
            try
            {
                var enumerator = new MMDeviceEnumerator();
                return ToDevice(enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia));
            }
            catch (Exception ex)
            {
                logger.Log(ex, "LoopbackCaptureEngine.GetDefaultDevice");
                return null!;
            }
        }

        private void ScanDevices()
        {
            try
            {
                var devices = DeviceLister != null ? DeviceLister() : GetDevices();
                if (devices.Count == 0)
                    return;

                var defaultDevice = (DefaultFinder != null ? DefaultFinder() : GetDefaultDevice()) ?? devices.FirstOrDefault(d => d.Flow == AudioFlow.Render) ?? devices[0];
                DevicesChanged?.Invoke(this, new AudioDeviceListEventArgs(devices, defaultDevice));
            }
            catch (Exception ex)
            {
                logger.Log(ex, "LoopbackCaptureEngine.ScanDevices");
            }
        }

        private static List<MMDevice> EnumerateEndpoints()
        {
            var enumerator = new MMDeviceEnumerator();
            return enumerator.EnumerateAudioEndPoints(DataFlow.All, DeviceState.Active).ToList();
        }

        private static AudioCaptureDevice ToDevice(MMDevice device)
        {
            if (device == null)
                return null!;

            using var client = device.CreateAudioClient();
            var mix = client.MixFormat;
            return new AudioCaptureDevice(
                device.ID,
                device.FriendlyName,
                ToAudioFlow(device.DataFlow),
                mix.SampleRate,
                mix.Channels);
        }

        private static AudioFlow ToAudioFlow(DataFlow flow) => flow switch
        {
            DataFlow.Render => AudioFlow.Render,
            DataFlow.Capture => AudioFlow.Capture,
            _ => AudioFlow.All
        };

        internal int ActiveEventLoops
        {
            get
            {
                var state = eventLoop;
                return state == null ? 0 : Volatile.Read(ref state.Active);
            }
        }

        internal void EnsureEventLoop()
        {
            if (Interlocked.CompareExchange(ref eventLoopStarted, 1, 0) != 0)
                return;

            var state = new EventLoopState();
            eventLoop = state;

            new Thread(EventLoopBody)
            {
                Name = "Loopback Event Thread",
                IsBackground = true
            }.Start(Tuple.Create(new WeakReference<LoopbackCaptureEngine>(this), state));
        }

        private void StopEventLoop()
        {
            var state = eventLoop;
            if (state != null)
                state.Run = false;
        }

        private static void EventLoopBody(object? param)
        {
            var carrier = (Tuple<WeakReference<LoopbackCaptureEngine>, EventLoopState>)param!;
            var thisRef = carrier.Item1;
            var state = carrier.Item2;
            Interlocked.Increment(ref state.Active);
            try
            {
                while (state.Run)
                {
                    if (!thisRef.TryGetTarget(out LoopbackCaptureEngine? engine) || engine == null)
                    {
                        return;
                    }

                    if (!engine.wanted || engine.bufferSend == null)
                    {
                        engine = null;
                        Thread.Sleep(10);
                        continue;
                    }

                    engine.SwapBuffer();
                    if (engine.bufferSend.Used > 0)
                    {
                        var bytes = engine.bufferSend.Data.AsSpan(0, engine.bufferSend.Used).ToArray();
                        engine.bufferSend.Used = 0;
                        engine.Deliver(bytes);
                    }

                    engine = null;
                    Thread.Sleep(1);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.ToString());

                if (Debugger.IsAttached)
                {
                    Debugger.Break();
                }
            }
            finally
            {
                Interlocked.Decrement(ref state.Active);
            }
        }

        internal void Deliver(byte[] bytes)
        {
            try
            {
                RaiseDataAvailable(bytes);
                LevelSampled?.Invoke(this, bytes);
            }
            catch (Exception ex)
            {
                logger.Log(ex, "LoopbackCaptureEngine.Deliver");
            }
        }

        private void OnRecordingStopped(object? sender, StoppedEventArgs e)
        {
            if (isRecording)
            {
                logger.Log("Capture lost: the audio output went away" + (e.Exception == null ? "" : " (" + e.Exception.Message + ")")
                           + ". Starting again; the speakers get silence until then.");

                StopRecording();
                System.Threading.Tasks.Task.Run(StartAgain);
            }
        }

        private volatile bool wanted;
        private int startingAgain;

        private void StartAgain()
        {
            if (Interlocked.Exchange(ref startingAgain, 1) != 0)
                return;

            try
            {
                for (var wait = 250; wanted && !isRecording; wait = Math.Min(wait * 2, 4000))
                {
                    Thread.Sleep(wait);
                    if (wanted && !isRecording)
                        DoStart(null, null);
                }
            }
            finally
            {
                Volatile.Write(ref startingAgain, 0);
            }
        }

        internal void PretendToRecord(WaveFormat format)
        {
            waveFormat = format;
            PrepareBuffers(format);
            isRecording = true;
        }

        internal void LoseTheOutput() => OnRecordingStopped(this, new StoppedEventArgs());

        private void StartSilenceCheckTimer()
        {
            if (dataAvailableTimer == null)
            {
                latestDataAvailable = silentUntil = DateTime.UtcNow;
                dataAvailableTimer = new System.Timers.Timer
                {
                    Interval = 100,
                    Enabled = true
                };
                dataAvailableTimer.Elapsed += new ElapsedEventHandler(OnCheckForSilence);
                dataAvailableTimer.Start();
            }
        }

        private static readonly TimeSpan QuietBeforeSilence = TimeSpan.FromSeconds(0.5);
        private static readonly TimeSpan MostSilenceAtOnce = TimeSpan.FromSeconds(0.25);
        private static readonly TimeSpan LongestGapToFill = TimeSpan.FromSeconds(10);
        private readonly object silenceGate = new();
        private DateTime silentUntil;

        private void OnCheckForSilence(object? sender, ElapsedEventArgs e)
        {
            if (!Monitor.TryEnter(silenceGate))
                return;

            try
            {
                var now = DateTime.UtcNow;
                var format = waveFormat;
                if (format == null || !wanted || now - latestDataAvailable < QuietBeforeSilence)
                    return;

                var from = silentUntil > latestDataAvailable ? silentUntil : latestDataAvailable;
                if (now - from > LongestGapToFill)
                    from = now - MostSilenceAtOnce;

                var length = now - from < MostSilenceAtOnce ? now - from : MostSilenceAtOnce;
                var silence = new byte[(int)(length.TotalSeconds * format.SampleRate) * format.BlockAlign];
                lock (bufferSwapSync)
                {
                    if (bufferCaptured != null && bufferCaptured.Add(silence))
                        silentUntil = from + length;
                }
            }
            finally
            {
                Monitor.Exit(silenceGate);
            }
        }

        private void RaiseDataAvailable(byte[] bytes)
        {
            var wf = waveFormat;
            if (wf == null || bytes == null)
                return;

            DataAvailable?.Invoke(this, new AudioFrame(bytes, wf.SampleRate, wf.BitsPerSample, wf.Channels));
        }

        private void SwapBuffer()
        {
            lock (bufferSwapSync)
            {
                var tmp = bufferCaptured;
                bufferCaptured = bufferSend;
                bufferSend = tmp;
            }
        }

        public void Stop()
        {
            wanted = false;
            StopRecording();
        }

        private void StopRecording()
        {
            isRecording = false;
            appProcess = null;
            standIn?.Dispose();
            standIn = null;

            var recorder = soundIn;
            soundIn = null;
            if (recorder == null)
                return;

            recorder.DataAvailable -= OnDataAvailable;
            recorder.RecordingStopped -= OnRecordingStopped;

            new Thread(() => ShutDownRecorder(recorder))
            {
                Name = "Loopback Capture Shutdown",
                IsBackground = true,
            }.Start();
        }

        private void ShutDownRecorder(WasapiRecorder recorder)
        {
            try
            {
                for (int i = 0; i < 150 && recorder.CaptureState != CaptureState.Stopped; i++)
                {
                    recorder.StopRecording();
                    Thread.Sleep(20);
                }

                if (recorder.CaptureState != CaptureState.Stopped)
                    logger.Log("Capture did not stop within three seconds; releasing it anyway.");

                recorder.Dispose();
            }
            catch (Exception ex)
            {
                logger.Log(ex, "LoopbackCaptureEngine.ShutDownRecorder");
            }
        }

        public void Restart()
        {
            wanted = true;
            lock (startSync)
                StopRecording();

            ScanDevices();
            StartRecording();
        }

        public void Dispose()
        {
            wanted = false;
            StopRecording();
            StopEventLoop();
            outputWatcher?.Dispose();
            dataAvailableTimer?.Close();
            dataAvailableTimer?.Dispose();
            getDevicesTimer?.Close();
            getDevicesTimer?.Dispose();
        }
    }
}
