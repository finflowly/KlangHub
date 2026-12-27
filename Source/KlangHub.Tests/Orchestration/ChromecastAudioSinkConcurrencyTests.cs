using System;
using System.Threading;
using System.Threading.Tasks;
using KlangHub.Application;
using KlangHub.Application.Orchestration;
using KlangHub.Core.Audio;
using KlangHub.Core.Diagnostics;
using KlangHub.Core.Models;
using KlangHub.Platform.Audio;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Orchestration
{
    public class ChromecastAudioSinkConcurrencyTests
    {
        private sealed class ReentrancyProbeEncoder : IAudioEncoder
        {
            private int inside;
            public int Overlaps;
            public int Calls;

            public void Encode(byte[] pcmBytes)
            {
                Interlocked.Increment(ref Calls);
                if (Interlocked.Exchange(ref inside, 1) == 1)
                    Interlocked.Increment(ref Overlaps);

                Thread.Sleep(1);
                Volatile.Write(ref inside, 0);
            }

            public byte[] Read() => Array.Empty<byte>();

            public void Dispose() { }
        }

        [Fact]
        public async Task Write_never_enters_the_encoder_from_two_threads_at_once()
        {
            var probe = new ReentrancyProbeEncoder();
            var sink = new ChromecastAudioSink(Substitute.For<IDevices>(), Substitute.For<ILogger>())
            {
                EncoderFactory = (_, _) => probe
            };
            var device = Substitute.For<IDevice>();
            device.HasStream.Returns(true);
            device.GetDeviceState().Returns(KlangHub.Communication.DeviceState.Playing);
            sink.Playout.StartupSeconds = 0.1;
            sink.Write(new AudioFrame(new byte[48000 * 4], 48000, 16, 2));
            sink.Playout.Join(device, SupportedStreamFormat.Flac);

            var pcm = new byte[4096];
            var start = new ManualResetEventSlim();

            var writers = new Task[2];
            for (int t = 0; t < writers.Length; t++)
            {
                writers[t] = Task.Run(() =>
                {
                    start.Wait(TestContext.Current.CancellationToken);
                    for (int i = 0; i < 50; i++)
                        sink.Write(new AudioFrame(pcm, 48000, 16, 2));
                }, TestContext.Current.CancellationToken);
            }

            start.Set();

            Assert.True(await WaitForAll(writers), "the writers did not finish - the sink is deadlocked");

            Assert.True(probe.Calls > 1);
            Assert.Equal(0, probe.Overlaps);
        }

        private static async Task<bool> WaitForAll(Task[] tasks)
        {
            var all = Task.WhenAll(tasks);
            var finished = await Task.WhenAny(all, Task.Delay(TimeSpan.FromSeconds(10),
                                                             TestContext.Current.CancellationToken));
            if (finished != all)
                return false;

            await all;
            return true;
        }
    }
}
