using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    // Great rivers of a natural landscape, which wind over a flat plain at sea level. They are made
    // before the land is shaped, so that it can leave them a broad valley, and the smaller rivers
    // that are added later run down into them.
    internal static partial class MapGenerator
    {
        private const double RiverStep = 0.7;

        /// <summary>
        /// Runs great rivers from the sea or a lake far inland, with a delta at the mouth and
        /// cut-off bends beside them. Returns the tiles they run over, for ShapeRanges.
        /// </summary>
        public static List<int> AddGreatRivers(GameMap map, int seed, int amount, TileCoord west, TileCoord east)
        {
            var valleys = new List<int>();
            amount = Level(amount);
            if (amount == 0) return valleys;
            var random = new Random(unchecked(seed * 241 + 103));
            bool MayFlood(TileCoord tile) => tile.X >= CoastBorder && tile.Y >= CoastBorder
                && tile.X < map.Width - CoastBorder && tile.Y < map.Height - CoastBorder
                && map[tile] == TileType.Grass && FromNeck(tile.X, tile.Y, west, east) > TownReach + 5;

            var water = new List<int>();
            var shore = new List<TileCoord>();
            for (int index = 0; index < map.Area; index++)
            {
                var tile = new TileCoord(index % map.Width, index / map.Width);
                if (map[tile] != TileType.Water) continue;
                water.Add(index);
                if (map.Neighbours(tile).Any(next => MayFlood(next))) shore.Add(tile);
            }
            if (shore.Count == 0) return valleys;
            var inland = StepsFrom(map, water);

            int side = map.ShorterSide;
            int wanted = Math.Max(1, (int)(side / 512.0 * amount + 0.5));
            var mouths = new List<TileCoord>();
            for (int attempt = 0; attempt < wanted * 40 && mouths.Count < wanted; attempt++)
            {
                var mouth = shore[random.Next(shore.Count)];
                if (mouths.Exists(other => Apart(other, mouth) < side / 6)) continue;
                if (!WayInland(map, inland, mouth, Math.Max(6, Math.Min(40, side / 20)), out double wayX, out double wayY)) continue;
                double far = Math.Min(700, side * (0.3 + 0.3 * random.NextDouble()));
                var course = WindingCourse(map, random, mouth, wayX, wayY, far, MayFlood);
                if (course.Count * RiverStep < Math.Max(24, side / 8)) continue;
                mouths.Add(mouth);

                double widest = Math.Min(2.6, 1.3 + side / 700.0);
                for (int i = 0; i < course.Count; i++)
                {
                    var (x, y) = course[i];
                    FloodDisc(map, x, y, Math.Max(1, widest * (1 - 0.7 * i / course.Count)), MayFlood);
                    valleys.Add((int)y * map.Width + (int)x);
                }
                AddDelta(map, random, course, widest * 0.6, valleys, MayFlood);
                AddOxbows(map, random, course, widest, MayFlood);
            }
            return valleys;
        }

        /// <summary>The way from a shore to where the land gets deepest.</summary>
        private static bool WayInland(GameMap map, int[] inland, TileCoord shore, int look, out double wayX, out double wayY)
        {
            wayX = wayY = 0;
            for (int y = Math.Max(0, shore.Y - look); y <= Math.Min(map.Height - 1, shore.Y + look); y++)
            {
                for (int x = Math.Max(0, shore.X - look); x <= Math.Min(map.Width - 1, shore.X + look); x++)
                {
                    double deep = Math.Max(0, inland[y * map.Width + x]);
                    wayX += (x - shore.X) * deep;
                    wayY += (y - shore.Y) * deep;
                }
            }
            double length = Math.Sqrt(wayX * wayX + wayY * wayY);
            if (length < 1) return false;
            wayX /= length;
            wayY /= length;
            return true;
        }

        /// <summary>
        /// The points of a river from its mouth up: bend after bend to either side of a way that
        /// itself turns slowly. It ends short of other water and of anything built.
        /// </summary>
        private static List<(double x, double y)> WindingCourse(GameMap map, Random random, TileCoord mouth, double wayX, double wayY, double far,
            Predicate<TileCoord> mayFlood)
        {
            var course = new List<(double x, double y)>();
            double x = mouth.X + 0.5, y = mouth.Y + 0.5, drift = 0;
            double startX = wayX, startY = wayY;
            // How far the river swings off its way, as a slope: from -most to most and back in one bend.
            double swing = 0, bend = 26, most = 1.2;
            int hand = random.Next(2) * 2 - 1;
            for (double gone = 0; gone < far; gone += RiverStep)
            {
                swing += hand * 4 * most / bend * RiverStep;
                if (Math.Abs(swing) >= most)
                {
                    swing = hand * most;
                    hand = -hand;
                    bend = 20 + random.Next(26);
                    most = 0.5 + 1.1 * random.NextDouble();
                }
                drift = drift * 0.97 + (random.NextDouble() - 0.5) * 0.012;
                double newX = wayX - wayY * drift + startX * 0.004, newY = wayY + wayX * drift + startY * 0.004;
                double norm = Math.Sqrt(newX * newX + newY * newY);
                wayX = newX / norm;
                wayY = newY / norm;

                // The first stretch is straight, so that it gets clear of the shore.
                double off = swing * Math.Min(1, gone / 15);
                double headX = wayX - wayY * off, headY = wayY + wayX * off, head = Math.Sqrt(headX * headX + headY * headY);
                x += headX / head * RiverStep;
                y += headY / head * RiverStep;
                var ahead = new TileCoord((int)(x + headX / head * 5), (int)(y + headY / head * 5));
                if (!map.Contains(ahead) || gone > 8 && !mayFlood(ahead)) break;
                course.Add((x, y));
            }
            return course;
        }

        private static void FloodDisc(GameMap map, double x, double y, double radius, Predicate<TileCoord> mayFlood)
        {
            int round = (int)radius + 1;
            for (int ty = (int)y - round; ty <= (int)y + round; ty++)
            {
                for (int tx = (int)x - round; tx <= (int)x + round; tx++)
                {
                    double awayX = tx + 0.5 - x, awayY = ty + 0.5 - y;
                    var tile = new TileCoord(tx, ty);
                    if (awayX * awayX + awayY * awayY <= radius * radius && map.Contains(tile) && mayFlood(tile)) map[tile] = TileType.Water;
                }
            }
        }

        /// <summary>Lets the last stretch fan out into the sea through an arm on either side.</summary>
        private static void AddDelta(GameMap map, Random random, List<(double x, double y)> course, double width, List<int> valleys, Predicate<TileCoord> mayFlood)
        {
            int apex = Math.Min(course.Count - 1, 20 + random.Next(16));
            var (fromX, fromY) = course[apex];
            double wayX = course[0].x - fromX, wayY = course[0].y - fromY, length = Math.Sqrt(wayX * wayX + wayY * wayY);
            if (length < 6) return;
            wayX /= length;
            wayY /= length;
            foreach (int hand in new[] { -1, 1 })
            {
                double x = fromX, y = fromY;
                var arm = new List<(double x, double y)>();
                bool reachesSea = false;
                for (double gone = 0; gone < length * 2.5; gone += RiverStep)
                {
                    // It leaves the river at a wide angle and then turns down to the sea.
                    double off = hand * Math.Max(0.25, 1.3 - gone / length), headX = wayX - wayY * off, headY = wayY + wayX * off;
                    double head = Math.Sqrt(headX * headX + headY * headY);
                    x += headX / head * RiverStep;
                    y += headY / head * RiverStep;
                    var tile = new TileCoord((int)x, (int)y);
                    if (!map.Contains(tile)) break;
                    if (gone > 7 && map[tile] == TileType.Water)
                    {
                        reachesSea = true;
                        break;
                    }
                    if (map[tile] != TileType.Water && !mayFlood(tile)) break;
                    arm.Add((x, y));
                }
                if (!reachesSea) continue;
                foreach (var (armX, armY) in arm)
                {
                    FloodDisc(map, armX, armY, Math.Max(1, width), mayFlood);
                    valleys.Add((int)armY * map.Width + (int)armX);
                }
            }
        }

        /// <summary>Crescent lakes where the river once had a bend.</summary>
        private static void AddOxbows(GameMap map, Random random, List<(double x, double y)> course, double widest, Predicate<TileCoord> mayFlood)
        {
            for (int i = 50; i < course.Count - 5; i += 25 + random.Next(60))
            {
                var (x, y) = course[i];
                double wayX = course[i + 4].x - course[i - 4].x, wayY = course[i + 4].y - course[i - 4].y, length = Math.Sqrt(wayX * wayX + wayY * wayY);
                int hand = random.Next(2) * 2 - 1;
                // Out from the river, at a right angle to it.
                double outX = -wayY / length * hand, outY = wayX / length * hand, size = 3 + 1.5 * random.NextDouble();
                double middleX = x + outX * (widest + size + 3), middleY = y + outY * (widest + size + 3);
                var lake = new List<TileCoord>();
                bool free = true;
                for (int ty = (int)middleY - 7; ty <= (int)middleY + 7 && free; ty++)
                {
                    for (int tx = (int)middleX - 7; tx <= (int)middleX + 7 && free; tx++)
                    {
                        double awayX = tx + 0.5 - middleX, awayY = ty + 0.5 - middleY, away = Math.Sqrt(awayX * awayX + awayY * awayY);
                        if (away > size + 0.8 || away < size - 0.8 || awayX * outX + awayY * outY < -0.3 * size) continue;
                        var tile = new TileCoord(tx, ty);
                        free = map.Contains(tile) && mayFlood(tile) && !map.Neighbours(tile).Any(n => map[n] == TileType.Water);
                        lake.Add(tile);
                    }
                }
                if (!free) continue;
                foreach (var tile in lake) map[tile] = TileType.Water;
            }
        }
    }
}
