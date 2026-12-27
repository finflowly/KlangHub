using System;
using System.Collections.Generic;

namespace KlangHub.Core.Streaming
{
    public sealed class AudioRingBuffer
    {
        private readonly object gate = new object();
        private readonly Queue<byte[]> blocks = new Queue<byte[]>();
        private long byteCount;
        private long capacityBytes;

        public AudioRingBuffer(long capacityBytes)
        {
            this.capacityBytes = Math.Max(0, capacityBytes);
        }

        public long CapacityBytes
        {
            get { lock (gate) return capacityBytes; }
            set { lock (gate) capacityBytes = Math.Max(0, value); }
        }

        public long ByteCount
        {
            get { lock (gate) return byteCount; }
        }

        public void Add(byte[] block)
        {
            if (block == null || block.Length == 0)
                return;

            lock (gate)
            {
                blocks.Enqueue(block);
                byteCount += block.Length;

                while (blocks.Count > 0 && byteCount - blocks.Peek().Length > capacityBytes)
                    byteCount -= blocks.Dequeue().Length;
            }
        }

        public byte[] ToArray()
        {
            lock (gate)
            {
                if (byteCount == 0)
                    return Array.Empty<byte>();

                var result = new byte[byteCount];
                var at = 0;
                foreach (var block in blocks)
                {
                    Buffer.BlockCopy(block, 0, result, at, block.Length);
                    at += block.Length;
                }

                return result;
            }
        }

        public void Clear()
        {
            lock (gate)
            {
                blocks.Clear();
                byteCount = 0;
            }
        }
    }
}
