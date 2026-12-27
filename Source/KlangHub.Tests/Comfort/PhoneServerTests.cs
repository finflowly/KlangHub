using System;
using System.IO;
using System.Net;
using System.Text;
using KlangHub.Comfort;
using KlangHub.Core.Diagnostics;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Comfort
{
    public sealed class PhoneServerTests : IDisposable
    {
        private static readonly IPAddress Phone = IPAddress.Parse("192.168.1.50");
        private readonly string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        private readonly IRoomsRemote rooms = Substitute.For<IRoomsRemote>();
        private readonly PhonePairing pairing;
        private readonly PhoneServer server;
        private DateTime now = new(2026, 12, 27);

        public PhoneServerTests()
        {
            pairing = new PhonePairing(file, () => now);
            pairing.KeepOpen();
            server = new PhoneServer(rooms, pairing, Substitute.For<ILogger>());
            rooms.SetVolume(Arg.Any<string>(), Arg.Any<int>()).Returns(true);
            rooms.State().Returns(new RemoteState(new[] { new RemoteRoom("a", "Room", true, 30, 60) }, Array.Empty<RemoteScene>(), null, ""));
        }

        public void Dispose() => File.Delete(file);

        private string Ask(string line, string extra = "", string host = "192.168.1.2:27273", IPAddress? from = null)
            => Encoding.UTF8.GetString(server.Answer($"{line} HTTP/1.1\r\nHost: {host}\r\n{extra}\r\n", from ?? Phone));

        private string Token() => pairing.Pair(pairing.Code)!;

        [Fact]
        public void Without_a_code_nobody_sees_or_changes_anything()
        {
            Assert.StartsWith("HTTP/1.1 401", Ask("GET /state"));
            Assert.StartsWith("HTTP/1.1 401", Ask("POST /volume/a/100"));
            rooms.DidNotReceive().SetVolume(Arg.Any<string>(), Arg.Any<int>());
        }

        [Fact]
        public void With_the_code_from_the_pc_the_phone_gets_in()
        {
            var answer = Ask("POST /pair", $"X-Code: {pairing.Code}\r\n");
            var token = answer[(answer.IndexOf("token\":\"", StringComparison.Ordinal) + 8)..].Split('"')[0];

            Assert.Contains("\"maxVolume\":60", Ask("GET /state", $"X-Token: {token}\r\n"));
            Assert.StartsWith("HTTP/1.1 200", Ask("POST /volume/a/25", $"X-Token: {token}\r\n"));
            rooms.Received(1).SetVolume("a", 25);
        }

        [Fact]
        public void Reading_never_changes_anything()
        {
            Assert.StartsWith("HTTP/1.1 404", Ask("GET /volume/a/25", $"X-Token: {Token()}\r\n"));
            rooms.DidNotReceive().SetVolume(Arg.Any<string>(), Arg.Any<int>());
        }

        [Fact]
        public void A_foreign_name_or_a_foreign_network_is_turned_away()
        {
            var token = $"X-Token: {Token()}\r\n";

            Assert.StartsWith("HTTP/1.1 403", Ask("GET /state", token, host: "evil.example"));
            Assert.StartsWith("HTTP/1.1 403", Ask("GET /state", token, from: IPAddress.Parse("203.0.113.9")));
        }

        [Fact]
        public void Guessing_the_code_leads_nowhere()
        {
            var code = pairing.Code;
            for (var i = 0; i < 5; i++)
                Assert.Null(pairing.Pair("wrong"));

            Assert.Null(pairing.Pair(code));
            Assert.Null(pairing.Pair(pairing.Code));
            now = now.AddMinutes(2);
            pairing.KeepOpen();
            for (var i = 0; i < 5; i++)
                Assert.Null(pairing.Pair("wrong"));
            now = now.AddMinutes(1.5);
            pairing.KeepOpen();
            Assert.Null(pairing.Pair(pairing.Code));
            now = now.AddMinutes(1);
            pairing.KeepOpen();
            Assert.NotNull(pairing.Pair(pairing.Code));
        }

        [Fact]
        public void Guessing_from_many_addresses_changes_the_code_and_rests_for_everybody()
        {
            var time = new DateTime(2026, 1, 1);
            var shared = new PhonePairing(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "phones.json"), () => time);
            var told = 0;
            shared.CodeChanged += () => told++;
            shared.KeepOpen();
            var code = shared.Code;

            for (var i = 0; i < 19; i++)
                shared.Pair("wrong", $"192.0.2.{i}");
            Assert.Equal((code, 0), (shared.Code, told));

            shared.Pair("wrong", "192.0.2.19");
            Assert.NotEqual(code, shared.Code);
            Assert.Equal(1, told);
            Assert.Null(shared.Pair(code, "192.0.2.50"));
            Assert.Null(shared.Pair(shared.Code, "192.0.2.50"));

            time = time.AddSeconds(31);
            Assert.Null(shared.Pair(code, "192.0.2.51"));
            Assert.NotNull(shared.Pair(shared.Code, "192.0.2.50"));
        }

        [Fact]
        public void One_guest_who_guesses_does_not_lock_out_the_phone_of_the_owner()
        {
            for (var i = 0; i < 5; i++)
                Assert.Null(pairing.Pair("wrong", "192.168.1.66"));

            Assert.Null(pairing.Pair(pairing.Code, "192.168.1.66"));
            Assert.NotNull(pairing.Pair(pairing.Code, "192.168.1.50"));
        }

        [Fact]
        public void The_code_only_works_while_it_is_on_the_screen_of_the_pc()
        {
            now = now.AddMinutes(5);

            Assert.Null(pairing.Pair(pairing.Code));
        }

        [Fact]
        public void A_phone_stays_connected_after_a_restart_until_all_are_forgotten()
        {
            var token = Token();

            Assert.True(new PhonePairing(file).Knows(token));
            Assert.DoesNotContain(token, File.ReadAllText(file));
            pairing.ForgetAll();
            Assert.False(new PhonePairing(file).Knows(token));
        }

        [Fact]
        public void The_page_speaks_the_language_of_the_phone()
        {
            Assert.Contains("Code vom PC", Ask("GET /", "Accept-Language: de-DE,de;q=0.9\r\n"));
            Assert.Contains("Code from the PC", Ask("GET /", "Accept-Language: en-US\r\n"));
        }
    }
}
