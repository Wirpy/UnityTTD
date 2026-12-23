using System;

namespace UnityTTD.Core
{
    /// <summary>One industry on the map and what it is holding.</summary>
    public class Industry
    {
        private float stock;
        private float input;

        public IndustryType Type { get; }
        public TileCoord Tile { get; }
        /// <summary>Units ready to be collected.</summary>
        public int Stock => (int)stock;
        /// <summary>Units ever delivered here.</summary>
        public int Received { get; private set; }

        public Industry(IndustryType type, TileCoord tile)
        {
            Type = type;
            Tile = tile;
        }

        private bool NeedsInput => Type.accepts != null && Type.accepts.Length > 0;

        public bool Produces(string cargoId) => Type.produces == cargoId;

        public bool Accepts(string cargoId) => Type.accepts != null && Array.IndexOf(Type.accepts, cargoId) >= 0;

        internal void Step(float seconds)
        {
            if (string.IsNullOrEmpty(Type.produces)) return;

            float made = Math.Min(Type.unitsPerSecond * seconds, Type.maxStock - stock);
            if (NeedsInput)
            {
                made = Math.Min(made, input);
                input -= made;
            }
            stock += made;
        }

        internal int Take(int most)
        {
            int taken = Math.Max(0, Math.Min(most, Stock));
            stock -= taken;
            return taken;
        }

        internal void Receive(int amount)
        {
            Received += amount;
            if (!string.IsNullOrEmpty(Type.produces)) input += amount;
        }
    }
}
