using System;
using System.Collections.Generic;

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
    }
}
