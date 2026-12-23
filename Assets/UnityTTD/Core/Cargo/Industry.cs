using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>One industry on the map. It covers a rectangle of tiles.</summary>
    public class Industry
    {
        /// <summary>Production periods a delivery still counts for: about three months.</summary>
        private const int SupplyPeriods = 27;
        /// <summary>Deliveries to a boosted source in that time for the first and second step up.</summary>
        public const int BoostAt = 16, BoostMoreAt = 80;
        /// <summary>A processor waiting for its other cargoes keeps this much of each.</summary>
        private const int MostStored = 32;

        /// <summary>For each output, what is made but not yet sent, in 64ths of a unit.</summary>
        private readonly int[] pending;
        /// <summary>For each input, how many more periods it counts as supplied.</summary>
        private readonly int[] suppliedFor;
        /// <summary>For each input, what a processor still waiting for the others has stored.</summary>
        private readonly int[] stored;
        private readonly int[] boostDeliveries = new int[SupplyPeriods];
        private int period;
        private int madeThisMonth;
        private int sentThisMonth;
        private float monthsIdle;

        public IndustryType Type { get; }
        /// <summary>The corner of its ground plan with the lowest coordinates.</summary>
        public TileCoord Tile { get; }
        /// <summary>The map tiles it stands on.</summary>
        public IReadOnlyList<TileCoord> Cells { get; }
        public int Width { get; }
        public int Depth { get; }
        /// <summary>
        /// For a raw source, units of its first cargo in each batch before any boost. Changes over
        /// time, and its other cargoes change with it. 0 for anything else.
        /// </summary>
        public int Rate { get; private set; }
        /// <summary>Units ever delivered here.</summary>
        public int Received { get; private set; }

        /// <summary>100, or more while a boosted source is supplied.</summary>
        public int BoostPercent
        {
            get
            {
                if (!Type.boost) return 100;
                int total = 0;
                foreach (var amount in boostDeliveries) total += amount;
                return total >= BoostMoreAt ? 250 : total >= BoostAt ? 150 : 100;
            }
        }

        public Industry(IndustryType type, TileCoord tile, IReadOnlyList<TileCoord> shape)
        {
            Type = type;
            Tile = tile;
            var cells = new List<TileCoord>();
            foreach (var offset in shape)
            {
                cells.Add(tile.Offset(offset.X, offset.Y));
                Width = Math.Max(Width, offset.X + 1);
                Depth = Math.Max(Depth, offset.Y + 1);
            }
            Cells = cells;
            Rate = Makes && !Processes ? type.produces[0].amount : 0;
            pending = new int[type.produces?.Length ?? 0];
            suppliedFor = new int[type.accepts?.Length ?? 0];
            stored = new int[suppliedFor.Length];
        }

        public bool Covers(TileCoord at) => Within(at, 0);

        /// <summary>Whether any of its tiles is this close, counting diagonals.</summary>
        public bool Within(TileCoord at, int reach)
        {
            foreach (var cell in Cells)
            {
                if (Math.Abs(cell.X - at.X) <= reach && Math.Abs(cell.Y - at.Y) <= reach) return true;
            }
            return false;
        }

        public bool Accepts(string cargoId) => InputIndex(cargoId) >= 0;

        private bool Makes => Type.Produces;
        private bool Processes => Type.Processes;

        private int InputIndex(string cargoId)
        {
            for (int i = 0; i < suppliedFor.Length; i++)
            {
                if (Type.accepts[i].cargo == cargoId) return i;
            }
            return -1;
        }

        /// <summary>Whether this cargo has been delivered in the last three months or so.</summary>
        public bool Supplied(string cargoId)
        {
            int i = InputIndex(cargoId);
            return i >= 0 && suppliedFor[i] > 0;
        }

        /// <summary>
        /// Eighths of each delivery a processor turns into goods. Each kind of cargo supplied lately
        /// adds its share, up to all of it.
        /// </summary>
        public int Conversion
        {
            get
            {
                int total = 0;
                for (int i = 0; i < suppliedFor.Length; i++)
                {
                    if (suppliedFor[i] > 0) total += Type.accepts[i].Eighths;
                    else if (Type.needsAll) return 0;
                }
                return Math.Min(8, total);
            }
        }

        /// <summary>The units of each output in the next batch, in the order the type lists them.</summary>
        internal int[] Produce()
        {
            var batch = new int[pending.Length];
            for (int i = 0; i < batch.Length; i++)
            {
                if (!Processes)
                {
                    var type = Type.produces;
                    pending[i] += (int)((long)type[i].amount * Rate * BoostPercent * 64 / (type[0].amount * 100));
                }
                batch[i] = pending[i] / 64;
                pending[i] %= 64;
                madeThisMonth += batch[i];
            }

            period = (period + 1) % SupplyPeriods;
            boostDeliveries[period] = 0;
            for (int i = 0; i < suppliedFor.Length; i++)
            {
                if (suppliedFor[i] > 0) suppliedFor[i]--;
            }
            return batch;
        }

        internal void Sent(int units) => sentThisMonth += units;

        internal void Receive(string cargoId, int amount)
        {
            int input = InputIndex(cargoId);
            if (input < 0 || amount <= 0) return;

            Received += amount;
            suppliedFor[input] = SupplyPeriods;
            monthsIdle = 0;
            if (Type.boost) boostDeliveries[period] += amount;
            if (!Processes) return;

            int conversion = Conversion;
            if (conversion == 0)
            {
                stored[input] = Math.Min(MostStored, stored[input] + amount);
                return;
            }

            int units = amount;
            for (int i = 0; i < stored.Length; i++)
            {
                units += stored[i];
                stored[i] = 0;
            }
            for (int i = 0; i < pending.Length; i++) pending[i] += units * conversion * Type.produces[i].amount;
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
