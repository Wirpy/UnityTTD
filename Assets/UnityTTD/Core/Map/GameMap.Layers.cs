using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Tramway and canals: things that lie on a tile beside its type.</summary>
    public partial class GameMap
    {
        private bool[] tram;
        private bool[] canal;
        /// <summary>Who laid the tramway on each tile, plus one.</summary>
        private byte[] tramOwner;

        /// <summary>The company that laid the tramway on a tile, or Simulation.Nobody.</summary>
        public int TramOwnerAt(TileCoord c) => tramOwner[c.Y * Size + c.X] - 1;

        internal void SetTramOwner(TileCoord c, int company) => tramOwner[c.Y * Size + c.X] = (byte)(company + 1);

        /// <summary>Tram rails, on a road or on their own.</summary>
        public bool HasTram(TileCoord c) => Contains(c) && tram[c.Y * Size + c.X];

        internal void SetTram(TileCoord c, bool there)
        {
            tram[c.Y * Size + c.X] = there;
            changedTiles.Add(c);
        }

        /// <summary>Water that was dug by the company, and can be filled in again.</summary>
        public bool IsCanal(TileCoord c) => Contains(c) && canal[c.Y * Size + c.X];

        internal void SetCanal(TileCoord c, bool there)
        {
            canal[c.Y * Size + c.X] = there;
            changedTiles.Add(c);
        }

        /// <summary>
        /// The tiles trams can run to from this one: the four beside it that have tram rails. The
        /// other arguments ask "what if": one more tile of rails, or one fewer.
        /// </summary>
        public IEnumerable<TileCoord> TramLinks(TileCoord c, TileCoord? added = null, TileCoord? removed = null)
        {
            foreach (var next in Neighbours(c))
            {
                if (!next.Equals(removed) && (HasTram(next) || next.Equals(added))) yield return next;
            }
        }

        /// <summary>No bend or junction in the tram rails here.</summary>
        public bool IsStraightTram(TileCoord c, TileCoord? added = null, TileCoord? removed = null)
        {
            var links = new List<TileCoord>(TramLinks(c, added, removed));
            if (links.Count < 2) return true;
            return links.Count == 2 && links[0].X + links[1].X == 2 * c.X && links[0].Y + links[1].Y == 2 * c.Y;
        }
    }
}
