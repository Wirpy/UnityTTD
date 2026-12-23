using System;

namespace UnityTTD.Core
{
    /// <summary>One industry on the map. It covers a rectangle of tiles.</summary>
    public class Industry
    {
        private int delivered;
        private int madeThisMonth;
        private int sentThisMonth;
        private float monthsIdle;

        public IndustryType Type { get; }
        /// <summary>The corner tile with the lowest coordinates.</summary>
        public TileCoord Tile { get; }
        public int Width => Math.Max(1, Type.width);
        public int Depth => Math.Max(1, Type.depth);
        /// <summary>Units it makes by itself in each batch. Changes over time.</summary>
        public int Rate { get; private set; }
        /// <summary>Units ever delivered here.</summary>
        public int Received { get; private set; }

        public Industry(IndustryType type, TileCoord tile)
        {
            Type = type;
            Tile = tile;
            Rate = type.unitsPerBatch;
        }

        public bool Covers(TileCoord at) => Within(at, 0);

        /// <summary>Whether any of its tiles is this close, counting diagonals.</summary>
        public bool Within(TileCoord at, int reach) =>
            at.X >= Tile.X - reach && at.X < Tile.X + Width + reach &&
            at.Y >= Tile.Y - reach && at.Y < Tile.Y + Depth + reach;

        public bool Accepts(string cargoId) => Type.accepts != null && Array.IndexOf(Type.accepts, cargoId) >= 0;

        private bool Makes => !string.IsNullOrEmpty(Type.produces);
        private bool Processes => Type.accepts != null && Type.accepts.Length > 0;

        /// <summary>The next batch: what it makes by itself, plus what it made from deliveries.</summary>
        internal int Produce()
        {
            if (!Makes) return 0;
            int batch = Rate + delivered;
            delivered = 0;
            madeThisMonth += batch;
            return batch;
        }

        internal void Sent(int units) => sentThisMonth += units;

        internal void Receive(int amount)
        {
            Received += amount;
            if (Makes) delivered += amount;
            monthsIdle = 0;
        }

        /// <summary>A new industry starts at anything from half to one and a half times its usual rate.</summary>
        internal void RandomiseRate(Random random)
        {
            if (Rate > 0) Rate = Math.Max(1, Math.Min(255, Rate * (128 + random.Next(256)) / 256));
        }

        /// <summary>
        /// Monthly change, as OpenTTD behaves. Raw industries sometimes rise or fall, more likely
        /// rising the more of their output is carried away. Returns false if it closes down.
        /// </summary>
        internal bool EndMonth(Random random)
        {
            float transported = madeThisMonth == 0 ? 0f : (float)sentThisMonth / madeThisMonth;
            madeThisMonth = sentThisMonth = 0;
            if (!Makes) return true;

            if (Processes)
            {
                // A processor nobody has supplied for five years may give up.
                return ++monthsIdle < 5 * 12 || random.Next(180) != 0;
            }

            if (random.Next(22) != 0) return true;

            double chanceUp = transported <= 0.6f ? 1.0 / 3 : transported <= 0.8f ? 2.0 / 3 : 5.0 / 6;
            int step = Math.Max(1, (10 + random.Next(50)) * Rate / 256);
            Rate = Math.Max(1, Math.Min(255, Rate + (random.NextDouble() < chanceUp ? step : -step)));
            return Rate > 1;
        }
    }
}
