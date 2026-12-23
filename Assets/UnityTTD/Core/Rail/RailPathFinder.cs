using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    internal static class RailPathFinder
    {
        /// <summary>
        /// The shortest way from one platform to another, from the far end of the first to the far
        /// end of the second, or null if there is none.
        /// </summary>
        public static List<RailLeg> Find(GameMap map, RailStation from, RailStation to)
        {
            var cameFrom = new Dictionary<(TileCoord, Side, Side), RailLeg?>();
            var open = new Queue<RailLeg>();

            void Add(RailLeg leg, RailLeg? previous)
            {
                var key = (leg.Tile, leg.In, leg.Out);
                if (cameFrom.ContainsKey(key)) return;
                cameFrom[key] = previous;
                open.Enqueue(leg);
            }

            // A train can leave the first platform from either end.
            foreach (var end in new[] { from.Tile, from.End })
            {
                foreach (var side in Track.Sides)
                {
                    if (!from.Covers(Track.Next(end, side)) && Track.Touches(map.TrackAt(end), side))
                    {
                        Add(new RailLeg(end, Track.Opposite(side), side), null);
                    }
                }
            }

            while (open.Count > 0)
            {
                var current = open.Dequeue();
                var tile = Track.Next(current.Tile, current.Out);
                if (!map.Contains(tile)) continue;
                var entry = Track.Opposite(current.Out);

                foreach (var exit in Track.Exits(map.TrackAt(tile), entry))
                {
                    var next = new RailLeg(tile, entry, exit);
                    if (Track.IsRightAngle(current, next)) continue;
                    if (to.Covers(tile)) return Route(cameFrom, current, next, from, to);
                    Add(next, current);
                }
            }

            return null;
        }

        private static List<RailLeg> Route(Dictionary<(TileCoord, Side, Side), RailLeg?> cameFrom,
            RailLeg last, RailLeg arrival, RailStation from, RailStation to)
        {
            var route = new List<RailLeg>();
            for (RailLeg? leg = last; leg.HasValue; leg = cameFrom[(leg.Value.Tile, leg.Value.In, leg.Value.Out)])
            {
                route.Add(leg.Value);
            }

            // The rest of the first platform, behind the tile the train leaves by.
            var start = route[route.Count - 1];
            for (var tile = Track.Next(start.Tile, start.In); from.Covers(tile); tile = Track.Next(tile, start.In))
            {
                route.Add(new RailLeg(tile, start.In, start.Out));
            }
            route.Reverse();

            for (var tile = arrival.Tile; to.Covers(tile); tile = Track.Next(tile, arrival.Out))
            {
                route.Add(new RailLeg(tile, arrival.In, arrival.Out));
            }
            return route;
        }

        /// <summary>Every piece of track joined to the given ones, directly or through others.</summary>
        public static HashSet<(TileCoord, TrackPieces)> Network(GameMap map, IEnumerable<RailLeg> start)
        {
            var found = new HashSet<(TileCoord, TrackPieces)>();
            var open = new Queue<(TileCoord, TrackPieces)>();

            void Add(TileCoord tile, TrackPieces piece)
            {
                if (found.Add((tile, piece))) open.Enqueue((tile, piece));
            }

            foreach (var leg in start) Add(leg.Tile, leg.Piece);
            while (open.Count > 0)
            {
                var (tile, piece) = open.Dequeue();
                foreach (var other in Track.All)
                {
                    if ((map.TrackAt(tile) & other) != 0 && Track.Overlap(piece, other)) Add(tile, other);
                }

                Track.Ends(piece, out var a, out var b);
                foreach (var side in new[] { a, b })
                {
                    var next = Track.Next(tile, side);
                    if (!map.Contains(next)) continue;
                    foreach (var exit in Track.Exits(map.TrackAt(next), Track.Opposite(side)))
                    {
                        Add(next, Track.Joining(Track.Opposite(side), exit));
                    }
                }
            }
            return found;
        }
    }
}
