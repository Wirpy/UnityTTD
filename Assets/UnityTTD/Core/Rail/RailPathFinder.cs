using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    internal static class RailPathFinder
    {
        /// <summary>A straight leg's length, the unit of the costs.</summary>
        public const int StraightLeg = 10;

        /// <summary>
        /// The cheapest way on from a leg to one that counts as arriving, without that first leg.
        /// Null if there is none. A step costs what <paramref name="cost"/> says, going by the leg
        /// before and the leg taken; without it every leg costs the same.
        /// </summary>
        public static List<RailLeg> Find(RailLeg start, Func<RailLeg, IEnumerable<RailLeg>> following, Func<RailLeg, bool> arrived,
            Func<RailLeg, RailLeg, int> cost = null)
        {
            var cameFrom = new Dictionary<(TileCoord, Side, Side, Span, FreeTrack), RailLeg>();
            var best = new Dictionary<(TileCoord, Side, Side, Span, FreeTrack), int>();
            // By cost, then by the order found, so that every computer picks the same way.
            var open = new SortedDictionary<(int, int), RailLeg>();
            var startKey = (start.Tile, start.In, start.Out, start.Span, start.Free);
            int found = 0;
            open.Add((0, found++), start);
            best[startKey] = 0;

            while (open.Count > 0)
            {
                KeyValuePair<(int, int), RailLeg> first;
                using (var all = open.GetEnumerator())
                {
                    all.MoveNext();
                    first = all.Current;
                }
                open.Remove(first.Key);
                var current = first.Value;
                var currentKey = (current.Tile, current.In, current.Out, current.Span, current.Free);
                int spent = first.Key.Item1;
                if (best[currentKey] < spent) continue;

                if (!currentKey.Equals(startKey) && arrived(current))
                {
                    var route = new List<RailLeg>();
                    for (var leg = current; !(leg.Tile, leg.In, leg.Out, leg.Span, leg.Free).Equals(startKey); leg = cameFrom[(leg.Tile, leg.In, leg.Out, leg.Span, leg.Free)])
                    {
                        route.Add(leg);
                    }
                    route.Reverse();
                    return route;
                }

                foreach (var next in following(current))
                {
                    var key = (next.Tile, next.In, next.Out, next.Span, next.Free);
                    int total = spent + (cost?.Invoke(current, next) ?? StraightLeg);
                    if (best.TryGetValue(key, out int known) && known <= total) continue;
                    best[key] = total;
                    cameFrom[key] = current;
                    open.Add((total, found++), next);
                }
            }

            return null;
        }
    }
}
