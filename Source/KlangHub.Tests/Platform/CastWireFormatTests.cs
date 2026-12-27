using System.Linq;
using System.Text;
using Google.Protobuf;
using KlangHub.Communication;
using KlangHub.ProtocolBuffer;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class CastWireFormatTests
    {
        private static CastMessage Connect()
            => new ChromeCastMessages().GetConnectMessage();

        [Fact]
        public void The_version_and_payload_type_are_on_the_wire_even_though_both_are_zero()
        {
            var bytes = Connect().ToByteArray();

            Assert.Equal(new byte[] { 0x08, 0x00 }, bytes.Take(2).ToArray());

            var reparsed = CastMessage.Parser.ParseFrom(bytes);
            Assert.True(reparsed.HasProtocolVersion, "protocol_version was not written - a plain proto3 translation");
            Assert.True(reparsed.HasPayloadType, "payload_type was not written - a plain proto3 translation");
            Assert.Equal(CastMessage.Types.PayloadType.String, reparsed.PayloadType);
        }

        [Fact]
        public void A_frame_without_those_two_fields_is_recognisably_different()
        {
            var bare = new CastMessage
            {
                SourceId = "sender-0",
                DestinationId = "receiver-0",
                Namespace = "urn:x-cast:com.google.cast.tp.connection",
                PayloadUtf8 = "{}",
            };

            Assert.False(bare.HasProtocolVersion);
            Assert.False(bare.HasPayloadType);
            Assert.True(Connect().ToByteArray().Length > bare.ToByteArray().Length);
        }

        [Fact]
        public void The_frame_carries_the_fields_a_receiver_routes_on()
        {
            var message = Connect();

            Assert.Equal("sender-0", message.SourceId);
            Assert.Equal("receiver-0", message.DestinationId);
            Assert.Equal("urn:x-cast:com.google.cast.tp.connection", message.Namespace);
            Assert.Equal(CastMessage.Types.ProtocolVersion.Castv210, message.ProtocolVersion);
            Assert.Equal(CastMessage.Types.PayloadType.String, message.PayloadType);
            Assert.Contains("\"type\":\"CONNECT\"", message.PayloadUtf8);
        }

        [Fact]
        public void What_we_write_is_what_a_receiver_reads_back()
        {
            var original = new ChromeCastMessages().GetReceiverStatusMessage(42);

            var parsed = CastMessage.Parser.ParseFrom(original.ToByteArray());

            Assert.Equal(original.SourceId, parsed.SourceId);
            Assert.Equal(original.DestinationId, parsed.DestinationId);
            Assert.Equal(original.Namespace, parsed.Namespace);
            Assert.Equal(original.PayloadUtf8, parsed.PayloadUtf8);
            Assert.Equal(original.ProtocolVersion, parsed.ProtocolVersion);
            Assert.Equal(original.PayloadType, parsed.PayloadType);
        }

        [Fact]
        public void The_length_prefix_is_four_bytes_big_endian()
        {
            var messages = new ChromeCastMessages();
            var message = messages.GetConnectMessage();
            var framed = messages.MessageToByteArray(message);
            var body = message.ToByteArray();

            Assert.Equal(body.Length + 4, framed.Length);
            Assert.Equal(0x00, framed[0]);
            Assert.Equal(0x00, framed[1]);
            Assert.Equal((byte)(body.Length >> 8), framed[2]);
            Assert.Equal((byte)(body.Length & 0xFF), framed[3]);
            Assert.Equal(body, framed.Skip(4).ToArray());
        }

        [Fact]
        public void A_frame_captured_from_a_real_device_still_parses()
        {
            var payload = "{\"type\":\"CLOSE\"}";
            var wire = new System.Collections.Generic.List<byte> { 0x08, 0x00 };
            void Add(int tag, string value)
            {
                wire.Add((byte)tag);
                var utf8 = Encoding.UTF8.GetBytes(value);
                wire.Add((byte)utf8.Length);
                wire.AddRange(utf8);
            }
            Add(0x12, "receiver-0");
            Add(0x1A, "sender-0");
            Add(0x22, "urn:x-cast:com.google.cast.tp.connection");
            wire.AddRange(new byte[] { 0x28, 0x00 });
            Add(0x32, payload);

            var parsed = CastMessage.Parser.ParseFrom(wire.ToArray());

            Assert.Equal("receiver-0", parsed.SourceId);
            Assert.Equal("sender-0", parsed.DestinationId);
            Assert.Equal("urn:x-cast:com.google.cast.tp.connection", parsed.Namespace);
            Assert.Equal(payload, parsed.PayloadUtf8);
        }
    }
}
