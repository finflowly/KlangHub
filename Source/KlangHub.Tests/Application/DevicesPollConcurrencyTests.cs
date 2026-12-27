using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using KlangHub.Application;
using KlangHub.Communication;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Application
{
    public class DevicesPollConcurrencyTests
    {
        private static List<IDevice> ListInside(Devices devices)
        {
            var field = typeof(Devices).GetField("deviceList", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.NotNull(field);
            return (List<IDevice>)field!.GetValue(devices)!;
        }

        private static IDevice AQuietDevice()
        {
            var device = Substitute.For<IDevice>();
            device.GetDeviceState().Returns(DeviceState.Idle);
            return device;
        }

        [Fact]
        public async Task Polling_survives_a_device_appearing_while_the_list_is_walked()
        {
            var devices = new Devices();
            var list = ListInside(devices);
            for (var i = 0; i < 200; i++)
                list.Add(AQuietDevice());

            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            Exception? discoveryFailure = null;

            var discovering = Task.Run(() =>
            {
                try
                {
                    while (!stop.IsCancellationRequested)
                    {
                        lock (list)
                        {
                            list.Add(AQuietDevice());
                            if (list.Count > 400)
                                list.RemoveAt(list.Count - 1);
                        }
                    }
                }
                catch (Exception ex)
                {
                    discoveryFailure = ex;
                }
            }, TestContext.Current.CancellationToken);

            var polls = 0;
            while (!stop.IsCancellationRequested && polls < 2000)
            {
                devices.OnGetStatus();
                polls++;
            }

            stop.Cancel();
            await discovering;

            Assert.Null(discoveryFailure);
            Assert.True(polls > 0, "the poll never ran");
        }
    }
}
