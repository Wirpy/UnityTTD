using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The sea floods land that has been dug down to its level. It spreads a ring at a time, from
    /// water at sea level into the open ground that was lowered. What has been built there stays.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>Tiles lowered to sea level that are still dry.</summary>
        private readonly SortedSet<TileCoord> lowLand = new SortedSet<TileCoord>(TileOrder.ByRow);
        private float untilFlood;

        private bool AtSeaLevel(TileCoord tile) => Map.IsFlat(tile) && !Map.HasFoundation(tile) && Map.TileHeight(tile) == 0;

        /// <summary>Notes the tiles around a corner that has just come down to the sea's level.</summary>
        private void MarkLowLand(int x, int y)
        {
            for (int ty = y - 1; ty <= y; ty++)
            {
                for (int tx = x - 1; tx <= x; tx++)
                {
                    var tile = new TileCoord(tx, ty);
                    if (Map.Contains(tile) && AtSeaLevel(tile) && Map[tile] != TileType.Water) lowLand.Add(tile);
                }
            }
        }

        private bool BesideSea(TileCoord tile)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var next = tile.Offset(dx, dy);
                    if (Map.Contains(next) && Map[next] == TileType.Water && !Map.IsCanal(next) && AtSeaLevel(next)) return true;
                }
            }
            return false;
        }

        private void StepFlooding()
        {
            if (lowLand.Count == 0) return;
            untilFlood -= StepSeconds;
            if (untilFlood > 0f) return;
            untilFlood = Settings.floodSeconds;

            lowLand.RemoveWhere(tile => !AtSeaLevel(tile) || Map[tile] == TileType.Water);
            var flooded = new List<TileCoord>();
            foreach (var tile in lowLand)
            {
                var type = Map[tile];
                bool open = type == TileType.Grass || type == TileType.Trees || type == TileType.OwnedLand;
                if (open && BesideSea(tile)) flooded.Add(tile);
            }
            foreach (var tile in flooded)
            {
                Map.SetOwner(tile, Nobody);
                Map[tile] = TileType.Water;
                lowLand.Remove(tile);
            }
        }
    }
}
