using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Which towns stand where. A large map has thousands of towns and a great many houses, too
    /// many to look through every town for each house.
    /// </summary>
    public partial class Simulation
    {
        private const int TownSquare = 16;
        /// <summary>Few enough towns that looking through them all is quicker.</summary>
        private const int FewTowns = 16;

        private Dictionary<(int, int), List<int>> townSquares;
        private int townsIndexed;

        private Dictionary<(int, int), List<int>> TownSquares
        {
            get
            {
                // Towns are only ever added, and never move.
                if (townSquares != null && townsIndexed == Towns.Count) return townSquares;
                townSquares = new Dictionary<(int, int), List<int>>();
                for (int i = 0; i < Towns.Count; i++)
                {
                    var key = (Towns[i].Centre.X / TownSquare, Towns[i].Centre.Y / TownSquare);
                    if (!townSquares.TryGetValue(key, out var list)) townSquares.Add(key, list = new List<int>());
                    list.Add(i);
                }
                townsIndexed = Towns.Count;
                return townSquares;
            }
        }

        /// <summary>The town whose transport rights cover a station on this tile, or null with no towns.</summary>
        public Town RightsTownAt(TileCoord tile) => Towns.Count == 0 ? null : NearestTown(tile);

        /// <summary>The town fewest tiles away, counting along the grid; the first of any that tie.</summary>
        private Town NearestTown(TileCoord tile)
        {
            int best = -1, shortest = int.MaxValue;
            void Consider(int i)
            {
                int away = Towns[i].Centre.ManhattanDistance(tile);
                if (away > shortest || away == shortest && i > best) return;
                best = i;
                shortest = away;
            }

            if (Towns.Count <= FewTowns)
            {
                for (int i = 0; i < Towns.Count; i++) Consider(i);
                return Towns[best];
            }

            var squares = TownSquares;
            int x = tile.X / TownSquare, y = tile.Y / TownSquare;
            // Rings of squares, outwards. Nothing in ring r is nearer than (r - 1) squares.
            for (int ring = 0; best < 0 || (ring - 1) * TownSquare < shortest; ring++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    int step = Math.Abs(dx) == ring ? 1 : 2 * ring;
                    for (int dy = -ring; dy <= ring; dy += Math.Max(1, step))
                    {
                        if (!squares.TryGetValue((x + dx, y + dy), out var list)) continue;
                        foreach (int i in list) Consider(i);
                    }
                }
            }
            return Towns[best];
        }

        /// <summary>Tiles to the nearest town centre, counting diagonals as one, or a large number beyond a few.</summary>
        private int TilesFromCentre(TileCoord tile)
        {
            int away = int.MaxValue;
            void Consider(Town town) =>
                away = Math.Min(away, Math.Max(Math.Abs(town.Centre.X - tile.X), Math.Abs(town.Centre.Y - tile.Y)));

            if (Towns.Count <= FewTowns)
            {
                foreach (var town in Towns) Consider(town);
                return away;
            }

            var squares = TownSquares;
            for (int x = tile.X / TownSquare - 1; x <= tile.X / TownSquare + 1; x++)
            {
                for (int y = tile.Y / TownSquare - 1; y <= tile.Y / TownSquare + 1; y++)
                {
                    if (!squares.TryGetValue((x, y), out var list)) continue;
                    foreach (int i in list) Consider(Towns[i]);
                }
            }
            return away;
        }
    }
}
