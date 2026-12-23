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
                        var tile = new TileCoord(random.Next(3, map.Size - 3), random.Next(3, map.Size - 3));
                        if (map[tile] != TileType.Grass || !FarFrom(tile, towns, cargo)) continue;
                        map[tile] = TileType.Industry;
                        cargo.Add(type, tile);
                        break;
                    }
                }
            }
        }

        private static bool FarFrom(TileCoord tile, IReadOnlyList<Town> towns, CargoNetwork cargo)
        {
            foreach (var town in towns)
            {
                if (Math.Abs(town.Centre.X - tile.X) < 8 && Math.Abs(town.Centre.Y - tile.Y) < 8) return false;
            }
            foreach (var _ in cargo.Near(tile, 6)) return false;
            return true;
        }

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
