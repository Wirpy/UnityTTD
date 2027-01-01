using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    // The coasts of a natural landscape: bays, fjords and islands. They are made right after the
    // sea, so that mountains, lakes and towns fit themselves around the water.
    internal static partial class MapGenerator
    {
        private const int CoastBorder = 4;

        /// <summary>
        /// Breaks up the shore of a sea that touches the edge of the map. Land comes and goes only
        /// away from the first towns and the strip between them. A map without a sea stays as it is.
        /// Returns the tiles along the middle of the fjords, apart from their mouths.
        /// </summary>
        public static List<int> AddFjordsAndIslands(GameMap map, int seed, int amount, TileCoord west, TileCoord east)
        {
            var fjords = new List<int>();
            amount = Level(amount);
            if (amount == 0) return fjords;
            var sea = SeaFromTheEdges(map);
            if (sea.Count == 0) return fjords;
            var random = new Random(unchecked(seed * 223 + 79));
            // How far the sea reaches in. A bay goes about half as far as a fjord.
            double reach = Math.Max(6, Math.Min(130, map.ShorterSide / 10.0)) * (0.5 + 0.25 * amount);

            bool MayFlood(TileCoord tile) => tile.X >= CoastBorder && tile.Y >= CoastBorder
                && tile.X < map.Width - CoastBorder && tile.Y < map.Height - CoastBorder
                && map[tile] == TileType.Grass && FromNeck(tile.X, tile.Y, west, east) > TownReach + 5;

            AddBays(map, seed, reach, sea, MayFlood);
            AddFjords(map, random, amount, reach, fjords, MayFlood);
            AddIslands(map, seed, random, amount);
            return fjords;
        }

        private static List<int> SeaFromTheEdges(GameMap map)
        {
            var sea = new List<int>();
            var seen = new bool[map.Area];
            void Add(TileCoord tile)
            {
                int index = tile.Y * map.Width + tile.X;
                if (seen[index] || map[tile] != TileType.Water) return;
                seen[index] = true;
                sea.Add(index);
            }
            for (int x = 0; x < map.Width; x++)
            {
                Add(new TileCoord(x, 0));
                Add(new TileCoord(x, map.Height - 1));
            }
            for (int y = 0; y < map.Height; y++)
            {
                Add(new TileCoord(0, y));
                Add(new TileCoord(map.Width - 1, y));
            }
            for (int i = 0; i < sea.Count; i++)
            {
                foreach (var next in map.Neighbours(new TileCoord(sea[i] % map.Width, sea[i] / map.Width))) Add(next);
            }
            return sea;
        }

        /// <summary>Steps from the nearest of the given tiles, which are left holding every tile that was reached.</summary>
        private static int[] StepsFrom(GameMap map, List<int> tiles)
        {
            var steps = new int[map.Area];
            for (int i = 0; i < steps.Length; i++) steps[i] = -1;
            foreach (int index in tiles) steps[index] = 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                foreach (var next in map.Neighbours(new TileCoord(tiles[i] % map.Width, tiles[i] / map.Width)))
                {
                    int index = next.Y * map.Width + next.X;
                    if (steps[index] >= 0) continue;
                    steps[index] = steps[tiles[i]] + 1;
                    tiles.Add(index);
                }
            }
            return steps;
        }

        /// <summary>Lets the sea in over low shores. It spreads from the sea, so it leaves no ponds.</summary>
        private static void AddBays(GameMap map, int seed, double reach, List<int> sea, Predicate<TileCoord> mayFlood)
        {
            var steps = StepsFrom(map, new List<int>(sea));
            Noise broad = new Noise(unchecked(seed * 227 + 83), reach * 1.3), fine = new Noise(unchecked(seed * 229 + 89), Math.Max(4, reach / 5));
            for (int i = 0; i < sea.Count; i++)
            {
                foreach (var next in map.Neighbours(new TileCoord(sea[i] % map.Width, sea[i] / map.Width)))
                {
                    if (!mayFlood(next)) continue;
                    int index = next.Y * map.Width + next.X;
                    double depth = (broad.At(next.X, next.Y) - 0.45) * 1.6 + (fine.At(next.X, next.Y) - 0.5) * 0.4;
                    if (steps[index] > depth * reach) continue;
                    map[next] = TileType.Water;
                    sea.Add(index);
                }
            }
        }

        /// <summary>Long narrow arms of the sea that wind inland, some with a side arm.</summary>
        private static void AddFjords(GameMap map, Random random, int amount, double reach, List<int> middles, Predicate<TileCoord> mayFlood)
        {
            var sea = SeaFromTheEdges(map);
            var steps = StepsFrom(map, new List<int>(sea));
            var shore = new List<TileCoord>();
            foreach (int index in sea)
            {
                var tile = new TileCoord(index % map.Width, index / map.Width);
                foreach (var next in map.Neighbours(tile))
                {
                    if (!mayFlood(next)) continue;
                    shore.Add(tile);
                    break;
                }
            }
            if (shore.Count == 0) return;

            int StepsAt(double x, double y)
            {
                int tx = (int)x, ty = (int)y;
                return x < 0 || y < 0 || tx >= map.Width || ty >= map.Height ? -1 : steps[ty * map.Width + tx];
            }

            double apart = reach * (1.9 - 0.4 * amount);
            int wanted = Math.Max(1, (int)(shore.Count / (apart * 2.5)));
            var mouths = new List<TileCoord>();
            for (int attempt = 0; attempt < wanted * 15 && mouths.Count < wanted; attempt++)
            {
                var mouth = shore[random.Next(shore.Count)];
                if (mouths.Exists(other => Apart(other, mouth) < apart)) continue;
                // Straight in from the shore is the way the land gets deepest.
                double wayX = 0, wayY = 0;
                int look = Math.Max(3, (int)(reach / 4));
                for (int dy = -look; dy <= look; dy++)
                {
                    for (int dx = -look; dx <= look; dx++)
                    {
                        int inland = Math.Max(0, StepsAt(mouth.X + dx, mouth.Y + dy));
                        wayX += dx * (double)inland;
                        wayY += dy * (double)inland;
                    }
                }
                double length = Math.Sqrt(wayX * wayX + wayY * wayY);
                if (length < 1) continue;
                double far = reach * (1 + random.NextDouble());
                double width = Math.Min(8, 1.2 + reach / 18) * (0.8 + 0.4 * random.NextDouble());
                if (CutFjord(map, random, mouth.X + 0.5, mouth.Y + 0.5, wayX / length, wayY / length, far, width, true, middles, mayFlood)) mouths.Add(mouth);
            }
        }

        private static bool CutFjord(GameMap map, Random random, double x, double y, double wayX, double wayY, double far, double width,
            bool mayBranch, List<int> middles, Predicate<TileCoord> mayFlood)
        {
            double turn = 0, startX = wayX, startY = wayY;
            int flooded = 0;
            double branchAt = mayBranch && random.Next(2) == 0 ? far * (0.35 + 0.3 * random.NextDouble()) : far * 2;
            for (double gone = 0; gone < far; gone += 0.7)
            {
                x += wayX * 0.7;
                y += wayY * 0.7;
                // It stops short of anything in its way, so check a little ahead.
                var ahead = new TileCoord((int)(x + wayX * (width + 1)), (int)(y + wayY * (width + 1)));
                if (!map.Contains(ahead)) break;
                if (gone > width * 3 && !mayFlood(ahead) && map[ahead] != TileType.Water) break;

                double half = Math.Max(1, width * (1 - 0.6 * gone / far));
                int round = (int)half + 1;
                for (int ty = (int)y - round; ty <= (int)y + round; ty++)
                {
                    for (int tx = (int)x - round; tx <= (int)x + round; tx++)
                    {
                        double awayX = tx + 0.5 - x, awayY = ty + 0.5 - y;
                        var tile = new TileCoord(tx, ty);
                        if (awayX * awayX + awayY * awayY > half * half || !map.Contains(tile) || !mayFlood(tile)) continue;
                        map[tile] = TileType.Water;
                        flooded++;
                    }
                }

                var middle = new TileCoord((int)x, (int)y);
                if ((!mayBranch || gone > far * 0.15) && map.Contains(middle)) middles.Add(middle.Y * map.Width + middle.X);

                if (gone >= branchAt)
                {
                    branchAt = far * 2;
                    int side = random.Next(2) * 2 - 1;
                    double sideX = wayX - wayY * side, sideY = wayY + wayX * side, size = Math.Sqrt(sideX * sideX + sideY * sideY);
                    CutFjord(map, random, x, y, sideX / size, sideY / size, (far - gone) * 0.8, half * 0.8, false, middles, mayFlood);
                }

                // Bends come slowly, and the way in from the shore keeps pulling it back.
                turn = turn * 0.9 + (random.NextDouble() - 0.5) * 0.12;
                double pull = wayX * startX + wayY * startY < 0.4 ? 0.3 : 0.06;
                double newX = wayX - wayY * turn + startX * pull, newY = wayY + wayX * turn + startY * pull;
                double norm = Math.Sqrt(newX * newX + newY * newY);
                wayX = newX / norm;
                wayY = newY / norm;
            }
            return flooded > 0;
        }

        /// <summary>Islands of many sizes where the sea is wide enough to sail around them.</summary>
        private static void AddIslands(GameMap map, int seed, Random random, int amount)
        {
            var sea = SeaFromTheEdges(map);
            var inSea = new bool[map.Area];
            foreach (int index in sea) inSea[index] = true;
            var land = new List<int>();
            for (int index = 0; index < inSea.Length; index++)
            {
                if (!inSea[index]) land.Add(index);
            }
            var room = StepsFrom(map, land);
            Noise ragged = new Noise(unchecked(seed * 233 + 97), 4), groups = new Noise(unchecked(seed * 239 + 101), Math.Max(12, Math.Min(60, map.ShorterSide / 10)));
            int wanted = Math.Max(1, sea.Count / 1500) * amount;
            int tries = wanted * 30;
            for (int attempt = 0; attempt < tries && wanted > 0; attempt++)
            {
                int index = sea[random.Next(sea.Count)];
                var centre = new TileCoord(index % map.Width, index / map.Width);
                // They lie in groups, with a stray one here and there.
                if (groups.At(centre.X, centre.Y) < 0.62 && random.Next(12) != 0) continue;
                int border = Math.Min(Math.Min(centre.X, centre.Y), Math.Min(map.Width - 1 - centre.X, map.Height - 1 - centre.Y)) - CoastBorder;
                // Steps count round corners, so the nearest land can be closer than they say.
                int most = Math.Min(12, Math.Min(border, room[index] * 7 / 10 - 2));
                if (most < 2) continue;
                // Mostly small ones.
                double chance = random.NextDouble(), size = 1.5 + (most - 1.5) * chance * chance;
                int round = (int)size + 1;
                bool free = true;
                for (int y = centre.Y - round - 2; y <= centre.Y + round + 2 && free; y++)
                {
                    for (int x = centre.X - round - 2; x <= centre.X + round + 2 && free; x++)
                    {
                        free = !map.Contains(new TileCoord(x, y)) || map[new TileCoord(x, y)] == TileType.Water;
                    }
                }
                if (!free) continue;
                wanted--;
                for (int y = centre.Y - round; y <= centre.Y + round; y++)
                {
                    for (int x = centre.X - round; x <= centre.X + round; x++)
                    {
                        double awayX = x - centre.X, awayY = y - centre.Y, edge = size * (0.6 + 0.6 * ragged.At(x, y));
                        if (awayX * awayX + awayY * awayY <= Math.Max(2, edge * edge)) map[new TileCoord(x, y)] = TileType.Grass;
                    }
                }
            }
        }
    }
}
