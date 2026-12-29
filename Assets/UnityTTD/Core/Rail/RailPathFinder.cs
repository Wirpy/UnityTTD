using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    internal static class RailPathFinder
    {
        /// <summary>
        /// The shortest way on from a leg to the first one that counts as arriving, without that
        /// first leg. Null if there is none.
        /// </summary>
        public static List<RailLeg> Find(RailLeg start, Func<RailLeg, IEnumerable<RailLeg>> following, Func<RailLeg, bool> arrived)
        {
            var cameFrom = new Dictionary<(TileCoord, Side, Side, Span, FreeTrack), RailLeg>();
            var open = new Queue<RailLeg>();
            var startKey = (start.Tile, start.In, start.Out, start.Span, start.Free);
            open.Enqueue(start);

            while (open.Count > 0)
            {
                var current = open.Dequeue();
                foreach (var next in following(current))
                {
                    var key = (next.Tile, next.In, next.Out, next.Span, next.Free);
                    if (key.Equals(startKey) || cameFrom.ContainsKey(key)) continue;
                    cameFrom[key] = current;
                    if (!arrived(next))
                    {
                        open.Enqueue(next);
                        continue;
                    }

                    var route = new List<RailLeg>();
                    for (var leg = next; !(leg.Tile, leg.In, leg.Out, leg.Span, leg.Free).Equals(startKey); leg = cameFrom[(leg.Tile, leg.In, leg.Out, leg.Span, leg.Free)])
                    {
                        route.Add(leg);
                    }
                    route.Reverse();
                    return route;
                }
            }

            return null;
        }
    }
}
