using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    internal static class MapGenerator
    {
        public static void AddLake(GameMap map, Random random)
        {
            // North of the middle, so it never cuts one town off from the other.
            var centre = new TileCoord(map.Size / 2, map.Size * 3 / 4);
            int radius = map.Size / 8;
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    var tile = centre.Offset(x, y);
                    if (map.Contains(tile) && x * x + y * y <= radius * radius - random.Next(radius)) map[tile] = TileType.Water;
                }
            }
        }

        public static Town AddTown(GameMap map, Random random, string name, TileCoord centre, int houses)
        {
            var town = new Town(name, centre);
            map[centre] = TileType.Road;
            for (int i = -3; i <= 3; i++)
            {
                map[centre.Offset(i, 0)] = TileType.Road;
                map[centre.Offset(0, i)] = TileType.Road;
            }

            var plots = new List<TileCoord>();
            for (int y = -3; y <= 3; y++)
            {
                for (int x = -3; x <= 3; x++)
                {
                    var tile = centre.Offset(x, y);
                    if (map[tile] == TileType.Grass) plots.Add(tile);
                }
            }

            while (town.Houses < houses && plots.Count > 0)
            {
                int pick = random.Next(plots.Count);
                map[plots[pick]] = TileType.House;
                plots.RemoveAt(pick);
                town.Houses++;
            }

            return town;
        }

        /// <summary>Scatters industries on open ground, well away from towns and from each other.</summary>
        public static void AddIndustries(GameMap map, CargoNetwork cargo, int seed, IReadOnlyList<Town> towns)
        {
            // Its own random numbers, so that editing the industry list does not reshape the rest of the map.
            var random = new Random(unchecked(seed * 31 + 7));
            foreach (var type in cargo.Content.industries)
            {
                for (int n = 0; n < type.count; n++)
                {
                    for (int attempt = 0; attempt < 5000; attempt++)
                    {
                        int width = Math.Max(1, type.width), depth = Math.Max(1, type.depth);
                        var tile = new TileCoord(random.Next(2, map.Size - 1 - width), random.Next(2, map.Size - 1 - depth));
                        if (!IsOpen(map, tile, width, depth) || !FarFrom(tile, width, depth, towns, cargo)) continue;
                        for (int y = 0; y < depth; y++)
                        {
                            for (int x = 0; x < width; x++) map[tile.Offset(x, y)] = TileType.Industry;
                        }
                        cargo.Add(type, tile);
                        break;
                    }
                }
            }
        }

        private static bool IsOpen(GameMap map, TileCoord corner, int width, int depth)
        {
            for (int y = 0; y < depth; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (map[corner.Offset(x, y)] != TileType.Grass) return false;
                }
            }
            return true;
        }

        /// <summary>Clear of the towns, and far enough from other industries that no stop reaches both.</summary>
        private static bool FarFrom(TileCoord corner, int width, int depth, IReadOnlyList<Town> towns, CargoNetwork cargo)
        {
            foreach (var town in towns)
            {
                if (Gap(corner.X, width, town.Centre.X - 3, 7) < 2 && Gap(corner.Y, depth, town.Centre.Y - 3, 7) < 2) return false;
            }
            foreach (var other in cargo.Industries)
            {
                if (Gap(corner.X, width, other.Tile.X, other.Width) < 6 && Gap(corner.Y, depth, other.Tile.Y, other.Depth) < 6) return false;
            }
            return true;
        }

        /// <summary>Free tiles between two spans along one axis.</summary>
        private static int Gap(int a, int aLength, int b, int bLength) => Math.Max(0, Math.Max(b - (a + aLength), a - (b + bLength)));

        public static void AddTrees(GameMap map, Random random)
        {
            for (int i = 0; i < map.Size * map.Size / 12; i++)
            {
                var tile = new TileCoord(random.Next(map.Size), random.Next(map.Size));
                if (map[tile] == TileType.Grass) map[tile] = TileType.Trees;
            }
        }
    }
}
