using System;
using System.IO;
using System.Net.Security;
using System.Reflection;
using System.Threading.Tasks;
using KlangHub.Communication;
using KlangHub.Core.Diagnostics;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Communication
{
    public class StaleReadTests
    {
        private static readonly BindingFlags Inside = BindingFlags.NonPublic | BindingFlags.Instance;

        [Fact]
        public void The_end_of_the_old_connection_does_not_close_the_new_one()
        {
            var connection = new DeviceConnection(Substitute.For<ILogger>());
            void Set(string field, object value) => typeof(DeviceConnection).GetField(field, Inside)!.SetValue(connection, value);
            Set("sslStream", new SslStream(new MemoryStream()));
            Set("receiveBuffer", new byte[16]);

            var old = new TaskCompletionSource<int>(new SslStream(new MemoryStream()));
            old.SetException(new IOException("gone"));
            typeof(DeviceConnection).GetMethod("DataReceived", Inside)!.Invoke(connection, new object[] { old.Task });

            Assert.False((bool)typeof(DeviceConnection).GetField("IsDisposed", Inside)!.GetValue(connection)!);
        }
    }
}
