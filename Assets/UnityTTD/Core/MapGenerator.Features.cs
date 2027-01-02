using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace UnityTTD.Core
{
    // Features large enough to see from far off: mountain ranges, large lakes and forests. With
    // ranges the land gets its shape before anything is built on it, so that they have room.
    // Only sums, products and roots are used, which come out the same on every computer.
    internal static partial class MapGenerator
    {
        /// <summary>By the setting: how much of the map lakes, or forests, are to cover.</summary>
        private static readonly double[] LakeShares = { 0, 0.02, 0.045, 0.08 };
        private static readonly double[] ForestShares = { 0, 0.1, 0.2, 0.32 };
        /// <summary>By the setting: the lower, the more of the map has ranges.</summary>
        private static readonly double[] RangeStarts = { 1, 0.56, 0.46, 0.34 };

        /// <summary>
        /// The highest a range may reach. A larger map has room for higher ones, unless a height
        /// above the tallest preset was asked for.
        /// </summary>
        public static int PeakHeight(int shorterSide, int hillHeight) => Math.Min(GameMap.MaxHeight,
            hillHeight > 24 ? hillHeight : Math.Max(hillHeight, (int)(1.35 * Math.Sqrt(shorterSide))));

        private static int Level(int setting) => Math.Max(0, Math.Min(3, setting));

        /// <summary>Smooth noise from 0 to 1 that can be asked for at any point.</summary>
        private readonly struct Noise
        {
            private readonly int seed;
            private readonly double cell;

            public Noise(int seed, double cell)
            {
                this.seed = seed;
                this.cell = Math.Max(1, cell);
            }

            public double At(double x, double y)
            {
                x = x / cell + 1000;
                y = y / cell + 1000;
                int gx = (int)x, gy = (int)y;
                double fx = x - gx, fy = y - gy;
                fx = fx * fx * (3 - 2 * fx);
                fy = fy * fy * (3 - 2 * fy);
                double south = Point(gx, gy) * (1 - fx) + Point(gx + 1, gy) * fx;
                double north = Point(gx, gy + 1) * (1 - fx) + Point(gx + 1, gy + 1) * fx;
                return south * (1 - fy) + north * fy;
            }

            private double Point(int x, int y)
            {
                unchecked
                {
                    uint mix = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                    mix = (mix ^ (mix >> 13)) * 1274126177;
                    mix = (mix ^ (mix >> 16)) * 2246822519;
                    return (mix ^ (mix >> 13)) / (double)uint.MaxValue;
                }
            }
        }

        private static double Ramp(double value)
        {
            value = Math.Max(0, Math.Min(1, value));
            return value * value * (3 - 2 * value);
        }

        /// <summary>How far a point is from the strip of land that joins the two first towns.</summary>
        internal static int FromNeck(int x, int y, TileCoord west, TileCoord east) => Math.Min(
            Math.Max(Math.Max(0, Math.Max(west.X - x, x - east.X)), Math.Abs(y - west.Y)),
            Math.Max(Math.Abs(x - east.X), Math.Max(0, Math.Max(Math.Min(west.Y, east.Y) - y, y - Math.Max(west.Y, east.Y)))));

        /// <summary>The value that this share of the numbers lies below. It puts them in order.</summary>
        private static float Below(float[] values, int count, double share)
        {
            Array.Sort(values, 0, count);
            return values[Math.Max(0, Math.Min(count - 1, (int)(count * share)))];
        }

        /// <summary>Large lakes with ragged shores and islands, away from the first towns.</summary>
        public static void AddLargeLakes(GameMap map, int seed, int amount, TileCoord west, TileCoord east)
        {
            amount = Level(amount);
            if (amount == 0) return;
            double cell = Math.Max(10, Math.Min(150, map.ShorterSide / 8.0));
            Noise broad = new Noise(unchecked(seed * 107 + 3), cell), shore = new Noise(unchecked(seed * 109 + 5), cell / 4),
                fine = new Noise(unchecked(seed * 113 + 7), cell / 12);
            var depth = new float[map.Area];
            var open = new float[map.Area];
            int free = 0;
            Parallel.For(0, map.Height, y =>
            {
                for (int x = 0; x < map.Width; x++)
                {
                    int index = y * map.Width + x;
                    bool dry = x < 3 || y < 3 || x >= map.Width - 3 || y >= map.Height - 3
                        || FromNeck(x, y, west, east) <= TownReach + 5 || map[new TileCoord(x, y)] != TileType.Grass;
                    depth[index] = dry ? float.MaxValue : (float)(broad.At(x, y) + 0.3 * shore.At(x, y) + 0.1 * fine.At(x, y));
                }
            });
            foreach (float value in depth)
            {
                if (value != float.MaxValue) open[free++] = value;
            }
            if (free == 0) return;
            float level = Below(open, free, Math.Min(1, LakeShares[amount] * map.Area / free));

            // Puddles left over at the edges of the noise are not lakes.
            int smallest = Math.Max(12, (int)(cell * cell / 30));
            var seen = new bool[map.Area];
            var lake = new List<int>();
            for (int start = 0; start < depth.Length; start++)
            {
                if (seen[start] || depth[start] >= level) continue;
                lake.Clear();
                lake.Add(start);
                seen[start] = true;
                for (int i = 0; i < lake.Count; i++)
                {
                    foreach (var next in map.Neighbours(new TileCoord(lake[i] % map.Width, lake[i] / map.Width)))
                    {
                        int index = next.Y * map.Width + next.X;
                        if (seen[index] || depth[index] >= level) continue;
                        seen[index] = true;
                        lake.Add(index);
                    }
                }
                if (lake.Count < smallest) continue;
                foreach (int index in lake) map[new TileCoord(index % map.Width, index / map.Width)] = TileType.Water;
            }
        }

        /// <summary>
        /// Shapes the whole land around what water there is: gentle hills, and ranges with
        /// valleys between them. Land lies at least one level above the water. The strip between
        /// the first towns stays level, for them and their road. Fjords lie
        /// between steep walls. The valleys of the great rivers
        /// get a flat plain with a terrace above it.
        /// </summary>
        public static void ShapeRanges(GameMap map, GameSettings settings, TileCoord west, TileCoord east, List<int> fjords, List<int> valleys)
        {
            int seed = settings.seed, peak = PeakHeight(map.ShorterSide, settings.hillHeight);
            int hills = Math.Min(8, Math.Max(0, settings.hillHeight));
            double cell = Math.Max(24, peak * 6.0);
            Noise ridge = new Noise(unchecked(seed * 127 + 11), cell), region = new Noise(unchecked(seed * 131 + 13), cell * 1.4),
                crest = new Noise(unchecked(seed * 137 + 17), cell / 3), spur = new Noise(unchecked(seed * 139 + 19), cell / 6),
                knob = new Noise(unchecked(seed * 199 + 71), cell / 14),
                bendX = new Noise(unchecked(seed * 149 + 23), cell / 2), bendY = new Noise(unchecked(seed * 151 + 29), cell / 2),
                hill = new Noise(unchecked(seed * 157 + 31), Math.Max(20, hills * 6)), bump = new Noise(unchecked(seed * 163 + 37), 10),
                plain = new Noise(unchecked(seed * 167 + 41), 90);
            double start = RangeStarts[Level(settings.mountainRanges)];
            double flattening = Math.Max(0, Math.Min(5, settings.variety)) / 5.0;
            double roughness = Level(settings.smoothness) * 0.7;

            // Ranges run where the noise passes its middle, and bend a little.
            double Rise(int x, int y)
            {
                double bentX = x + (bendX.At(x, y) - 0.5) * cell / 2, bentY = y + (bendY.At(x, y) - 0.5) * cell / 2;
                return Ramp(1 - Math.Abs(ridge.At(bentX, bentY) - 0.5) * 4) * (0.55 + 0.45 * crest.At(x, y));
            }
            double InRange(int x, int y) => Ramp((region.At(x, y) - start) * 5);
            // Land can rise one level a tile from the water, and from the strip between the first towns.
            var water = new List<int>();
            for (int index = 0; index < map.Area; index++)
            {
                if (map[new TileCoord(index % map.Width, index / map.Width)] == TileType.Water) water.Add(index);
            }
            float[] inland = null, fromRiver = null, fromFjord = null;
            Parallel.Invoke(
                () => inland = DistanceFrom(map, water),
                () => fromRiver = valleys.Count > 0 ? DistanceFrom(map, valleys) : null,
                () => fromFjord = fjords.Count > 0 ? DistanceFrom(map, fjords) : null);
            // Distances are looked up a little aside, and the land climbs from them faster in one place
            // than in another: otherwise its contours run in long straight lines and even steps.
            Noise asideX = new Noise(unchecked(seed * 269 + 127), 17), asideY = new Noise(unchecked(seed * 271 + 131), 17),
                steepness = new Noise(unchecked(seed * 277 + 137), 26), detail = new Noise(unchecked(seed * 281 + 139), 6);
            double Away(float[] from, int x, int y)
            {
                int ax = (int)Math.Round(x + (asideX.At(x, y) - 0.5) * 14), ay = (int)Math.Round(y + (asideY.At(x, y) - 0.5) * 14);
                return from[Math.Max(0, Math.Min(map.Height - 1, ay)) * map.Width + Math.Max(0, Math.Min(map.Width - 1, ax))];
            }
            double Ease(int x, int y) => 0.25 + 0.75 * Ramp((steepness.At(x, y) - 0.25) * 2);
            // The highest the land may be beside the strip between the first towns, which stays level.
            double ByNeck(int x, int y)
            {
                double beyond = NeckDistance(x, y, west, east) - TownReach - 2;
                return 1 + Math.Max(0, beyond - 12 * asideX.At(y, x)) * Ease(y, x);
            }
            double plainWidth = Math.Min(26, 5 + map.ShorterSide / 80.0);
            double ValleyFloor(int x, int y)
            {
                if (fromRiver == null) return peak;
                double away = Away(fromRiver, x, y);
                double plainEnd = plainWidth * (0.3 + 1.4 * plain.At(x * 4, y * 4));
                return away < plainEnd ? 1 : 1.6 + (away - plainEnd) * (0.15 + 0.4 * Ease(x, y));
            }
            // The walls of a fjord are at their highest a little way back from the water.
            double wallWidth = peak * 1.3;
            double FjordWall(int x, int y)
            {
                if (fromFjord == null) return 0;
                double away = Away(fromFjord, x, y);
                return away >= wallWidth ? 0 : Ramp(1.35 * (1 - away / wallWidth)) * (0.35 + 0.45 * crest.At(x, y)) * (0.8 + 0.4 * knob.At(x, y)) * peak;
            }
            double Room(int x, int y)
            {
                double shore = inland[y * map.Width + x] >= float.MaxValue ? peak : 1 + Math.Max(0, Away(inland, x, y) - 1) * Ease(x, y);
                return Math.Min(ValleyFloor(x, y), Math.Min(shore, ByNeck(x, y) - 1));
            }
            double Highest(bool anywhere)
            {
                double highest = 0;
                for (int x = 2; x < map.Width; x += 4)
                {
                    for (int y = 2; y < map.Height; y += 4)
                    {
                        if (map[new TileCoord(x, y)] == TileType.Water) continue;
                        highest = Math.Max(highest, Math.Min(anywhere ? peak : InRange(x, y) * Rise(x, y) * peak, Room(x, y)));
                    }
                }
                return highest;
            }
            // On a small map the noise can miss it altogether: let more of the land in until a range fits.
            double wanted = Math.Min(peak * 0.6, Highest(anywhere: true) * 0.75);
            for (int more = 0; more < 8 && Highest(anywhere: false) < wanted; more++) start -= 0.08;

            var height = new int[map.Width + 1, map.Height + 1];
            Parallel.For(0, map.Width + 1, x =>
            {
                for (int y = 0; y <= map.Height; y++)
                {
                    double low = Math.Max(0, hill.At(x, y) - 0.3) / 0.7 * hills;
                    if (flattening > 0) low *= 1 - flattening * Ramp((plain.At(x, y) - 0.35) * 3);
                    double level = 1 + low + (bump.At(x, y) - 0.5) * roughness;

                    double inRange = InRange(x, y);
                    if (inRange > 0)
                    {
                        double bentX = x + (bendX.At(x, y) - 0.5) * cell / 2, bentY = y + (bendY.At(x, y) - 0.5) * cell / 2;
                        double rise = Rise(x, y);
                        // Side valleys cut into the slopes, deepest half way up.
                        double cut = Ramp(1 - Math.Abs(spur.At(bentX, bentY) - 0.5) * 5) * rise * (1 - rise) * 1.6;
                        level += inRange * Math.Max(0, rise - cut) * (0.8 + 0.4 * knob.At(x, y)) * peak;
                    }
                    level = Math.Max(level, FjordWall(x, y));
                    // Small unevenness breaks up the bands of the hillsides.
                    level += (detail.At(x, y) - 0.5) * 2.2 * Ramp((level - 2) / 4);
                    level = Math.Min(level, ByNeck(x, y));
                    // Near water the slopes follow the shore, but not in step with it.
                    int cx = Math.Min(x, map.Width - 1), cy = Math.Min(y, map.Height - 1);
                    if (inland[cy * map.Width + cx] < float.MaxValue) level = Math.Min(level, 1 + Away(inland, cx, cy) * Ease(cx, cy));
                    level = Math.Min(level, ValleyFloor(x, y));
                    height[x, y] = Math.Max(1, Math.Min(peak, (int)Math.Round(level)));
                }
            });

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    if (map[new TileCoord(x, y)] != TileType.Water) continue;
                    height[x, y] = height[x + 1, y] = height[x, y + 1] = height[x + 1, y + 1] = 0;
                }
            }
            LowerSteepCorners(height);
            map.SetCornerHeights(height);
            FloodSeaLevel(map);
        }

        /// <summary>
        /// Levels a town site, and the land around it only as far as its slopes need. False,
        /// leaving the land as it was, if the ground is too steep or something is in the way.
        /// </summary>
        private static bool TryLevelNear(GameMap map, TileCoord site, int highest)
        {
            int level = SiteLevel(map, site);
            if (level > highest) return false;
            var before = new Dictionary<(int x, int y), int>();
            var moved = new Queue<(int x, int y)>();
            bool fits = true;
            void Move(int x, int y, int height)
            {
                int now = map.CornerHeight(x, y);
                if (now == height || !fits) return;
                if (!before.ContainsKey((x, y))) before.Add((x, y), now);
                // The four tiles that share the corner have to be open land.
                for (int ty = y - 1; ty <= y; ty++)
                {
                    for (int tx = x - 1; tx <= x; tx++)
                    {
                        var tile = new TileCoord(tx, ty);
                        if (map.Contains(tile) && map[tile] != TileType.Grass) fits = false;
                    }
                }
                map.SetCornerHeight(x, y, height);
                moved.Enqueue((x, y));
            }

            for (int y = site.Y - TownReach; y <= site.Y + TownReach + 1; y++)
            {
                for (int x = site.X - TownReach; x <= site.X + TownReach + 1; x++)
                {
                    fits &= Math.Abs(map.CornerHeight(x, y) - level) <= 3;
                    Move(x, y, level);
                }
            }
            while (moved.Count > 0 && fits)
            {
                var (x, y) = moved.Dequeue();
                int height = map.CornerHeight(x, y);
                for (int ny = y - 1; ny <= y + 1; ny++)
                {
                    for (int nx = x - 1; nx <= x + 1; nx++)
                    {
                        if (!map.ContainsCorner(nx, ny)) continue;
                        int beside = map.CornerHeight(nx, ny);
                        Move(nx, ny, Math.Max(height - 1, Math.Min(height + 1, beside)));
                    }
                }
                fits &= before.Count < 2500;
            }
            if (fits) return true;
            foreach (var pair in before) map.SetCornerHeight(pair.Key.x, pair.Key.y, pair.Value);
            return false;
        }

        /// <summary>
        /// Woods that are dense within and thin out at their edges, with clearings, and open
        /// country with a few single trees between them. None grow near the tops of the ranges.
        /// </summary>
        public static void AddForests(GameMap map, int seed, int amount, int treeLine)
        {
            double cell = Math.Max(14, Math.Min(90, map.ShorterSide / 12.0));
            Noise broad = new Noise(unchecked(seed * 173 + 43), cell), edge = new Noise(unchecked(seed * 179 + 47), cell / 3),
                fine = new Noise(unchecked(seed * 181 + 53), 5), clearing = new Noise(unchecked(seed * 191 + 59), 9),
                stocking = new Noise(unchecked(seed * 283 + 149), 11);
            var random = new GameRandom(unchecked(seed * 193 + 61));
            var wood = new float[map.Area];
            Parallel.For(0, map.Height, y =>
            {
                for (int x = 0; x < map.Width; x++)
                {
                    // Slopes are more often wooded than the plains, where people farm.
                    double slopes = 0.3 * Ramp((map.TileHeight(new TileCoord(x, y)) - 5) / 8.0);
                    wood[y * map.Width + x] = (float)(broad.At(x, y) + 0.4 * edge.At(x, y) + 0.15 * fine.At(x, y) + slopes);
                }
            });
            float start = Below((float[])wood.Clone(), wood.Length, 1 - ForestShares[Level(amount)]);

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (map[tile] != TileType.Grass) continue;
                    double within = wood[y * map.Width + x] - start;
                    double chance = within < 0 ? 0.02 : 0.3 + 0.65 * Math.Min(1, within / 0.12);
                    if (within >= 0 && clearing.At(x, y) < 0.2) chance = 0.05;
                    chance *= Math.Max(0, Math.Min(1, (treeLine - map.TileHeight(tile)) / (treeLine * 0.2 + 1)));
                    // Inside a wood the trees stand close in places and far apart in others.
                    if (within >= 0) chance *= 0.3 + 0.75 * Ramp((stocking.At(x, y) - 0.3) * 2.5);
                    if (random.Next(1000) < chance * 1000) map[tile] = TileType.Trees;
                }
            }
        }

        /// <summary>Bare rock on the tops of the ranges.</summary>
        public static void AddRockyTops(GameMap map, int seed, int peak)
        {
            // The land does not always come up to the height that was aimed for.
            peak = Math.Min(peak, map.HighestPoint);
            var ragged = new Noise(unchecked(seed * 197 + 67), 7);
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    // Trees would leave squares of grass in the rock, so none grow there.
                    if (map[tile] != TileType.Grass && map[tile] != TileType.Trees) continue;
                    double high = map.TileHeight(tile) + (ragged.At(x, y) - 0.5) * peak * 0.2;
                    if (high <= peak * 0.58) continue;
                    map[tile] = TileType.Grass;
                    map.SetCover(tile, GroundCover.Crag);
                }
            }
        }
    }
}
