using System;
using Google.Protobuf;
using KlangHub.ProtocolBuffer;
using KlangHub.Communication.Interfaces;

namespace KlangHub.Communication
{
    public class DeviceReceiveBuffer : IDeviceReceiveBuffer
    {
        private const int MaxFrameBytes = 64 * 1024;

        private const int LengthPrefixBytes = 4;

        private byte[] pending = Array.Empty<byte>();

        private Action<CastMessage>? onReceiveMessage;

        public void OnReceive(byte[] data)
        {
            if (data == null || data.Length == 0)
                return;

            Append(data);
            ParseMessages();
        }

        private void Append(byte[] data)
        {
            var combined = new byte[pending.Length + data.Length];
            Buffer.BlockCopy(pending, 0, combined, 0, pending.Length);
            Buffer.BlockCopy(data, 0, combined, pending.Length, data.Length);
            pending = combined;
        }

        private void ParseMessages()
        {
            var offset = 0;

            while (pending.Length - offset >= LengthPrefixBytes)
            {
                var frameSize = ReadBigEndianInt32(pending, offset);

                if (frameSize == 0)
                {
                    offset += LengthPrefixBytes;
                    continue;
                }

                if (frameSize < 0 || frameSize > MaxFrameBytes)
                {
                    pending = Array.Empty<byte>();
                    return;
                }

                if (pending.Length - offset - LengthPrefixBytes < frameSize)
                    break;

                var message = new byte[frameSize];
                Buffer.BlockCopy(pending, offset + LengthPrefixBytes, message, 0, frameSize);
                ProcessMessage(message);

                offset += LengthPrefixBytes + frameSize;
            }

            KeepRemainderFrom(offset);
        }

        private void KeepRemainderFrom(int offset)
        {
            if (offset == 0)
                return;

            var remaining = pending.Length - offset;
            var remainder = new byte[remaining];
            Buffer.BlockCopy(pending, offset, remainder, 0, remaining);
            pending = remainder;
        }

        private static int ReadBigEndianInt32(byte[] data, int offset)
            => (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];

        private void ProcessMessage(byte[] message)
        {
            CastMessage castMessage;
            try
            {
                castMessage = CastMessage.Parser.ParseFrom(message);
            }
            catch (InvalidProtocolBufferException)
            {
                return;
            }

            try
            {
                onReceiveMessage?.Invoke(castMessage);
            }
            catch (Exception)
            {
            }
        }

        public void SetCallback(Action<CastMessage> onReceiveMessageIn)
        {
            onReceiveMessage = onReceiveMessageIn;
        }
    }
}
