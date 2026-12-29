using System;

namespace UnityTTD.Core
{
    /// <summary>How big the piles of waiting cargo and the crowds are drawn.</summary>
    public static class CargoPiles
    {
        /// <summary>The most heaps, stacks or figures one station shows of one thing.</summary>
        public const int Most = 8;
        /// <summary>The most heaps an industry shows of one cargo.</summary>
        public const int MostInYard = 8;

        // The fewest waiting that show one, two, three... of them.
        private static readonly int[] Steps = { 1, 20, 50, 100, 200, 400, 800, 1600 };

        /// <summary>How many to draw for this much cargo, or this many people, waiting.</summary>
        public static int At(int waiting)
        {
            int count = 0;
            while (count < Steps.Length && waiting >= Steps[count]) count++;
            return count;
        }

        /// <summary>How many to draw at an industry, from <see cref="Industry.LeftBehind"/>.</summary>
        public static int InYard(float leftBehind) => Math.Max(0, Math.Min(MostInYard, (int)(leftBehind * MostInYard + 0.5f)));

        /// <summary>
        /// Cuts counts down to the room there is, always taking from the largest, so that
        /// every cargo keeps at least one while there is room for that.
        /// </summary>
        public static void Fit(int[] counts, int room)
        {
            int total = 0;
            foreach (int count in counts) total += count;
            for (; total > Math.Max(0, room); total--)
            {
                int largest = 0;
                for (int i = 1; i < counts.Length; i++)
                {
                    if (counts[i] >= counts[largest]) largest = i;
                }
                counts[largest]--;
            }
        }
    }
}
