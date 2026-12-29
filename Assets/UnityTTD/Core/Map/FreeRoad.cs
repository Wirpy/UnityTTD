using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A piece of road with its own height, apart from the ground: the road counterpart of
    /// <see cref="FreeTrack"/>. Level pieces at the same height on a tile make one junction. It
    /// takes no stops, depots, waypoints or one-way signs; vehicles drive from the ordinary road
    /// at one end to the ordinary road at another.
    /// </summary>
    public sealed class FreeRoad
    {
        public readonly TileCoord Tile;
        public readonly TrackPieces Piece;
        /// <summary>The two sides it joins.</summary>
        public readonly Side A, B;
        /// <summary>The height in levels at each of those sides. They differ by one at most.</summary>
        public readonly int HeightA, HeightB;
        public int Owner { get; internal set; }
        /// <summary>Whether tramway is laid on it, and by whom.</summary>
        public bool Tram { get; internal set; }
        public int TramOwner { get; internal set; }

        internal FreeRoad(TileCoord tile, TrackPieces piece, int heightA, int heightB, int owner)
        {
            Tile = tile;
            Piece = piece;
            Track.Ends(piece, out A, out B);
            HeightA = heightA;
            HeightB = heightB;
            Owner = owner;
            TramOwner = Simulation.Nobody;
        }

        public int Low => Math.Min(HeightA, HeightB);
        public int High => Math.Max(HeightA, HeightB);
        public bool Sloped => HeightA != HeightB;
        public bool Has(Side side) => side == A || side == B;
        public int HeightAt(Side side) => side == A ? HeightA : HeightB;
        public Side Other(Side side) => side == A ? B : A;

        internal TileLayer Layer => new TileLayer(Low, High + 1, true, TrackPieces.None);
    }

    /// <summary>The way across one tile of raised or sunken road, from one side to another.</summary>
    public readonly struct RoadLeg
    {
        public readonly TileCoord Tile;
        public readonly Side In, Out;
        public readonly int HeightIn, HeightOut;

        public RoadLeg(TileCoord tile, Side entry, Side exit, int heightIn, int heightOut)
        {
            Tile = tile;
            In = entry;
            Out = exit;
            HeightIn = heightIn;
            HeightOut = heightOut;
        }

        /// <summary>
        /// Where a share <paramref name="t"/> of the way across is: a curve from side to side by
        /// way of the middle, which is straight if the sides face.
        /// </summary>
        public void Point(float t, out float x, out float y, out float level, out float dx, out float dy)
        {
            Track.Offset(In, out int inX, out int inY);
            Track.Offset(Out, out int outX, out int outY);
            float a = (1f - t) * (1f - t), b = t * t;
            x = Tile.X + 0.5f * (a * inX + b * outX);
            y = Tile.Y + 0.5f * (a * inY + b * outY);
            level = HeightIn + (HeightOut - HeightIn) * t;
            dx = t * outX - (1f - t) * inX;
            dy = t * outY - (1f - t) * inY;
        }
    }

    /// <summary>
    /// The way from one tile of ordinary road to another over raised or sunken road. Distance
    /// along it is in tiles: half of the first tile, a tile for each piece, half of the last.
    /// </summary>
    public sealed class FreeRoadRoute
    {
        public readonly TileCoord From, To;
        public readonly IReadOnlyList<RoadLeg> Legs;

        internal FreeRoadRoute(TileCoord from, TileCoord to, List<RoadLeg> legs)
        {
            From = from;
            To = to;
            Legs = legs;
        }

        public float Length => Legs.Count + 1;

        /// <summary>The tiles passed, both ends included: 0 is <see cref="From"/>.</summary>
        public TileCoord Node(int index) => index <= 0 ? From : index > Legs.Count ? To : Legs[index - 1].Tile;

        /// <summary>The piece this far along, or -1 while on the ordinary road at either end.</summary>
        public int LegAt(float distance)
        {
            int leg = (int)Math.Floor(distance - 0.5f);
            return leg >= 0 && leg < Legs.Count ? leg : -1;
        }

        /// <summary>Where a distance along it is: tile coordinates, height in levels, and the heading.</summary>
        public void Point(GameMap map, float distance, out float x, out float y, out float level, out float dx, out float dy)
        {
            int index = LegAt(distance);
            if (index < 0)
            {
                bool start = distance < Length / 2f;
                var tile = start ? From : To;
                var side = start ? Legs[0].In : Legs[Legs.Count - 1].Out;
                // The side of the end tile that faces the road above or below.
                var outwards = Track.Opposite(side);
                Track.Offset(outwards, out int ox, out int oy);
                float fromMiddle = start ? distance : Length - distance;
                x = tile.X + ox * fromMiddle;
                y = tile.Y + oy * fromMiddle;
                level = map.SurfaceHeight(x + 0.5f, y + 0.5f);
                dx = start ? ox : -ox;
                dy = start ? oy : -oy;
                return;
            }
            Legs[index].Point(Math.Max(0f, Math.Min(1f, distance - 0.5f - index)), out x, out y, out level, out dx, out dy);
        }
    }

    public partial class GameMap
    {
        private static readonly IReadOnlyList<FreeRoad> NoFreeRoad = new FreeRoad[0];
        private static readonly IReadOnlyList<TileCoord> NoLinks = new TileCoord[0];
        private readonly SortedDictionary<TileCoord, List<FreeRoad>> freeRoad = new SortedDictionary<TileCoord, List<FreeRoad>>(TileOrder.ByRow);
        /// <summary>Ways found before. It is only a memory of the map, cleared when that changes.</summary>
        private readonly Dictionary<(TileCoord, bool), List<FreeRoadRoute>> roadRoutes = new Dictionary<(TileCoord, bool), List<FreeRoadRoute>>();

        /// <summary>The raised and sunken road on a tile, often none.</summary>
        public IReadOnlyList<FreeRoad> FreeRoadAt(TileCoord c) => freeRoad.TryGetValue(c, out var list) ? list : NoFreeRoad;

        /// <summary>All raised and sunken road, row by row.</summary>
        public IEnumerable<FreeRoad> FreeRoads
        {
            get
            {
                foreach (var list in freeRoad.Values)
                {
                    foreach (var free in list) yield return free;
                }
            }
        }

        public bool HasFreeRoads => freeRoad.Count > 0;

        public FreeRoad FreeRoadAt(TileCoord c, TrackPieces piece, int heightA, int heightB)
        {
            foreach (var free in FreeRoadAt(c))
            {
                if (free.Piece == piece && free.HeightA == heightA && free.HeightB == heightB) return free;
            }
            return null;
        }

        public bool IsBuried(FreeRoad free) => free.High < TileHeight(free.Tile);

        public bool IsRaised(FreeRoad free) => free.Low > HighestCorner(free.Tile);

        internal void AddFreeRoad(FreeRoad free)
        {
            if (!freeRoad.TryGetValue(free.Tile, out var list)) freeRoad.Add(free.Tile, list = new List<FreeRoad>());
            list.Add(free);
            FreeRoadChanged(free.Tile);
        }

        internal void RemoveFreeRoad(FreeRoad free)
        {
            if (!freeRoad.TryGetValue(free.Tile, out var list)) return;
            list.Remove(free);
            if (list.Count == 0) freeRoad.Remove(free.Tile);
            FreeRoadChanged(free.Tile);
        }

        internal void FreeRoadChanged(TileCoord tile)
        {
            roadRoutes.Clear();
            changedTiles.Add(tile);
            // The road at its foot grows or loses an arm.
            foreach (var next in Neighbours(tile)) changedTiles.Add(next);
        }

        /// <summary>Twice the height of the ground where a side of a tile is crossed, so that it is whole.</summary>
        internal int EdgeHeight2(TileCoord tile, Side side)
        {
            if (HasFoundation(tile)) return 2 * HighestCorner(tile);
            int x = tile.X, y = tile.Y;
            switch (side)
            {
                case Side.East: return CornerHeight(x + 1, y) + CornerHeight(x + 1, y + 1);
                case Side.North: return CornerHeight(x, y + 1) + CornerHeight(x + 1, y + 1);
                case Side.West: return CornerHeight(x, y) + CornerHeight(x, y + 1);
                default: return CornerHeight(x, y) + CornerHeight(x + 1, y);
            }
        }

        /// <summary>Whether raised or sunken road can be reached from, or lead to, this tile.</summary>
        private bool IsRoadFoot(TileCoord c) => Contains(c) && this[c] == TileType.Road && SpanAt(c) == null && !IsBay(c);

        /// <summary>The sides of a road tile from which raised or sunken road leads off.</summary>
        public IEnumerable<Side> FreeRoadSides(TileCoord c)
        {
            if (!HasFreeRoads || !IsRoadFoot(c)) yield break;
            foreach (var side in Track.Sides)
            {
                var next = Track.Next(c, side);
                var facing = Track.Opposite(side);
                int twice = EdgeHeight2(c, side);
                foreach (var free in FreeRoadAt(next))
                {
                    if (!free.Has(facing) || 2 * free.HeightAt(facing) != twice) continue;
                    yield return side;
                    break;
                }
            }
        }

        /// <summary>
        /// The ways from a road tile over raised and sunken road, the shortest to each tile they
        /// lead to. With <paramref name="tram"/>, only over tramway.
        /// </summary>
        public IReadOnlyList<FreeRoadRoute> FreeRoadRoutes(TileCoord from, bool tram)
        {
            if (!HasFreeRoads) return Array.Empty<FreeRoadRoute>();
            if (roadRoutes.TryGetValue((from, tram), out var found)) return found;
            roadRoutes[(from, tram)] = found = new List<FreeRoadRoute>();
            if (!IsRoadFoot(from) || tram && !HasTram(from)) return found;

            var reached = new HashSet<TileCoord> { from };
            // A way in: a tile, the side entered by, and the height there.
            var cameFrom = new Dictionary<(TileCoord, Side, int), RoadLeg>();
            var open = new Queue<(TileCoord tile, Side side, int height)>();
            var first = new HashSet<(TileCoord, Side, int)>();
            foreach (var side in FreeRoadSides(from))
            {
                var key = (Track.Next(from, side), Track.Opposite(side), EdgeHeight2(from, side) / 2);
                first.Add(key);
                open.Enqueue(key);
            }

            while (open.Count > 0)
            {
                var at = open.Dequeue();
                foreach (var (exit, height) in RoadExits(at.tile, at.side, at.height, tram))
                {
                    var leg = new RoadLeg(at.tile, at.side, exit, at.height, height);
                    var next = Track.Next(at.tile, exit);
                    if (!Contains(next)) continue;
                    var entry = Track.Opposite(exit);
                    if (IsRoadFoot(next) && EdgeHeight2(next, entry) == 2 * height && (!tram || HasTram(next)) && reached.Add(next))
                    {
                        var legs = new List<RoadLeg> { leg };
                        for (var key = at; !first.Contains(key);)
                        {
                            var before = cameFrom[key];
                            legs.Add(before);
                            key = (before.Tile, before.In, before.HeightIn);
                        }
                        legs.Reverse();
                        found.Add(new FreeRoadRoute(from, next, legs));
                    }
                    var onward = (next, entry, height);
                    if (FreeRoadAt(next).Count == 0 || first.Contains(onward) || cameFrom.ContainsKey(onward)) continue;
                    cameFrom[onward] = leg;
                    open.Enqueue(onward);
                }
            }
            return found;
        }

        /// <summary>The sides a vehicle may leave a tile by, having come in by one, and the height there.</summary>
        private IEnumerable<(Side, int)> RoadExits(TileCoord tile, Side entry, int height, bool tram)
        {
            bool level = false;
            var pieces = FreeRoadAt(tile);
            foreach (var free in pieces)
            {
                if (!free.Has(entry) || free.HeightAt(entry) != height || tram && !free.Tram) continue;
                if (free.Sloped) yield return (free.Other(entry), free.HeightAt(free.Other(entry)));
                else level = true;
            }
            if (!level) yield break;
            foreach (var side in Track.Sides)
            {
                if (side == entry) continue;
                foreach (var free in pieces)
                {
                    if (free.Sloped || free.Low != height || !free.Has(side) || tram && !free.Tram) continue;
                    yield return (side, height);
                    break;
                }
            }
        }

        /// <summary>
        /// The way over raised or sunken road that a vehicle takes from one tile of its path to the
        /// next, or null if the two are joined by ordinary road, a bridge or a tunnel.
        /// </summary>
        public FreeRoadRoute FreeRoadBetween(TileCoord a, TileCoord b, bool tram)
        {
            if (!HasFreeRoads) return null;
            var routes = FreeRoadRoutes(a, tram);
            for (int i = 0; i < routes.Count; i++)
            {
                if (!routes[i].To.Equals(b)) continue;
                foreach (var next in tram ? TramLinks(a) : RoadLinks(a))
                {
                    if (next.Equals(b)) return null;
                }
                return routes[i];
            }
            return null;
        }
    }
}
