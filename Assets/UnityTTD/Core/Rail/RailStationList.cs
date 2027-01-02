using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The train stations in the order they were built, with a table of which one is on each tile.
    /// Trains ask that many times a step, too often to look through every station.
    /// </summary>
    internal sealed class RailStationList : IReadOnlyList<RailStation>
    {
        private readonly List<RailStation> stations = new List<RailStation>();
        /// <summary>Null after a change, until it is next asked for.</summary>
        private Dictionary<TileCoord, RailStation> byTile;

        public int Count => stations.Count;
        public RailStation this[int index] => stations[index];

        public void Add(RailStation station)
        {
            stations.Add(station);
            station.TilesChanged = Forget;
            Forget();
        }

        public void Remove(RailStation station)
        {
            if (!stations.Remove(station)) return;
            station.TilesChanged = null;
            Forget();
        }

        /// <summary>The station on a tile, or null. Of two on one tile, the one built first.</summary>
        public RailStation At(TileCoord tile)
        {
            var table = byTile ?? (byTile = Table());
            return table.TryGetValue(tile, out var station) ? station : null;
        }

        public RailStation Find(Predicate<RailStation> match) => stations.Find(match);
        public bool Exists(Predicate<RailStation> match) => stations.Exists(match);

        public List<RailStation>.Enumerator GetEnumerator() => stations.GetEnumerator();
        IEnumerator<RailStation> IEnumerable<RailStation>.GetEnumerator() => stations.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => stations.GetEnumerator();

        private void Forget() => byTile = null;

        private Dictionary<TileCoord, RailStation> Table()
        {
            var table = new Dictionary<TileCoord, RailStation>();
            foreach (var station in stations)
            {
                foreach (var tile in station.Tiles)
                {
                    if (!table.ContainsKey(tile)) table.Add(tile, station);
                }
            }
            return table;
        }
    }
}
