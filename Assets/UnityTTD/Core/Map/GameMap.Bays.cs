using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Bay stops: a short piece of road off to one side, which vehicles turn into and back out of.</summary>
    public partial class GameMap
    {
        private readonly SortedDictionary<TileCoord, Side> bays = new SortedDictionary<TileCoord, Side>(TileOrder.ByRow);

        /// <summary>Bay stop tiles, and the side each opens onto.</summary>
        public IReadOnlyDictionary<TileCoord, Side> Bays => bays;

        /// <summary>Set by the game: what driving through a stop on this tile adds to a way, in tiles.</summary>
        internal Func<TileCoord, float> StopPenalty;

        public bool IsBay(TileCoord c) => bays.ContainsKey(c);

        internal void SetBay(TileCoord c, Side? door)
        {
            if (door.HasValue) bays[c] = door.Value;
            else bays.Remove(c);
            roadRoutes.Clear();
            changedTiles.Add(c);
        }
    }
}
