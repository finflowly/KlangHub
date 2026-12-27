using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Google.Protobuf;
using KlangHub.Communication;
using KlangHub.ProtocolBuffer;
using Xunit;

namespace KlangHub.Tests.Communication
{
    public class DeviceReceiveBufferTests
    {
        private static readonly TimeSpan LongEnoughToBeAHang = TimeSpan.FromSeconds(2);

        private static CastMessage AMessage(string payload) => new CastMessage
        {
            ProtocolVersion = CastMessage.Types.ProtocolVersion.Castv210,
            SourceId = "receiver-0",
            DestinationId = "sender-0",
            PayloadType = CastMessage.Types.PayloadType.String,
            Namespace = "urn:x-cast:com.google.cast.receiver",
            PayloadUtf8 = payload
        };

        private static byte[] Framed(CastMessage message)
        {
            var body = message.ToByteArray();
            var length = BitConverter.GetBytes(body.Length).Reverse().ToArray();
            return length.Concat(body).ToArray();
        }

        private static byte[] FramedWithClaimedLength(int claimedLength, params byte[] body)
            => BitConverter.GetBytes(claimedLength).Reverse().Concat(body).ToArray();

        private static (DeviceReceiveBuffer buffer, List<CastMessage> received) ABuffer()
        {
            var received = new List<CastMessage>();
            var buffer = new DeviceReceiveBuffer();
            buffer.SetCallback(received.Add);
            return (buffer, received);
        }

        private static bool Finishes(Action work)
            => Task.Run(work).Wait(LongEnoughToBeAHang);

        [Fact]
        public void A_frame_split_across_two_reads_still_arrives()
        {
            var (buffer, received) = ABuffer();
            var wire = Framed(AMessage("{\"type\":\"RECEIVER_STATUS\"}"));
            var half = wire.Length / 2;

            Assert.True(Finishes(() =>
            {
                buffer.OnReceive(wire.Take(half).ToArray());
                buffer.OnReceive(wire.Skip(half).ToArray());
            }), "the parser never returned - an incomplete frame must not spin");

            var message = Assert.Single(received);
            Assert.Equal("{\"type\":\"RECEIVER_STATUS\"}", message.PayloadUtf8);
        }

        [Fact]
        public void Two_frames_in_one_read_both_arrive()
        {
            var (buffer, received) = ABuffer();
            var wire = Framed(AMessage("{\"requestId\":1}")).Concat(Framed(AMessage("{\"requestId\":2}"))).ToArray();

            Assert.True(Finishes(() => buffer.OnReceive(wire)), "the parser never returned");

            Assert.Equal(
                new[] { "{\"requestId\":1}", "{\"requestId\":2}" },
                received.Select(m => m.PayloadUtf8).ToArray());
        }

        [Fact]
        public void A_frame_arriving_one_byte_at_a_time_still_arrives()
        {
            var (buffer, received) = ABuffer();
            var wire = Framed(AMessage("{\"requestId\":7}"));

            Assert.True(Finishes(() =>
            {
                foreach (var b in wire)
                    buffer.OnReceive(new[] { b });
            }), "the parser never returned");

            Assert.Equal("{\"requestId\":7}", Assert.Single(received).PayloadUtf8);
        }

        [Fact]
        public void A_negative_length_is_dropped_rather_than_thrown()
        {
            var (buffer, received) = ABuffer();

            Assert.True(Finishes(() => buffer.OnReceive(FramedWithClaimedLength(-1, 1, 2, 3, 4))),
                "the parser never returned");

            Assert.Empty(received);
        }

        [Fact]
        public void An_impossibly_large_length_is_dropped_rather_than_allocated()
        {
            var (buffer, received) = ABuffer();

            Assert.True(Finishes(() => buffer.OnReceive(FramedWithClaimedLength(int.MaxValue, 1, 2, 3, 4))),
                "the parser never returned");

            Assert.Empty(received);
        }

        [Fact]
        public void Rubbish_between_two_good_frames_does_not_cost_the_second_one()
        {
            var (buffer, received) = ABuffer();
            var wire = FramedWithClaimedLength(3, 0xFF, 0xFF, 0xFF)
                .Concat(Framed(AMessage("{\"requestId\":9}")))
                .ToArray();

            Assert.True(Finishes(() => buffer.OnReceive(wire)), "the parser never returned");

            Assert.Equal("{\"requestId\":9}", Assert.Single(received).PayloadUtf8);
        }

        [Fact]
        public void A_zero_length_frame_is_skipped_without_stopping_the_stream()
        {
            var (buffer, received) = ABuffer();
            var wire = FramedWithClaimedLength(0).Concat(Framed(AMessage("{\"requestId\":4}"))).ToArray();

            Assert.True(Finishes(() => buffer.OnReceive(wire)), "the parser never returned");

            Assert.Equal("{\"requestId\":4}", Assert.Single(received).PayloadUtf8);
        }
    }
}
