using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    // Seas, rivers, and finding dry land for towns on a heightmap. The sea lies at height 0.
    internal static partial class MapGenerator
    {
        /// <summary>How far a town reaches from its centre.</summary>
        private const int TownReach = 3;
        /// <summary>Seas, rivers and river mouths grow with the map up to this side, and no further.</summary>
        private const int LargestCoastSide = 512;
        /// <summary>How many tiles a river on a large map may look over for its way to water.</summary>
        private const int CourseSearchLimit = 12000;

        /// <summary>
        /// Which edges have sea, one bit each: 1 south, 2 west, 4 east, 8 north. For one or two
        /// coasts and for random edges it depends on the map number.
        /// </summary>
        public static int SeaEdges(int seed, int coasts, int chosen = 0) => SeaEdges(new Random(unchecked(seed * 71 + 13)), coasts, chosen);

        private static int SeaEdges(Random random, int coasts, int chosen)
        {
            // One coast is the south or the west; a second is the edge across a corner from it.
            int first = random.Next(2);
            switch (coasts)
            {
                case 1: return 1 << first;
                case 2: return 5 << first;
                case 3: return 15;
                case 4: return random.Next(1, 16);
                case 5: return chosen & 15;
                default: return 0;
            }
        }

        /// <summary>Floods a ragged strip along the water edges, leaving room around the towns.</summary>
        public static void AddSea(GameMap map, int seed, int coasts, int chosen, params TileCoord[] towns)
        {
            var random = new Random(unchecked(seed * 71 + 13));
            int wet = SeaEdges(random, coasts, chosen);

            int shallowest = 2, deepest = Math.Max(shallowest + 2, Math.Min(map.ShorterSide, LargestCoastSide) / 8);
            for (int edge = 0; edge < 4; edge++)
            {
                if ((wet & 1 << edge) == 0) continue;
                int depth = (shallowest + deepest) / 2;
                // Edges 0 and 3 are the south and north, which run west to east.
                int length = edge == 0 || edge == 3 ? map.Width : map.Height;
                for (int along = 0; along < length; along++)
                {
                    depth = Math.Max(shallowest, Math.Min(deepest, depth + random.Next(-1, 2)));
                    for (int inland = 0; inland < depth; inland++)
                    {
                        int far = (edge == 2 ? map.Width : map.Height) - 1 - inland;
                        var tile = edge == 0 ? new TileCoord(along, inland)
                            : edge == 1 ? new TileCoord(inland, along)
                            : edge == 2 ? new TileCoord(far, along)
                            : new TileCoord(along, far);
                        if (!Array.Exists(towns, t => Apart(t, tile) <= TownReach + 2)) map[tile] = TileType.Water;
                    }
                }
            }
        }

        /// <summary>Makes water of every open tile that lies flat at sea level.</summary>
        public static void FloodSeaLevel(GameMap map)
        {
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    bool low = map.TileHeight(tile) == 0 && map.IsFlat(tile);
                    if (low && map[tile] == TileType.Grass) map[tile] = TileType.Water;
                    else if (!low && map[tile] == TileType.Water) map[tile] = TileType.Grass;
                }
            }
        }

        /// <summary>
        /// Finds the dry ground nearest the wanted spot that a town fits on, and levels it. Towns
        /// keep at least 12 tiles apart, so that levelling one leaves the other alone.
        /// </summary>
        public static TileCoord LevelTownSite(GameMap map, TileCoord wanted, TileCoord? other = null)
        {
            TileCoord? best = null;
            int margin = TownReach + 1;
            for (int y = margin; y < map.Height - margin; y++)
            {
                for (int x = margin; x < map.Width - margin; x++)
                {
                    var centre = new TileCoord(x, y);
                    if (best != null && centre.ManhattanDistance(wanted) >= best.Value.ManhattanDistance(wanted)) continue;
                    if (other != null && Apart(centre, other.Value) < 12) continue;
                    if (IsDry(map, centre)) best = centre;
                }
            }
            if (best == null) throw new InvalidOperationException("This heightmap has too little land for two towns on a map this size.");

            var site = best.Value;
            LevelAround(map, site, SiteLevel(map, site));
            return site;
        }

        /// <summary>The height a town here would be levelled to: the middle one of its corners.</summary>
        private static int SiteLevel(GameMap map, TileCoord site)
        {
            var heights = new List<int>();
            for (int y = site.Y - TownReach; y <= site.Y + TownReach + 1; y++)
            {
                for (int x = site.X - TownReach; x <= site.X + TownReach + 1; x++) heights.Add(map.CornerHeight(x, y));
            }
            heights.Sort();
            return Math.Max(1, heights[heights.Count / 2]);
        }

        private static void LevelAround(GameMap map, TileCoord site, int level)
        {
            int low = site.X - TownReach, high = site.X + TownReach + 1;
            int south = site.Y - TownReach, north = site.Y + TownReach + 1;
            // The rest of the land follows, one level for each tile away at most.
            for (int y = 0; y <= map.Height; y++)
            {
                for (int x = 0; x <= map.Width; x++)
                {
                    int away = Math.Max(Math.Max(0, Math.Max(low - x, x - high)), Math.Max(0, Math.Max(south - y, y - north)));
                    int height = Math.Max(level - away, Math.Min(level + away, map.CornerHeight(x, y)));
                    map.SetCornerHeight(x, y, height);
                }
            }
            FloodSeaLevel(map);
        }

        private static bool IsDry(GameMap map, TileCoord centre)
        {
            for (int y = -TownReach; y <= TownReach; y++)
            {
                for (int x = -TownReach; x <= TownReach; x++)
                {
                    if (map[centre.Offset(x, y)] != TileType.Grass) return false;
                }
            }
            return true;
        }

        private static int Apart(TileCoord a, TileCoord b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

        /// <summary>
        /// Runs rivers from inland springs down to the sea, a lake or an earlier river. As in
        /// OpenTTD they only flow downhill, and where they drop a level they make rapids. Some
        /// end inland in a lake or wetland of their own, and a long one that reaches sea level
        /// grows wider on the way. Call it after the hills: it cuts the valley each river needs,
        /// and never raises land. With a peak, the land has ranges of about that height: rivers
        /// run down from them first, and the others keep to the low ground.
        /// </summary>
        public static void AddRivers(GameMap map, int seed, int amount, int peak = 0, bool rocks = false, bool natural = false)
        {
            if (amount <= 0) return;
            var random = new Random(unchecked(seed * 89 + 17));
            // Past 256 by 256, rivers thin out to about as many as OpenTTD digs.
            int area = map.Area <= 65536 ? map.Area : 65536 + (map.Area - 65536) / 16;
            int wanted = Math.Max(1, area / 2304) * (amount == 1 ? 2 : amount == 3 ? 3 : 5);
            int shortest = Math.Max(6, Math.Min(map.ShorterSide, LargestCoastSide) / 8);
            var mainRivers = new List<List<TileCoord>>();
            if (peak > 0) AddMountainRivers(map, seed, amount, peak, rocks, mainRivers);
            int highestSpring = peak > 0 ? Math.Max(2, peak / 4) : GameMap.MaxHeight;
            bool large = Math.Max(map.Width, map.Height) > 256;
            // Strips of soft ground for the rivers of a natural landscape to wind along.
            Noise? ground = natural ? new Noise(unchecked(seed * 311 + 163), 8) : (Noise?)null;

            for (int attempt = 0; attempt < wanted * 30 && wanted > 0; attempt++)
            {
                TileCoord? spring = null;
                // Of a few places, the highest makes the best spring.
                for (int pick = 0; pick < 8; pick++)
                {
                    var tile = new TileCoord(random.Next(1, map.Width - 1), random.Next(1, map.Height - 1));
                    if (map.TileHeight(tile) > highestSpring || !CanCarryRiver(map, tile) || map.Neighbours(tile).Any(n => map[n] == TileType.Water)) continue;
                    if (spring == null || map.TileHeight(tile) > map.TileHeight(spring.Value)) spring = tile;
                }
                if (spring == null) continue;

                // On a large map other water is usually too far off to be worth looking for.
                var course = large && random.Next(4) != 0 ? null : CourseToWater(map, spring.Value, random, ground);
                // Now and then, or when there is no way to other water, a river makes its own.
                List<(TileCoord, TileType)> mouth = null;
                if (course == null || random.Next(4) == 0)
                {
                    mouth = MakeRiverMouth(map, spring.Value, shortest, random, natural);
                    if (mouth != null) course = CourseToWater(map, spring.Value, random, ground);
                }
                if (course != null && course.Count > shortest && !(peak > 0 && HugsBuildings(map, course)) && TryCarve(map, course))
                {
                    wanted--;
                    if (map.TileHeight(course[course.Count - 1]) == 0) mainRivers.Add(course);
                }
                else if (mouth != null)
                {
                    foreach (var (tile, was) in mouth) map[tile] = was;
                }
            }

            // Rapids are widened last, when the water above and below them is as wide as it gets.
            foreach (bool rapids in new[] { false, true })
            {
                foreach (var course in mainRivers) Widen(map, course, rapids);
            }
        }

        /// <summary>
        /// A lake or, twice as often, a wetland on flat ground no higher than the spring, for a
        /// river to end in. Returns what each changed tile was, or null if no place was found.
        /// </summary>
        private static List<(TileCoord, TileType)> MakeRiverMouth(GameMap map, TileCoord spring, int shortest, Random random, bool natural)
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                // Near the spring, so that a river on a large map can reach it.
                var centre = Math.Max(map.Width, map.Height) <= 256
                    ? new TileCoord(random.Next(1, map.Width - 1), random.Next(1, map.Height - 1))
                    : new TileCoord(random.Next(Math.Max(1, spring.X - 48), Math.Min(map.Width - 1, spring.X + 48)),
                        random.Next(Math.Max(1, spring.Y - 48), Math.Min(map.Height - 1, spring.Y + 48)));
                int level = map.TileHeight(centre);
                bool Fits(TileCoord t) => map.Contains(t) && CanCarryRiver(map, t) && map.IsFlat(t) && map.TileHeight(t) == level;
                if (!Fits(centre) || level > map.TileHeight(spring) || centre.ManhattanDistance(spring) <= shortest) continue;
                if (map.Neighbours(centre).Any(n => !Fits(n))) continue;

                var changed = new List<(TileCoord, TileType)>();
                void Set(TileCoord t, TileType type)
                {
                    changed.Add((t, map[t]));
                    map[t] = type;
                }
                Set(centre, TileType.Water);

                if (random.Next(3) == 0)
                {
                    if (natural) FillRaggedPool(map, centre, random, Fits, Set);
                    else
                    {
                        int reach = (3 + random.Next(8)) / 2;
                        // Twice over, so that the lake fills out evenly on every side.
                        for (int pass = 0; pass < 2; pass++)
                        {
                            for (int ring = 1; ring <= reach; ring++)
                            {
                                foreach (var tile in Ring(centre, ring))
                                {
                                    if (Fits(tile) && map.Neighbours(tile).Any(n => map[n] == TileType.Water)) Set(tile, TileType.Water);
                                }
                            }
                        }
                    }
                }
                else if (natural)
                {
                    FillWetland(map, centre, random, Math.Max(8, Math.Min(10, centre.ManhattanDistance(spring) / 2)), Fits, Set);
                }
                else
                {
                    // Pools and, half the time, trees, in a ragged circle.
                    int radius = Math.Max(8, Math.Min(10, centre.ManhattanDistance(spring) / 2));
                    bool wooded = random.Next(2) == 0;
                    for (int ring = 1; ring <= radius; ring++)
                    {
                        foreach (var tile in Ring(centre, ring))
                        {
                            int x = tile.X - centre.X, y = tile.Y - centre.Y;
                            if (!Fits(tile) || x * x + y * y > radius * radius && random.Next(4) != 0) continue;
                            if (random.Next(3) == 0) Set(tile, TileType.Water);
                            else if (wooded && map[tile] == TileType.Grass && random.Next(2) == 0) Set(tile, TileType.Trees);
                        }
                    }
                }
                return changed;
            }
            return null;
        }

        /// <summary>The tiles this many steps out from the centre, going round a square.</summary>
        private static IEnumerable<TileCoord> Ring(TileCoord centre, int reach)
        {
            for (int i = -reach; i < reach; i++)
            {
                yield return centre.Offset(i, -reach);
                yield return centre.Offset(reach, i);
                yield return centre.Offset(-i, reach);
                yield return centre.Offset(-reach, -i);
            }
        }

        /// <summary>
        /// Makes a long river two tiles wide from a third of the way down and three from two
        /// thirds, as far as the ground beside it can be cut to fit.
        /// </summary>
        private static void Widen(GameMap map, List<TileCoord> course, bool rapids)
        {
            var spring = course[0];
            int longRiver = Math.Max(24, Math.Min(64, map.ShorterSide / 2));
            for (int i = 0; i < course.Count - 1; i++)
            {
                var tile = course[i];
                int width = Math.Min(3, tile.ManhattanDistance(spring) / (longRiver / 3) + 1);
                if (width < 2 || map.IsFlat(tile) == rapids) continue;

                int first = width == 3 ? -1 : 0;
                for (int dy = first; dy <= 1; dy++)
                {
                    for (int dx = first; dx <= 1; dx++)
                    {
                        // Rapids only widen across the way the river runs.
                        bool alongX = map.SlopeAt(tile) == Slope.AlongX;
                        if ((dx != 0 || dy != 0) && (!rapids || (alongX ? dx : dy) == 0)) TryWiden(map, tile, tile.Offset(dx, dy));
                    }
                }
            }
        }

        /// <summary>Gives a tile the same shape and water as this piece of river, if the land allows.</summary>
        private static void TryWiden(GameMap map, TileCoord river, TileCoord tile)
        {
            if (!map.Contains(tile) || !CanCarryRiver(map, tile)) return;
            bool rapids = !map.IsFlat(river);
            if (rapids)
            {
                // There has to be water to run from and to.
                int x = map.SlopeAt(river) == Slope.AlongX ? 1 : 0, y = 1 - x;
                foreach (var end in new[] { tile.Offset(x, y), tile.Offset(-x, -y) })
                {
                    if (!map.Contains(end) || map[end] != TileType.Water) return;
                }
            }

            var before = new List<(int x, int y, int height)>();
            bool fits = true;
            for (int y = 0; y <= 1; y++)
            {
                for (int x = 0; x <= 1; x++)
                {
                    int wanted = map.CornerHeight(river.X + x, river.Y + y);
                    int height = map.CornerHeight(tile.X + x, tile.Y + y);
                    if (height == wanted) continue;
                    // Cut down a level at most, and never bank up.
                    fits &= height == wanted + 1;
                    before.Add((tile.X + x, tile.Y + y, height));
                }
            }
            if (!fits) return;
            foreach (var (x, y, height) in before) map.SetCornerHeight(x, y, height - 1);

            foreach (var (x, y, _) in before)
            {
                // Nothing built or wet may move, and no step may become too high.
                for (int ty = y - 1; ty <= y && fits; ty++)
                {
                    for (int tx = x - 1; tx <= x && fits; tx++)
                    {
                        var beside = new TileCoord(tx, ty);
                        fits = !map.Contains(beside) || beside.Equals(tile) || CanCarryRiver(map, beside);
                    }
                }
                for (int ny = y - 1; ny <= y + 1 && fits; ny++)
                {
                    for (int nx = x - 1; nx <= x + 1 && fits; nx++)
                    {
                        fits = !map.ContainsCorner(nx, ny) || Math.Abs(map.CornerHeight(x, y) - map.CornerHeight(nx, ny)) <= 1;
                    }
                }
            }

            if (fits) map[tile] = TileType.Water;
            else
            {
                foreach (var (x, y, height) in before) map.SetCornerHeight(x, y, height);
            }
        }

        private static bool CanCarryRiver(GameMap map, TileCoord tile) =>
            (map[tile] == TileType.Grass || map[tile] == TileType.Trees) && map.LayersAt(tile).Count == 0;

        private static bool Any(this IEnumerable<TileCoord> tiles, Predicate<TileCoord> test)
        {
            foreach (var tile in tiles)
            {
                if (test(tile)) return true;
            }
            return false;
        }

        /// <summary>
        /// The easiest way from a spring to water, the water tile last. Climbing costs much more
        /// than going round, and a little chance makes the course wander.
        /// </summary>
        private static List<TileCoord> CourseToWater(GameMap map, TileCoord spring, Random random, Noise? ground)
        {
            var cost = new Dictionary<TileCoord, int> { { spring, 0 } };
            var cameFrom = new Dictionary<TileCoord, TileCoord>();
            var open = new SortedSet<(int cost, int index)> { (0, spring.Y * map.Width + spring.X) };
            // Up to 256 by 256 it may look as far as it likes.
            int limit = Math.Max(map.Width, map.Height) > 256 ? CourseSearchLimit : int.MaxValue;
            int looked = 0;
            while (open.Count > 0 && looked++ < limit)
            {
                var next = open.Min;
                open.Remove(next);
                var tile = new TileCoord(next.index % map.Width, next.index / map.Width);
                if (next.cost > cost[tile]) continue;
                if (map[tile] == TileType.Water)
                {
                    // Water above the spring cannot be flowed into.
                    if (!map.IsFlat(tile) || map.TileHeight(tile) > map.TileHeight(spring)) continue;
                    var course = new List<TileCoord> { tile };
                    while (!tile.Equals(spring)) course.Add(tile = cameFrom[tile]);
                    course.Reverse();
                    return course;
                }

                foreach (var beside in map.Neighbours(tile))
                {
                    if (!CanCarryRiver(map, beside) && map[beside] != TileType.Water) continue;
                    int climb = Math.Max(0, map.TileHeight(beside) - map.TileHeight(tile));
                    int total = next.cost + 4 + random.Next(6) + climb * 40 + (ground == null ? 0 : Hardness(ground.Value, beside));
                    if (cost.TryGetValue(beside, out var known) && known <= total) continue;
                    cost[beside] = total;
                    cameFrom[beside] = tile;
                    open.Add((total, beside.Y * map.Width + beside.X));
                }
            }
            return null;
        }

        /// <summary>
        /// Cuts the bed of a river and fills it. False, leaving the map as it was, if the land
        /// around cannot be made to fit.
        /// </summary>
        private static bool TryCarve(GameMap map, List<TileCoord> course)
        {
            int last = course.Count - 1;
            // The lowest ground from each tile up to the spring: how high the river may be there.
            var room = new int[course.Count];
            for (int i = 0, low = int.MaxValue; i < last; i++) room[i] = low = Math.Min(low, map.TileHeight(course[i]));

            // Only the corners the river cuts, and those their slopes drag down with them, are
            // remembered: copying the whole of a large map for every river would take too long.
            var before = new Dictionary<(int x, int y), int>();
            var lowered = new Queue<(int x, int y)>();
            void Cap(int x, int y, int level)
            {
                int now = map.CornerHeight(x, y);
                if (now <= level) return;
                if (!before.ContainsKey((x, y))) before.Add((x, y), now);
                map.SetCornerHeight(x, y, level);
                lowered.Enqueue((x, y));
            }

            // Heights are read while planning, and cut once the whole course is known.
            var caps = new List<(int x, int y, int level)>();
            int bed = map.TileHeight(course[last]);
            bool rapidsBelow = false;
            var levels = new int[last];
            var rising = new bool[last];
            for (int i = last - 1; i >= 0; i--)
            {
                var tile = course[i];
                var down = course[i + 1];
                bool straight = i > 0 && tile.X * 2 == course[i - 1].X + down.X && tile.Y * 2 == course[i - 1].Y + down.Y;
                rising[i] = straight && !rapidsBelow && i < last - 1 && i > 1 && room[i - 1] > bed && room[i] >= bed;
                levels[i] = bed;
                for (int y = tile.Y; y <= tile.Y + 1; y++)
                {
                    for (int x = tile.X; x <= tile.X + 1; x++)
                    {
                        // The two corners away from the downstream tile stand a level higher.
                        bool upstream = rising[i] && (down.X != tile.X ? x == tile.X + (down.X > tile.X ? 0 : 1) : y == tile.Y + (down.Y > tile.Y ? 0 : 1));
                        caps.Add((x, y, upstream ? bed + 1 : bed));
                    }
                }
                rapidsBelow = rising[i];
                if (rising[i]) bed++;
            }

            foreach (var (x, y, level) in caps) Cap(x, y, level);
            while (lowered.Count > 0)
            {
                var (x, y) = lowered.Dequeue();
                int height = map.CornerHeight(x, y);
                for (int ny = y - 1; ny <= y + 1; ny++)
                {
                    for (int nx = x - 1; nx <= x + 1; nx++)
                    {
                        if (map.ContainsCorner(nx, ny)) Cap(nx, ny, height + 1);
                    }
                }
            }

            // Everything that was there must lie as before, and the river as planned.
            bool fits = true;
            foreach (var (cx, cy) in before.Keys)
            {
                for (int y = cy - 1; y <= cy && fits; y++)
                {
                    for (int x = cx - 1; x <= cx && fits; x++)
                    {
                        var tile = new TileCoord(x, y);
                        if (map.Contains(tile)) fits = map[tile] == TileType.Grass || map[tile] == TileType.Trees;
                    }
                }
            }
            for (int i = 0; i < last && fits; i++)
            {
                var tile = course[i];
                fits = map.TileHeight(tile) == levels[i] && (rising[i]
                    ? map.SlopeAt(tile) == (course[i + 1].X != tile.X ? Slope.AlongX : Slope.AlongY)
                    : map.IsFlat(tile));
            }

            if (!fits)
            {
                foreach (var pair in before) map.SetCornerHeight(pair.Key.x, pair.Key.y, pair.Value);
                return false;
            }
            for (int i = 0; i < last; i++) map[course[i]] = TileType.Water;
            return true;
        }
    }
}
