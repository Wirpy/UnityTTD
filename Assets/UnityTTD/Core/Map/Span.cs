using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A bridge or a tunnel: two end tiles in a straight line, joined over or under whatever lies
    /// between. Vehicles go from one end to the other without touching the tiles between.
    /// </summary>
    public sealed class Span
    {
        public readonly TileCoord A;
        public readonly TileCoord B;
        public readonly bool Tunnel;
        /// <summary>A road span, or else a rail one.</summary>
        public readonly bool Road;
        /// <summary>An aqueduct, which carries water and neither road nor rail.</summary>
        public readonly bool Water;
        /// <summary>The height of the bridge deck or the tunnel floor.</summary>
        public readonly int Level;
        /// <summary>What kind of bridge it is. It means nothing for a tunnel.</summary>
        public BridgeKind Bridge { get; internal set; }

        /// <summary>The fastest anything may cross, in tiles a second.</summary>
        public float SpeedLimit => Tunnel ? float.MaxValue : BridgeType.Of(Bridge).TilesPerSecond;

        internal Span(TileCoord a, TileCoord b, bool tunnel, bool road, int level, BridgeKind bridge = BridgeKind.Wooden, bool water = false)
        {
            Water = water;
            Bridge = bridge;
            A = a;
            B = b;
            Tunnel = tunnel;
            Road = road;
            Level = level;
        }

        /// <summary>Tiles from one end to the other.</summary>
        public int Length => A.ManhattanDistance(B);

        public TileCoord Other(TileCoord end) => end.Equals(A) ? B : A;

        /// <summary>The side of an end tile that faces along the span.</summary>
        public Side Inward(TileCoord end) => Track.Toward(end, Other(end));

        /// <summary>The end reached by going this way along the span.</summary>
        public TileCoord FarEnd(Side going) => going == Track.Toward(A, B) ? B : A;

        /// <summary>The tiles between the two ends.</summary>
        public IEnumerable<TileCoord> Between()
        {
            var side = Track.Toward(A, B);
            for (var tile = Track.Next(A, side); !tile.Equals(B); tile = Track.Next(tile, side)) yield return tile;
        }

        internal TrackPieces Piece => A.Y == B.Y ? TrackPieces.WestEast : TrackPieces.SouthNorth;

        internal TileLayer Layer => new TileLayer(Level, Level + 1, Road, Road || Water ? TrackPieces.None : Piece);
    }

    public partial class GameMap
    {
        private readonly List<Span> spans = new List<Span>();
        private readonly Dictionary<TileCoord, Span> ends = new Dictionary<TileCoord, Span>();

        public IReadOnlyList<Span> Spans => spans;

        /// <summary>The bridge or tunnel that starts or ends on this tile, or null.</summary>
        public Span SpanAt(TileCoord c) => ends.TryGetValue(c, out var span) ? span : null;

        /// <summary>Whether a bridge passes over this tile.</summary>
        public bool UnderBridge(TileCoord c)
        {
            foreach (var free in FreeRoadAt(c))
            {
                if (IsRaised(free)) return true;
            }
            foreach (var free in FreeTrackAt(c))
            {
                if (IsRaised(free)) return true;
            }
            foreach (var span in spans)
            {
                if (span.Tunnel) continue;
                foreach (var tile in span.Between())
                {
                    if (tile.Equals(c)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Whether whatever passes over a tile is high enough for a station: only ordinary bridges,
        /// each at least this many levels above the surface.
        /// </summary>
        public bool RoomUnderBridges(TileCoord c, int surface, int levels)
        {
            foreach (var free in FreeRoadAt(c))
            {
                if (IsRaised(free)) return false;
            }
            foreach (var free in FreeTrackAt(c))
            {
                if (IsRaised(free)) return false;
            }
            foreach (var span in spans)
            {
                if (span.Tunnel || span.Level - surface >= levels) continue;
                foreach (var tile in span.Between())
                {
                    if (tile.Equals(c)) return false;
                }
            }
            return true;
        }

        internal void AddSpan(Span span)
        {
            roadRoutes.Clear();
            spans.Add(span);
            ends.Add(span.A, span);
            ends.Add(span.B, span);
            foreach (var tile in span.Between())
            {
                TryAddLayer(tile, span.Layer);
                changedTiles.Add(tile);
            }
        }

        internal void RemoveSpan(Span span)
        {
            roadRoutes.Clear();
            spans.Remove(span);
            ends.Remove(span.A);
            ends.Remove(span.B);
            foreach (var tile in span.Between())
            {
                RemoveLayer(tile, span.Layer);
                changedTiles.Add(tile);
            }
        }
    }
}
