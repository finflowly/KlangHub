using System;

namespace KlangHub.Streaming
{
    public class BufferBlock
    {
        public byte[] Data = null!;
        public int Used;

        public long DroppedBytes { get; private set; }

        private int SpaceLeft => Data.Length - Used;

        internal bool Add(byte[] dataArray, int numberOfBytes)
            => Add(new ReadOnlySpan<byte>(dataArray, 0, numberOfBytes));

        internal bool Add(ReadOnlySpan<byte> data)
        {
            if (data.Length > SpaceLeft)
            {
                DroppedBytes += data.Length;
                return false;
            }

            data.CopyTo(new Span<byte>(Data, Used, data.Length));
            Used += data.Length;
            return true;
        }

        public long TakeDroppedBytes()
        {
            var dropped = DroppedBytes;
            DroppedBytes = 0;
            return dropped;
        }
    }
}
