using System;

namespace UnityTTD.Core
{
    /// <summary>One industry on the map.</summary>
    public class Industry
    {
        private int delivered;

        public IndustryType Type { get; }
        public TileCoord Tile { get; }
        /// <summary>Units ever delivered here.</summary>
        public int Received { get; private set; }

        public Industry(IndustryType type, TileCoord tile)
        {
            Type = type;
            Tile = tile;
        }

        public bool Accepts(string cargoId) => Type.accepts != null && Array.IndexOf(Type.accepts, cargoId) >= 0;

        /// <summary>The next batch: what it makes by itself, plus what it made from deliveries.</summary>
        internal int Produce()
        {
            if (string.IsNullOrEmpty(Type.produces)) return 0;
            int batch = Type.unitsPerBatch + delivered;
            delivered = 0;
            return batch;
        }

        internal void Receive(int amount)
        {
            Received += amount;
            if (!string.IsNullOrEmpty(Type.produces)) delivered += amount;
        }
    }
}
