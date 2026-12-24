using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The order for anything kept by tile and saved. A plain dictionary lists its entries by the
    /// history of what was added and removed, which a loaded game does not share, and computers
    /// in a network game compare their saves.
    /// </summary>
    internal static class TileOrder
    {
        public static readonly IComparer<TileCoord> ByRow =
            Comparer<TileCoord>.Create((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
    }
}
