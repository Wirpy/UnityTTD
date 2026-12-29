using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>One industry on the map. It covers a rectangle of tiles.</summary>
    public partial class Industry
    {
        private int delivered;
        private int madeThisMonth;
        private int sentThisMonth;
        private float monthsIdle;
        /// <summary>The share of recent batches that no station took, for each of the two cargoes.</summary>
        private float left, leftAlso;
        /// <summary>Months before a wrecked industry produces again.</summary>
        private int wreckedMonths;

        public IndustryType Type { get; }
        /// <summary>The corner of its ground plan with the lowest coordinates.</summary>
        public TileCoord Tile { get; }
        /// <summary>The map tiles it stands on.</summary>
        public IReadOnlyList<TileCoord> Cells { get; }
        public int Width { get; }
        public int Depth { get; }
        /// <summary>Units it makes by itself in each batch. Changes over time.</summary>
        public int Rate { get; private set; }
        /// <summary>Units ever delivered here.</summary>
        public int Received { get; private set; }
        /// <summary>The share of last month's output that was carried away, from 0 to 1.</summary>
        public float Transported { get; private set; }

        /// <summary>By month: what it made and what was carried off, for each of its two cargoes, then what was delivered to it.</summary>
        public MonthLog Figures { get; } = new MonthLog(5);
        public const int Made = 0, Carried = 1, MadeAlso = 2, CarriedAlso = 3, Delivered = 4;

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
            Rate = type.unitsPerBatch;
        }

        public bool Wrecked => wreckedMonths > 0;
        /// <summary>It has announced that it is closing, and goes at the end of the month.</summary>
        public bool Closing { get; private set; }
        /// <summary>Whether it makes its goods from what is brought to it.</summary>
        internal bool LivesOnSupplies => Processes;

        internal void AnnounceClosure() => Closing = true;

        internal void Wreck(int months) => wreckedMonths = months;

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

        public bool Produces(string cargoId) => cargoId == Type.produces && Makes
            || cargoId == Type.producesAlso && !string.IsNullOrEmpty(cargoId);

        public bool Accepts(string cargoId) => Type.accepts != null && Array.IndexOf(Type.accepts, cargoId) >= 0;

        private bool Makes => !string.IsNullOrEmpty(Type.produces);
        private bool Processes => !Type.keeps && Type.accepts != null && Type.accepts.Length > 0;

        /// <summary>The next batch: what it makes by itself, plus what it made from deliveries.</summary>
        internal int Produce()
        {
            if (!Makes || Wrecked) return 0;
            int batch = Rate + delivered;
            delivered = 0;
            madeThisMonth += batch;
            Figures.Add(Made, batch);
            return batch;
        }

        /// <summary>The next batch of its second cargo, which rises and falls with the first.</summary>
        internal int ProduceAlso()
        {
            if (string.IsNullOrEmpty(Type.producesAlso) || Type.unitsPerBatch <= 0) return 0;
            int batch = Math.Max(1, Type.unitsPerBatchAlso * Rate / Type.unitsPerBatch);
            madeThisMonth += batch;
            Figures.Add(MadeAlso, batch);
            return batch;
        }

        internal void Sent(string cargoId, int units)
        {
            sentThisMonth += units;
            Figures.Add(cargoId == Type.produces ? Carried : CarriedAlso, units);
        }

        /// <summary>
        /// How much of what it recently made of a cargo was not taken away, from 0 to 1. It only
        /// decides how large a pile is drawn there: what is left is not stored or ever paid for.
        /// </summary>
        public float LeftBehind(string cargoId) =>
            cargoId == Type.produces ? left : cargoId == Type.producesAlso ? leftAlso : 0f;

        /// <summary>Takes in one batch, so that the pile grows or shrinks over several.</summary>
        internal void NoteLeft(string cargoId, float share)
        {
            if (cargoId == Type.produces) left += (share - left) / 4f;
            else if (cargoId == Type.producesAlso) leftAlso += (share - leftAlso) / 4f;
        }

        internal void Receive(int amount)
        {
            Received += amount;
            Figures.Add(Delivered, amount);
            if (Processes) delivered += amount;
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
            float transported = Transported = madeThisMonth == 0 ? 0f : (float)sentThisMonth / madeThisMonth;
            madeThisMonth = sentThisMonth = 0;
            if (Wrecked)
            {
                wreckedMonths--;
                return true;
            }
            // Sinks, and banks, never change.
            if (!Makes || Type.keeps) return true;

            if (Processes)
            {
                // A processor nobody has supplied for five years may give up.
                return ++monthsIdle < 5 * 12 || random.Next(180) != 0;
            }

            if (random.Next(22) != 0) return true;

            double chanceUp = Type.declines ? 0 : transported <= 0.6f ? 1.0 / 3 : transported <= 0.8f ? 2.0 / 3 : 5.0 / 6;
            int step = Math.Max(1, (10 + random.Next(50)) * Rate / 256);
            Rate = Math.Max(1, Math.Min(255, Rate + (random.NextDouble() < chanceUp ? step : -step)));
            return Rate > 1;
        }
    }
}
