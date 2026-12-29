using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The stretch of one tunnel that lies in one tile: all that is needed to draw it, however
    /// the tunnel was built.
    /// </summary>
    public readonly struct TunnelPiece
    {
        public readonly TileCoord Tile;
        /// <summary>The sides of the tile it runs between.</summary>
        public readonly Side From, To;
        /// <summary>The height of its floor at each of those sides, in levels.</summary>
        public readonly float FromLevel, ToLevel;
        /// <summary>A road tunnel, or else a rail one.</summary>
        public readonly bool Road;
        /// <summary>The kind of rail in it. It means nothing in a road tunnel.</summary>
        public readonly RailType Rail;

        public TunnelPiece(TileCoord tile, Side from, Side to, float fromLevel, float toLevel, bool road, RailType rail)
        {
            Tile = tile;
            From = from;
            To = to;
            FromLevel = fromLevel;
            ToLevel = toLevel;
            Road = road;
            Rail = rail;
        }
    }

    public partial class GameMap
    {
        /// <summary>Adds the pieces of every tunnel that runs through a tile, ends included.</summary>
        public void TunnelPiecesAt(TileCoord c, List<TunnelPiece> into)
        {
            foreach (var span in spans)
            {
                if (!span.Tunnel) continue;
                // Spans run straight, so the tile is on one if it is no detour from end to end.
                if (span.A.ManhattanDistance(c) + c.ManhattanDistance(span.B) != span.Length) continue;
                var onwards = Track.Toward(span.A, span.B);
                into.Add(new TunnelPiece(c, Track.Opposite(onwards), onwards, span.Level, span.Level, span.Road,
                    span.Road ? RailType.Rail : RailTypeAt(span.A)));
            }
        }
    }
}
