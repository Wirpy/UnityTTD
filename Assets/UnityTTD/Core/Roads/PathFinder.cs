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

        /// <summary>The same, where the two may be joined over or under by raised or sunken road.</summary>
        public static float StepLength(GameMap map, TileCoord a, TileCoord b, bool tram) =>
            map.FreeRoadBetween(a, b, tram)?.Length ?? StepLength(a, b);

        /// <summary>Shortest way by tramway, or null if there is none.</summary>
        public static List<TileCoord> FindTram(GameMap map, TileCoord from, TileCoord to) =>
            map.HasTram(from) && map.HasTram(to)
                ? Shortest(map, true, from, to, tile => map.HasFreeRoads
                    ? map.TramLinks(tile).Union(map.FreeRoadRoutes(tile, true).Select(route => route.To))
                    : map.TramLinks(tile))
                : null;

        /// <summary>
        /// Shortest way by road, including diagonal stretches, or null if there is none. It goes
        /// round road works, and through them only when there is no other way.
        /// </summary>
        public static List<TileCoord> FindRoad(GameMap map, TileCoord from, TileCoord to) =>
            map.roadWorks.Count == 0 ? Road(map, from, to, false)
            : Road(map, from, to, true) ?? Road(map, from, to, false);

        private static List<TileCoord> Road(GameMap map, TileCoord from, TileCoord to, bool avoidWorks) =>
            Shortest(map, false, from, to, tile => Ways(map, tile).Where(next =>
                !avoidWorks || next.Equals(to) || !map.HasRoadWorks(next)));

        /// <summary>The tiles a road vehicle may go on to from one, by ordinary road or over and under.</summary>
        private static IEnumerable<TileCoord> Ways(GameMap map, TileCoord tile)
        {
            foreach (var next in map.RoadLinks(tile))
            {
                if (map.MayDrive(tile, next)) yield return next;
            }
            if (!map.HasFreeRoads) yield break;
            // One-way signs at either end go by the direction the road there is taken.
            foreach (var route in map.FreeRoadRoutes(tile, false))
            {
                Track.Offset(Track.Opposite(route.Legs[0].In), out int x, out int y);
                Track.Offset(route.Legs[route.Legs.Count - 1].Out, out int endX, out int endY);
                if (map.MayDrive(tile, tile.Offset(x, y)) && map.MayDrive(route.To.Offset(-endX, -endY), route.To)) yield return route.To;
            }
        }

        /// <summary>
        /// What makes a step worse than its length, in tiles, weighted as OpenTTD's pathfinder is:
        /// turning, climbing, crossing a railway and driving through a stop on the way.
        /// </summary>
        private static float Penalty(GameMap map, TileCoord? before, TileCoord current, TileCoord next, TileCoord to)
        {
            float penalty = 0f;
            if (before.HasValue && (current.X - before.Value.X != next.X - current.X || current.Y - before.Value.Y != next.Y - current.Y))
                penalty += 0.5f;
            if (map.TileHeight(next) > map.TileHeight(current)) penalty += 2f;
            if (map.TrackAt(next) != TrackPieces.None) penalty += 3f;
            if (!next.Equals(to) && map.StopPenalty != null) penalty += map.StopPenalty(next);
            return penalty;
        }

        private static List<TileCoord> Shortest(GameMap map, bool tram, TileCoord from, TileCoord to, Func<TileCoord, IEnumerable<TileCoord>> links)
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
                    float total = distance[current] + StepLength(map, current, next, tram)
                        + Penalty(map, cameFrom.TryGetValue(current, out var before) ? before : (TileCoord?)null, current, next, to);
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
