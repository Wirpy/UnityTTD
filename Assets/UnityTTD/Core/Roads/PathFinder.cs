using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityTTD.Core
{
    public static class PathFinder
    {
        /// <summary>Shortest four-direction path, both ends included, or null if there is none.</summary>
        public static List<TileCoord> Find(GameMap map, TileCoord from, TileCoord to, Func<TileCoord, bool> passable)
        {
            var cameFrom = new Dictionary<TileCoord, TileCoord> { { from, from } };
            var open = new Queue<TileCoord>();
            open.Enqueue(from);

            while (open.Count > 0)
            {
                var current = open.Dequeue();
                if (current.Equals(to))
                {
                    var path = new List<TileCoord> { current };
                    while (!current.Equals(from))
                    {
                        current = cameFrom[current];
                        path.Add(current);
                    }
                    path.Reverse();
                    return path;
                }

                foreach (var next in map.Neighbours(current))
                {
                    if (cameFrom.ContainsKey(next) || !passable(next)) continue;
                    cameFrom[next] = current;
                    open.Enqueue(next);
                }
            }

            return null;
        }

        /// <summary>
        /// How far it is from one tile of a road path to the next: 1, about 1.41 across a corner,
        /// or the whole length of a bridge or tunnel.
        /// </summary>
        public static float StepLength(TileCoord a, TileCoord b) => a.X != b.X && a.Y != b.Y ? 1.41421356f : a.ManhattanDistance(b);

        /// <summary>Shortest way by tramway, or null if there is none.</summary>
        public static List<TileCoord> FindTram(GameMap map, TileCoord from, TileCoord to) =>
            map.HasTram(from) && map.HasTram(to) ? Shortest(from, to, tile => map.TramLinks(tile)) : null;

        /// <summary>
        /// Shortest way by road, including diagonal stretches, or null if there is none. It goes
        /// round road works, and through them only when there is no other way.
        /// </summary>
        public static List<TileCoord> FindRoad(GameMap map, TileCoord from, TileCoord to) =>
            map.roadWorks.Count == 0 ? Road(map, from, to, false)
            : Road(map, from, to, true) ?? Road(map, from, to, false);

        private static List<TileCoord> Road(GameMap map, TileCoord from, TileCoord to, bool avoidWorks) =>
            Shortest(from, to, tile => map.RoadLinks(tile).Where(next =>
                map.MayDrive(tile, next) && (!avoidWorks || next.Equals(to) || !map.HasRoadWorks(next))));

        private static List<TileCoord> Shortest(TileCoord from, TileCoord to, Func<TileCoord, IEnumerable<TileCoord>> links)
        {
            var distance = new Dictionary<TileCoord, float> { { from, 0f } };
            var cameFrom = new Dictionary<TileCoord, TileCoord>();
            var open = new List<TileCoord> { from };

            while (open.Count > 0)
            {
                int nearest = 0;
                for (int i = 1; i < open.Count; i++)
                {
                    if (distance[open[i]] < distance[open[nearest]]) nearest = i;
                }
                var current = open[nearest];
                open.RemoveAt(nearest);

                if (current.Equals(to))
                {
                    var path = new List<TileCoord> { current };
                    while (!current.Equals(from))
                    {
                        current = cameFrom[current];
                        path.Add(current);
                    }
                    path.Reverse();
                    return path;
                }

                foreach (var next in links(current))
                {
                    float total = distance[current] + StepLength(current, next);
                    if (distance.TryGetValue(next, out var known) && known <= total) continue;
                    distance[next] = total;
                    cameFrom[next] = current;
                    if (!open.Contains(next)) open.Add(next);
                }
            }

            return null;
        }
    }
}
