using System;

namespace UnityTTD.Core
{
    internal static partial class MapGenerator
    {
        /// <summary>Kept from one river to the next, so that a large map is not cleared for each.</summary>
        [ThreadStatic] private static CourseSearch courseSearch;
        private static CourseSearch search => courseSearch ?? (courseSearch = new CourseSearch());

        /// <summary>
        /// The tiles a river's search has reached, and those still to look from: the cheapest
        /// first, and of two as cheap the one with the lower number.
        /// </summary>
        private sealed class CourseSearch
        {
            private int[] cost, from, mark;
            private long[] heap = new long[1024];
            private int count, round;

            public bool Waiting => count > 0;

            public void Begin(int area)
            {
                if (mark == null || mark.Length < area || round == int.MaxValue)
                {
                    cost = new int[area];
                    from = new int[area];
                    mark = new int[area];
                    round = 0;
                }
                round++;
                count = 0;
            }

            public int Cost(int index) => mark[index] == round ? cost[index] : int.MaxValue;

            public int From(int index) => from[index];

            public void Reach(int index, int reached, int by)
            {
                mark[index] = round;
                cost[index] = reached;
                from[index] = by;
                if (count == heap.Length) Array.Resize(ref heap, count * 2);
                long key = (long)reached << 32 | (uint)index;
                int at = count++;
                while (at > 0 && heap[(at - 1) / 2] > key)
                {
                    heap[at] = heap[(at - 1) / 2];
                    at = (at - 1) / 2;
                }
                heap[at] = key;
            }

            public (int cost, int index) Next()
            {
                long first = heap[0], last = heap[--count];
                int at = 0;
                while (at * 2 + 1 < count)
                {
                    int child = at * 2 + 1;
                    if (child + 1 < count && heap[child + 1] < heap[child]) child++;
                    if (heap[child] >= last) break;
                    heap[at] = heap[child];
                    at = child;
                }
                if (count > 0) heap[at] = last;
                return ((int)(first >> 32), (int)first);
            }
        }
    }
}
