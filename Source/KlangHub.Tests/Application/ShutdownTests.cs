using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using KlangHub.Application;
using KlangHub.Core.Diagnostics;
using KlangHub.Platform.NowPlaying;
using KlangHub.Streaming;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Application
{
    public class ShutdownTests
    {
        [Fact]
        public async Task A_listener_that_is_stopped_lets_go_of_its_thread()
        {
            var token = TestContext.Current.CancellationToken;
            var intake = new HttpRequestIntake("test");
            var listening = Task.Run(() => intake.Listen(new IPEndPoint(IPAddress.Loopback, 0), (_, _) => { }, Substitute.For<ILogger>()), token);
            while (intake.EndPoint == null)
                await Task.Delay(10, token);
            await Task.Delay(100, token);

            intake.Stop();

            await listening.WaitAsync(TimeSpan.FromSeconds(3), token);
        }

        [Fact]
        public void A_background_task_that_failed_does_not_break_the_shutdown()
        {
            var tasks = new TasksToCancel();
            using var running = new ManualResetEventSlim();
            tasks.Add(() =>
            {
                running.Set();
                Thread.Sleep(300);
                throw new InvalidOperationException();
            });
            running.Wait(TestContext.Current.CancellationToken);

            Assert.Null(Record.Exception(tasks.Dispose));
        }

        [Fact]
        public void The_cover_catalogue_is_told_the_version_that_is_really_asking()
        {
            var version = typeof(RadioCoverService).Assembly.GetName().Version!.ToString(3);

            Assert.StartsWith("KlangHub/" + version + " ", RadioCoverService.UserAgent);
        }
    }
}
