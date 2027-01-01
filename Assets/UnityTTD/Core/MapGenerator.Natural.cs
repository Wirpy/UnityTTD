using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    // What keeps a natural landscape from looking ruled: distances as the crow flies, winding
    // ways for rivers and ragged shores for the lakes.
    internal static partial class MapGenerator
    {
        private const float Diagonal = 1.41421356f;

        /// <summary>
        /// How far every tile is from the nearest of the given ones, near enough in a straight line;
        /// float.MaxValue where there are none. Counting steps along the grid gives diamonds.
        /// </summary>
        private static float[] DistanceFrom(GameMap map, List<int> tiles)
        {
            int width = map.Width, height = map.Height;
            var far = new float[map.Area];
            for (int i = 0; i < far.Length; i++) far[i] = float.MaxValue;
            foreach (int index in tiles) far[index] = 0;
            // Once from the south-west and once from the north-east.
            for (int pass = 0; pass < 2; pass++)
            {
                int way = pass == 0 ? 1 : -1;
                for (int row = 0; row < height; row++)
                {
                    int y = pass == 0 ? row : height - 1 - row;
                    for (int column = 0; column < width; column++)
                    {
                        int x = pass == 0 ? column : width - 1 - column, index = y * width + x;
                        float best = far[index];
                        if (column > 0) best = Math.Min(best, far[index - way] + 1);
                        if (row > 0)
                        {
                            int behind = index - way * width;
                            best = Math.Min(best, far[behind] + 1);
                            if (column > 0) best = Math.Min(best, far[behind - way] + Diagonal);
                            if (column < width - 1) best = Math.Min(best, far[behind + way] + Diagonal);
                        }
                        far[index] = best;
                    }
                }
            }
            return far;
        }

        /// <summary>FromNeck in a straight line, so that the land around the strip has round corners.</summary>
        private static double NeckDistance(int x, int y, TileCoord west, TileCoord east)
        {
            double To(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);
            return Math.Min(
                To(Math.Max(0, Math.Max(west.X - x, x - east.X)), y - west.Y),
                To(x - east.X, Math.Max(0, Math.Max(Math.Min(west.Y, east.Y) - y, y - Math.Max(west.Y, east.Y)))));
        }

        /// <summary>A small lake with an uneven shore, grown out from the tile of water at its centre.</summary>
        private static void FillRaggedPool(GameMap map, TileCoord centre, Random random, Predicate<TileCoord> fits, Action<TileCoord, TileType> set)
        {
            int radius = 2 + random.Next(4);
            var ragged = new Noise(random.Next(1000000), 3);
            for (int ring = 1; ring <= radius * 2; ring++)
            {
                foreach (var tile in Ring(centre, ring))
                {
                    double x = tile.X - centre.X, y = tile.Y - centre.Y;
                    if (Math.Sqrt(x * x + y * y) > radius * (0.3 + 1.5 * ragged.At(tile.X, tile.Y))) continue;
                    if (fits(tile) && map.Neighbours(tile).Any(n => map[n] == TileType.Water)) set(tile, TileType.Water);
                }
            }
        }

        /// <summary>Wetland with pools of several tiles, not a scatter of single ones, and trees in clumps.</summary>
        private static void FillWetland(GameMap map, TileCoord centre, Random random, int radius, Predicate<TileCoord> fits, Action<TileCoord, TileType> set)
        {
            Noise pools = new Noise(random.Next(1000000), 4), clumps = new Noise(random.Next(1000000), 5);
            bool wooded = random.Next(2) == 0;
            var wet = new HashSet<TileCoord> { centre };
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    var tile = centre.Offset(x, y);
                    if (x * x + y * y <= radius * radius && fits(tile) && pools.At(tile.X, tile.Y) > 0.6) wet.Add(tile);
                }
            }
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    var tile = centre.Offset(x, y);
                    if (x * x + y * y > radius * radius || !fits(tile)) continue;
                    if (wet.Contains(tile))
                    {
                        if (map.Neighbours(tile).Any(wet.Contains)) set(tile, TileType.Water);
                    }
                    else if (wooded && map[tile] == TileType.Grass && clumps.At(tile.X, tile.Y) > 0.55 && random.Next(3) != 0) set(tile, TileType.Trees);
                }
            }
        }

        /// <summary>The lake by the first towns, with bays and headlands.</summary>
        public static void AddRaggedLake(GameMap map, int seed)
        {
            var (origin, span) = TownArea(map);
            var centre = origin.Offset(span.X / 2, span.Y * 3 / 4);
            int radius = Math.Min(span.X, span.Y) / 8;
            Noise broad = new Noise(unchecked(seed * 293 + 151), radius * 0.9), fine = new Noise(unchecked(seed * 307 + 157), 4);
            for (int y = -radius * 2; y <= radius * 2; y++)
            {
                for (int x = -radius * 2; x <= radius * 2; x++)
                {
                    var tile = centre.Offset(x, y);
                    // Longer than it is wide, as most lakes are.
                    double away = Math.Sqrt(x * x * 0.6 + y * y * 1.7);
                    double shore = radius * (0.2 + 1.3 * broad.At(tile.X, tile.Y) + 0.5 * fine.At(tile.X, tile.Y));
                    if (map.Contains(tile) && away <= shore) map[tile] = TileType.Water;
                }
            }
        }
    }
}
