using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A few figures kept month by month for the graphs: the running month, and up to two years of
    /// finished ones.
    /// </summary>
    public sealed partial class MonthLog
    {
        public const int Kept = 24;

        private readonly float[] running;
        /// <summary>Finished months, oldest first.</summary>
        private readonly List<int[]> months = new List<int[]>();

        public MonthLog(int columns) => running = new float[columns];

        public int Columns => running.Length;
        /// <summary>How many finished months there are.</summary>
        public int Months => months.Count;
        /// <summary>A figure of a finished month; month 0 is the oldest kept.</summary>
        public int At(int month, int column) => months[month][column];
        /// <summary>A figure of the last finished month, or 0 before there is one.</summary>
        public int Last(int column) => months.Count == 0 ? 0 : months[months.Count - 1][column];
        /// <summary>A figure of the running month so far.</summary>
        public float Running(int column) => running[column];

        internal void Add(int column, float amount) => running[column] += amount;
        internal void Set(int column, float value) => running[column] = value;

        internal void Close()
        {
            var done = new int[running.Length];
            for (int i = 0; i < done.Length; i++)
            {
                done[i] = (int)running[i];
                running[i] = 0f;
            }
            months.Add(done);
            if (months.Count > Kept) months.RemoveAt(0);
        }

        /// <summary>Takes in another log's figures, as when two stations become one.</summary>
        internal void Absorb(MonthLog other)
        {
            for (int i = 0; i < running.Length; i++) running[i] += other.running[i];
            // Months are lined up from the newest.
            for (int back = 1; back <= other.months.Count; back++)
            {
                var theirs = other.months[other.months.Count - back];
                if (back > months.Count) months.Insert(0, (int[])theirs.Clone());
                else
                {
                    for (int i = 0; i < theirs.Length; i++) months[months.Count - back][i] += theirs[i];
                }
            }
        }

        /// <summary>Whether nothing at all has been counted.</summary>
        internal bool Empty
        {
            get
            {
                foreach (var value in running)
                {
                    if (value != 0f) return false;
                }
                foreach (var month in months)
                {
                    foreach (var value in month)
                    {
                        if (value != 0) return false;
                    }
                }
                return true;
            }
        }
    }
}
