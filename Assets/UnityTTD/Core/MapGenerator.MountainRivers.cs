using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace UnityTTD.Core
{
    // Rivers that rise high on the mountain ranges and join one another on their way down.
    internal static partial class MapGenerator
    {
        /// <summary>What a level uphill costs a river, against 3 to 30 for a tile.</summary>
        private const int ClimbCost = 40;
        private const int BesideTownCost = 30;
        private const int SpringsApart = 20;

        private static readonly (int dx, int dy)[] FlowSteps = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        private static void AddMountainRivers(GameMap map, int seed, int amount, int peak, bool rocks, List<List<TileCoord>> mainRivers)
        {
            int lowest = Math.Max(3, peak * 4 / 10), highest = peak * 7 / 10;
            var places = new List<TileCoord>();
            for (int y = 1; y < map.Height - 1; y++)
            {
                for (int x = 1; x < map.Width - 1; x++)
                {
                    var tile = new TileCoord(x, y);
                    int height = map.TileHeight(tile);
                    if (height >= lowest && height <= highest && CanCarryRiver(map, tile)) places.Add(tile);
                }
            }
            if (places.Count == 0) return;

            var random = new Random(unchecked(seed * 211 + 73));
            var down = WaysDown(map, seed, random);
            int wanted = Math.Max(2, places.Count / 1200) * (amount == 1 ? 2 : amount == 3 ? 3 : 5) / 2;
            var springs = new List<TileCoord>();
            for (int attempt = 0; attempt < wanted * 20 && springs.Count < wanted; attempt++)
            {
                var spring = places[random.Next(places.Count)];
                if (!CanCarryRiver(map, spring) || springs.Exists(s => Apart(s, spring) < SpringsApart)) continue;
                var course = new List<TileCoord> { spring };
                while (map[course[course.Count - 1]] != TileType.Water)
                {
                    var tile = course[course.Count - 1];
                    int way = down[tile.Y * map.Width + tile.X];
                    if (way == 0) break;
                    course.Add(tile.Offset(FlowSteps[way - 1].dx, FlowSteps[way - 1].dy));
                }
                var end = course[course.Count - 1];
                // Joining a river on its rapids would leave the two at different heights.
                if (map[end] != TileType.Water || !map.IsFlat(end) || course.Count < 6) continue;
                if (HugsBuildings(map, course) || !TryCarve(map, course)) continue;
                springs.Add(spring);
                mainRivers.Add(course);
                if (!rocks) continue;
                // It wells up among bare rock.
                foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (1, 1) })
                {
                    var near = spring.Offset(dx, dy);
                    if (map.Contains(near) && map[near] == TileType.Grass) map.SetCover(near, GroundCover.Crag);
                }
            }
        }

        /// <summary>
        /// For every tile the step that leads most easily down to a sea or lake: one more than its
        /// place in FlowSteps, or 0 where there is none. It spreads out from the water, so all
        /// that flows through a tile goes on the same way, as in nature.
        /// </summary>
        private static byte[] WaysDown(GameMap map, int seed, Random random)
        {
            var down = new byte[map.Area];
            var cost = new int[map.Area];
            // Softer ground in winding strips, which gathers the streams and bends them.
            var ground = new Noise(unchecked(seed * 157 + 5), 9);
            // Costs in the queue never differ by more than one step, so a ring of lists will do.
            var ring = new List<int>[512];
            for (int i = 0; i < ring.Length; i++) ring[i] = new List<int>();
            int waiting = 0;
            // What a tile is like does not depend on the order they are reached in, so it is
            // looked up beforehand, shared between the processors. -1 where no river can go.
            var heights = new int[map.Area];
            var hindrance = new int[map.Area];
            Parallel.For(0, map.Height, y =>
            {
                for (int x = 0; x < map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    int index = y * map.Width + x;
                    heights[index] = map.TileHeight(tile);
                    hindrance[index] = CanCarryRiver(map, tile) ? Hardness(ground, tile) + (BesideBuilding(map, tile) ? BesideTownCost : 0) : -1;
                }
            });
            for (int index = 0; index < cost.Length; index++)
            {
                var tile = new TileCoord(index % map.Width, index / map.Width);
                bool sea = map[tile] == TileType.Water && map.IsFlat(tile) && map.TileHeight(tile) == 0;
                cost[index] = sea ? 0 : int.MaxValue;
                if (!sea) continue;
                ring[0].Add(index);
                waiting++;
            }

            for (int now = 0; waiting > 0; now++)
            {
                var due = ring[now % ring.Length];
                for (int i = 0; i < due.Count; i++)
                {
                    int index = due[i];
                    waiting--;
                    if (cost[index] != now) continue;
                    var tile = new TileCoord(index % map.Width, index / map.Width);
                    int height = heights[index];
                    for (int step = 0; step < FlowSteps.Length; step++)
                    {
                        // From the tile that would flow into this one.
                        var above = tile.Offset(-FlowSteps[step].dx, -FlowSteps[step].dy);
                        if (!map.Contains(above)) continue;
                        int from = above.Y * map.Width + above.X;
                        if (hindrance[from] < 0) continue;
                        int climb = Math.Min(8, Math.Max(0, height - heights[from]));
                        int total = now + 3 + random.Next(4) + hindrance[from] + climb * ClimbCost;
                        if (total >= cost[from]) continue;
                        cost[from] = total;
                        down[from] = (byte)(step + 1);
                        ring[total % ring.Length].Add(from);
                        waiting++;
                    }
                }
                due.Clear();
            }
            return down;
        }

        /// <summary>From 0 in the middle of a strip of soft ground to 24 well away from it.</summary>
        private static int Hardness(Noise ground, TileCoord tile)
        {
            double off = Math.Abs(ground.At(tile.X, tile.Y) - 0.5);
            return (int)Math.Min(24, off * 120);
        }

        /// <summary>Whether a river would squeeze past towns or roads for so long that it looks like a moat.</summary>
        private static bool HugsBuildings(GameMap map, List<TileCoord> course)
        {
            int squeezed = 0;
            foreach (var tile in course) squeezed += BesideBuilding(map, tile) ? 1 : 0;
            return squeezed > 3 + course.Count / 10;
        }

        private static bool BesideBuilding(GameMap map, TileCoord tile)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    var near = tile.Offset(x, y);
                    if (map.Contains(near) && map[near] != TileType.Water && !CanCarryRiver(map, near)) return true;
                }
            }
            return false;
        }
    }
}
