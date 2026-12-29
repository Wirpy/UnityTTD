using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A piece of track with its own height, apart from the ground: up on a bridge, down in a
    /// tunnel or on the ramp to one. Pieces that meet at the same height join, so such track can
    /// bend, climb and branch. The straight bridges and tunnels of <see cref="Span"/> are separate.
    /// </summary>
    public sealed class FreeTrack
    {
        public readonly TileCoord Tile;
        /// <summary>A single piece of track.</summary>
        public readonly TrackPieces Piece;
        /// <summary>The two sides it joins.</summary>
        public readonly Side A, B;
        /// <summary>The height in levels at each of those sides. They differ by one at most.</summary>
        public readonly int HeightA, HeightB;
        public RailType RailType { get; internal set; }
        public int Owner { get; internal set; }
        /// <summary>The signal on this piece, or null.</summary>
        public Signal? Signal { get; internal set; }

        internal FreeTrack(TileCoord tile, TrackPieces piece, int heightA, int heightB, RailType railType, int owner)
        {
            Tile = tile;
            Piece = piece;
            Track.Ends(piece, out A, out B);
            HeightA = heightA;
            HeightB = heightB;
            RailType = railType;
            Owner = owner;
        }

        public int Low => Math.Min(HeightA, HeightB);
        public int High => Math.Max(HeightA, HeightB);
        public bool Sloped => HeightA != HeightB;

        public bool Has(Side side) => side == A || side == B;

        /// <summary>The height at one of its two sides.</summary>
        public int HeightAt(Side side) => side == A ? HeightA : HeightB;

        public Side Other(Side side) => side == A ? B : A;

        internal TileLayer Layer => new TileLayer(Low, High + 1, false, Piece);
    }

    public partial class GameMap
    {
        private static readonly IReadOnlyList<FreeTrack> NoFreeTrack = new FreeTrack[0];
        private readonly SortedDictionary<TileCoord, List<FreeTrack>> freeTrack = new SortedDictionary<TileCoord, List<FreeTrack>>(TileOrder.ByRow);

        /// <summary>The raised and sunken track on a tile, often none.</summary>
        public IReadOnlyList<FreeTrack> FreeTrackAt(TileCoord c) => freeTrack.TryGetValue(c, out var list) ? list : NoFreeTrack;

        /// <summary>All raised and sunken track, row by row.</summary>
        public IEnumerable<FreeTrack> FreeTracks
        {
            get
            {
                foreach (var list in freeTrack.Values)
                {
                    foreach (var free in list) yield return free;
                }
            }
        }

        public bool HasFreeTrack => freeTrack.Count > 0;

        /// <summary>The piece of this shape and these heights on a tile, or null.</summary>
        public FreeTrack FreeTrackAt(TileCoord c, TrackPieces piece, int heightA, int heightB)
        {
            foreach (var free in FreeTrackAt(c))
            {
                if (free.Piece == piece && free.HeightA == heightA && free.HeightB == heightB) return free;
            }
            return null;
        }

        /// <summary>Whether it runs wholly below the ground, out of sight.</summary>
        public bool IsBuried(FreeTrack free) => free.High < TileHeight(free.Tile);

        /// <summary>Whether it runs wholly above the ground, so that things can be underneath.</summary>
        public bool IsRaised(FreeTrack free) => free.Low > HighestCorner(free.Tile);

        internal void AddFreeTrack(FreeTrack free)
        {
            if (!freeTrack.TryGetValue(free.Tile, out var list)) freeTrack.Add(free.Tile, list = new List<FreeTrack>());
            list.Add(free);
            changedTiles.Add(free.Tile);
        }

        internal void RemoveFreeTrack(FreeTrack free)
        {
            if (!freeTrack.TryGetValue(free.Tile, out var list)) return;
            list.Remove(free);
            if (list.Count == 0) freeTrack.Remove(free.Tile);
            changedTiles.Add(free.Tile);
        }
    }
}
