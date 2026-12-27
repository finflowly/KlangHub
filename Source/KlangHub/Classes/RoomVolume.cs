using System;
using System.Collections.Generic;
using System.Linq;

namespace KlangHub.Classes
{
    public static class RoomVolume
    {
        public static int LevelOf(IReadOnlyList<int> volumes) =>
            volumes.Count == 0 ? 0 : (int)Math.Round(volumes.Average());

        public static int[] Scale(IReadOnlyList<int> volumes, IReadOnlyList<int> caps, int target)
        {
            if (volumes.Count == 0)
                return Array.Empty<int>();
            if (caps.Count != volumes.Count)
                throw new ArgumentException("one cap per speaker is required", nameof(caps));

            target = Math.Clamp(target, 0, 100);
            int current = LevelOf(volumes);
            var result = new int[volumes.Count];

            if (target == 0)
                return result;

            bool louder = target > current;
            float factor = current <= 0 ? 0f : target / (float)current;

            if (louder && current > 0)
                for (int i = 0; i < volumes.Count; i++)
                    if (volumes[i] > 0)
                        factor = Math.Min(factor, 100f / volumes[i]);

            for (int i = 0; i < volumes.Count; i++)
            {
                int wanted;
                if (volumes[i] <= 0)
                    wanted = louder ? target : 0;
                else if (current <= 0)
                    wanted = target;
                else
                    wanted = (int)Math.Round(volumes[i] * factor);

                result[i] = Math.Clamp(wanted, 0, Cap(caps, i));
            }

            return result;
        }

        private static int Cap(IReadOnlyList<int> caps, int i) => Math.Clamp(caps[i], 0, 100);
    }
}
