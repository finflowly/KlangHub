using System;
using System.Threading;
using System.Threading.Tasks;
using KlangHub.Core.Diagnostics;
using KlangHub.Platform.Audio;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class LoopbackCaptureEngineEventLoopTests
    {
        private static LoopbackCaptureEngine NewEngine()
            => new LoopbackCaptureEngine(Substitute.For<ILogger>());

        [Fact]
        public void EnsureEventLoop_starts_exactly_one_loop_however_often_it_is_called()
        {
            var engine = NewEngine();
            try
            {
                for (int i = 0; i < 10; i++)
                    engine.EnsureEventLoop();

                Assert.Equal(1, WaitForLoops(engine, 1));
            }
            finally
            {
                engine.Dispose();
            }
        }

        [Fact]
        public async Task EnsureEventLoop_starts_exactly_one_loop_when_called_from_many_threads_at_once()
        {
            var engine = NewEngine();
            try
            {
                var start = new ManualResetEventSlim();
                var callers = new Task[8];
                for (int t = 0; t < callers.Length; t++)
                {
                    callers[t] = Task.Run(() =>
                    {
                        start.Wait(TestContext.Current.CancellationToken);
                        engine.EnsureEventLoop();
                    }, TestContext.Current.CancellationToken);
                }

                start.Set();

                var all = Task.WhenAll(callers);
                Assert.Same(all, await Task.WhenAny(all, Task.Delay(TimeSpan.FromSeconds(10),
                                                                   TestContext.Current.CancellationToken)));
                await all;

                Assert.Equal(1, WaitForLoops(engine, 1));
            }
            finally
            {
                engine.Dispose();
            }
        }

        [Fact]
        public void Dispose_ends_the_event_loop()
        {
            var engine = NewEngine();
            engine.EnsureEventLoop();
            Assert.Equal(1, WaitForLoops(engine, 1));

            engine.Dispose();

            Assert.Equal(0, WaitForLoops(engine, 0));
        }

        private static int WaitForLoops(LoopbackCaptureEngine engine, int expected)
        {
            for (int i = 0; i < 200 && engine.ActiveEventLoops != expected; i++)
                Thread.Sleep(10);

            return engine.ActiveEventLoops;
        }
    }
}
