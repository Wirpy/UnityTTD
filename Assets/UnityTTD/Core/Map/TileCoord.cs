using System;

namespace UnityTTD.Core
{
    public readonly struct TileCoord : IEquatable<TileCoord>
    {
        public readonly int X;
        public readonly int Y;

        public TileCoord(int x, int y)
        {
            X = x;
            Y = y;
        }

        public TileCoord Offset(int dx, int dy) => new TileCoord(X + dx, Y + dy);
        public int ManhattanDistance(TileCoord other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);
        public bool Equals(TileCoord other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is TileCoord other && Equals(other);
        // A number of its own for every tile of the largest map. Sets of millions of tiles are slow
        // when many tiles share one.
        public override int GetHashCode() => unchecked(Y << 16 ^ X);
        public override string ToString() => $"({X}, {Y})";
    }
}
