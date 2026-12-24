using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    internal static partial class MapGenerator
    {
        /// <summary>The longest side of the square the first towns and the lake are laid out in.</summary>
        private const int TownSpan = 128;

        /// <summary>
        /// The corner and sides of the part of the map the game starts in: all of it up to 128
        /// tiles a side, and the middle of anything larger.
        /// </summary>
        public static (TileCoord origin, TileCoord span) TownArea(GameMap map)
        {
            var span = new TileCoord(Math.Min(TownSpan, map.Width), Math.Min(TownSpan, map.Height));
            return (new TileCoord((map.Width - span.X) / 2, (map.Height - span.Y) / 2), span);
        }

        public static void AddLake(GameMap map, Random random)
        {
            // North of the middle, so it never cuts one town off from the other.
            var (origin, span) = TownArea(map);
            var centre = origin.Offset(span.X / 2, span.Y * 3 / 4);
            int radius = Math.Min(span.X, span.Y) / 8;
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    var tile = centre.Offset(x, y);
                    if (map.Contains(tile) && x * x + y * y <= radius * radius - random.Next(radius)) map[tile] = TileType.Water;
                }
            }
        }

        /// <summary>
        /// The area a map counts as when working out how many industries it gets. Up to 128 by 128
        /// they are packed as on the smallest maps; beyond that they thin out to about as many as
        /// OpenTTD puts on a map of the size.
        /// </summary>
        public static int IndustryArea(int area) => area <= 16384 ? area : 16384 + (area - 16384) / 3;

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
        public static void AddIndustries(GameMap map, CargoNetwork cargo, int seed, IReadOnlyList<Town> towns, int year,
            Predicate<IndustryType> which = null, Func<IndustryType, TileCoord, bool> suits = null)
        {
            // Its own random numbers, so that editing the industry list does not reshape the rest of the map.
            var random = new Random(unchecked(seed * 31 + 7));
            // Towns and the map edge have the least room, so what belongs there goes first.
            var order = new List<IndustryType>(cargo.Content.industries);
            order.RemoveAll(t => string.IsNullOrEmpty(t.place));
            order.AddRange(Array.FindAll(cargo.Content.industries, t => string.IsNullOrEmpty(t.place)));
            foreach (var type in order)
            {
                if (!type.AvailableIn(year) || (which != null && !which(type))) continue;
                for (int n = 0; n < type.count; n++)
                {
                    // Better out of its zone than missing from the map.
                    if (!TryAddIndustry(map, cargo, random, type, towns, suits) && suits != null)
                    {
                        TryAddIndustry(map, cargo, random, type, towns);
                    }
                }
            }
        }

        /// <summary>Builds one industry somewhere it fits. False if no place was found.</summary>
        public static bool TryAddIndustry(GameMap map, CargoNetwork cargo, Random random, IndustryType type, IReadOnlyList<Town> towns,
            Func<IndustryType, TileCoord, bool> suits = null)
        {
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                var shape = IndustryShape.Parse(type.shapes[random.Next(type.shapes.Length)]);
                if (shape == null) return false;

                int width = 0, depth = 0;
                foreach (var cell in shape)
                {
                    width = Math.Max(width, cell.X + 1);
                    depth = Math.Max(depth, cell.Y + 1);
                }
                TileCoord corner;
                if (type.place == "town")
                {
                    // One of each kind to a town, as in OpenTTD.
                    var town = towns[random.Next(towns.Count)];
                    if (HasOne(cargo, type, town, towns)) continue;
                    corner = town.Centre.Offset(random.Next(-4, 5), random.Next(-4, 5));
                }
                else corner = new TileCoord(random.Next(2, map.Width - 1 - width), random.Next(2, map.Height - 1 - depth));

                bool sea = type.place == "sea";
                if (!IsOpen(map, corner, shape, sea ? TileType.Water : TileType.Grass)) continue;
                // On a crowded map, industries may stand closer than usual.
                if (type.place == "town" ? !BesideRoad(map, corner, shape)
                    : !FarFrom(corner, width, depth, towns, cargo, attempt < 3000 ? 6 : 2)) continue;
                if ((sea || type.place == "edge") && !NearEdge(map, corner, width, depth)) continue;
                if (suits != null && !suits(type, corner)) continue;

                foreach (var cell in shape) map[corner.Offset(cell.X, cell.Y)] = TileType.Industry;
                cargo.Add(type, corner, shape);
                return true;
            }
            return false;
        }

        /// <summary>Builds one industry with its corner on this tile. False if it does not fit there.</summary>
        public static bool TryBuildIndustryAt(GameMap map, CargoNetwork cargo, Random random, IndustryType type, TileCoord corner,
            IReadOnlyList<Town> towns)
        {
            bool sea = type.place == "sea";
            int first = random.Next(type.shapes.Length);
            for (int i = 0; i < type.shapes.Length; i++)
            {
                var shape = IndustryShape.Parse(type.shapes[(first + i) % type.shapes.Length]);
                if (shape == null) continue;
                int width = 0, depth = 0;
                bool inside = true;
                foreach (var cell in shape)
                {
                    width = Math.Max(width, cell.X + 1);
                    depth = Math.Max(depth, cell.Y + 1);
                    inside &= map.Contains(corner.Offset(cell.X, cell.Y));
                }
                if (!inside || !IsOpen(map, corner, shape, sea ? TileType.Water : TileType.Grass)) continue;
                if (type.place == "town" ? !BesideRoad(map, corner, shape) : !FarFrom(corner, width, depth, towns, cargo, 6)) continue;
                if ((sea || type.place == "edge") && !NearEdge(map, corner, width, depth)) continue;

                foreach (var cell in shape) map[corner.Offset(cell.X, cell.Y)] = TileType.Industry;
                cargo.Add(type, corner, shape);
                return true;
            }
            return false;
        }

        private static bool IsOpen(GameMap map, TileCoord corner, List<TileCoord> shape, TileType ground)
        {
            foreach (var cell in shape)
            {
                var tile = corner.Offset(cell.X, cell.Y);
                if (!map.Contains(tile) || map[tile] != ground || !map.IsFlat(tile) || map.UnderBridge(tile)) return false;
            }
            return true;
        }

        private static bool HasOne(CargoNetwork cargo, IndustryType type, Town town, IReadOnlyList<Town> towns)
        {
            foreach (var industry in cargo.Industries)
            {
                if (industry.Type != type) continue;
                var nearest = towns[0];
                foreach (var other in towns)
                {
                    if (other.Centre.ManhattanDistance(industry.Tile) < nearest.Centre.ManhattanDistance(industry.Tile)) nearest = other;
                }
                if (nearest == town) return true;
            }
            return false;
        }

        private static bool BesideRoad(GameMap map, TileCoord corner, List<TileCoord> shape)
        {
            foreach (var cell in shape)
            {
                foreach (var next in map.Neighbours(corner.Offset(cell.X, cell.Y)))
                {
                    if (map[next] == TileType.Road) return true;
                }
            }
            return false;
        }

        /// <summary>Within a quarter of the map from its edge, where OpenTTD puts refineries and oil rigs.</summary>
        private static bool NearEdge(GameMap map, TileCoord corner, int width, int depth)
        {
            int across = map.Width / 4, up = map.Height / 4;
            return corner.X < across || corner.Y < up || corner.X + width > map.Width - across || corner.Y + depth > map.Height - up;
        }

        /// <summary>Clear of the towns, and far enough from other industries that no stop reaches both.</summary>
        private static bool FarFrom(TileCoord corner, int width, int depth, IReadOnlyList<Town> towns, CargoNetwork cargo, int apart)
        {
            foreach (var town in towns)
            {
                if (Gap(corner.X, width, town.Centre.X - 3, 7) < 2 && Gap(corner.Y, depth, town.Centre.Y - 3, 7) < 2) return false;
            }
            foreach (var other in cargo.Industries)
            {
                if (other.Type.place == "town") continue;
                if (Gap(corner.X, width, other.Tile.X, other.Width) < apart && Gap(corner.Y, depth, other.Tile.Y, other.Depth) < apart) return false;
            }
            return true;
        }

        /// <summary>Free tiles between two spans along one axis.</summary>
        private static int Gap(int a, int aLength, int b, int bLength) => Math.Max(0, Math.Max(b - (a + aLength), a - (b + bLength)));

        /// <summary>
        /// Raises hills on the open ground. Call it last: every tile with something on it, other
        /// than trees, stays at sea level.
        /// </summary>
        public static void AddHills(GameMap map, int seed, int hillHeight)
        {
            if (hillHeight <= 0) return;
            hillHeight = Math.Min(hillHeight, GameMap.MaxHeight);
            var random = new Random(unchecked(seed * 53 + 3));
            int columns = map.Width + 1, rows = map.Height + 1;
            var height = new int[columns, rows];

            // Smooth noise: random heights on a coarse grid, blended in between.
            // Higher hills need more room to climb, or every slope would be cut back.
            int spacing = hillHeight <= 8 ? 8 : hillHeight * 3 / 2;
            var grid = new double[map.Width / spacing + 2, map.Height / spacing + 2];
            for (int y = 0; y < grid.GetLength(1); y++)
            {
                for (int x = 0; x < grid.GetLength(0); x++) grid[x, y] = random.NextDouble();
            }
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++)
                {
                    int gx = x / spacing, gy = y / spacing;
                    double fx = (x % spacing) / (double)spacing, fy = (y % spacing) / (double)spacing;
                    double south = grid[gx, gy] * (1 - fx) + grid[gx + 1, gy] * fx;
                    double north = grid[gx, gy + 1] * (1 - fx) + grid[gx + 1, gy + 1] * fx;
                    double noise = south * (1 - fy) + north * fy;
                    height[x, y] = (int)Math.Round(Math.Max(0, noise - 0.3) / 0.7 * (hillHeight + 1));
                    height[x, y] = Math.Min(hillHeight, height[x, y]);
                }
            }

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    var type = map[new TileCoord(x, y)];
                    if (type == TileType.Grass || type == TileType.Trees) continue;
                    height[x, y] = height[x + 1, y] = height[x, y + 1] = height[x + 1, y + 1] = 0;
                }
            }

            LowerSteepCorners(height);

            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++) map.SetCornerHeight(x, y, height[x, y]);
            }
        }

        /// <summary>
        /// Lowers corners until no two that touch differ by more than one level. One sweep up the
        /// map and one back down are enough, since lowering only spreads outwards from low corners.
        /// </summary>
        internal static void LowerSteepCorners(int[,] height)
        {
            int columns = height.GetLength(0), rows = height.GetLength(1);
            // Column by column, which is the order the array lies in memory.
            for (int x = 0; x < columns; x++)
            {
                for (int y = 0; y < rows; y++)
                {
                    int most = height[x, y];
                    if (y > 0) most = Math.Min(most, height[x, y - 1] + 1);
                    if (x > 0)
                    {
                        for (int ny = Math.Max(0, y - 1); ny <= Math.Min(rows - 1, y + 1); ny++) most = Math.Min(most, height[x - 1, ny] + 1);
                    }
                    height[x, y] = most;
                }
            }
            for (int x = columns - 1; x >= 0; x--)
            {
                for (int y = rows - 1; y >= 0; y--)
                {
                    int most = height[x, y];
                    if (y < rows - 1) most = Math.Min(most, height[x, y + 1] + 1);
                    if (x < columns - 1)
                    {
                        for (int ny = Math.Max(0, y - 1); ny <= Math.Min(rows - 1, y + 1); ny++) most = Math.Min(most, height[x + 1, ny] + 1);
                    }
                    height[x, y] = most;
                }
            }
        }

        public static void AddTrees(GameMap map, Random random)
        {
            for (int i = 0; i < map.Area / 12; i++)
            {
                var tile = new TileCoord(random.Next(map.Width), random.Next(map.Height));
                if (map[tile] == TileType.Grass) map[tile] = TileType.Trees;
            }
        }
    }
}
