using System;
using KlangHub.Core.Audio;

namespace KlangHub.Look
{
    public sealed class AudioWave
    {
        public const int Capacity = 256;
        private const float Decay = 0.6f;

        private readonly float[] columns = new float[Capacity];
        private readonly object gate = new();
        private int next;
        private float loudest;
        private bool heard;

        public static AudioWave Shared { get; } = new();

        public void Feed(float peak)
        {
            lock (gate)
            {
                heard = true;
                loudest = Math.Max(loudest, peak);
            }
        }

        public void Advance()
        {
            lock (gate)
            {
                float previous = columns[(next + Capacity - 1) % Capacity];
                columns[next] = heard ? AudioLevel.ToHeight(loudest) : previous * Decay;
                next = (next + 1) % Capacity;
                loudest = 0f;
                heard = false;
            }
        }

        public float[] Latest(int count)
        {
            count = Math.Clamp(count, 0, Capacity);
            var result = new float[count];
            lock (gate)
                for (int i = 0; i < count; i++)
                    result[i] = columns[(next + Capacity - count + i) % Capacity];
            return result;
        }
    }
}
