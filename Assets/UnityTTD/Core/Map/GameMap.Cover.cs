using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>What lies on open grass. It goes as soon as anything else takes the tile.</summary>
    public enum GroundCover : byte
    {
        None,
        Rough,
        Rocks,
        /// <summary>A farm field. There are four looks, this and the three after it.</summary>
        Field,
        FieldTwo,
        FieldThree,
        FieldFour,
        /// <summary>Bare rock, as on the tops of mountains. New kinds come last, for older saved games.</summary>
        Crag,
        Bog,
        Heath,
    }

    public partial class GameMap
    {
        private byte[] cover;
        /// <summary>Young trees, with the months each has left before it is grown.</summary>
        private readonly SortedDictionary<TileCoord, int> saplings = new SortedDictionary<TileCoord, int>(TileOrder.ByRow);

        /// <summary>The kind of tree planted on a tile, where one was chosen.</summary>
        private readonly SortedDictionary<TileCoord, int> species = new SortedDictionary<TileCoord, int>(TileOrder.ByRow);

        /// <summary>How many kinds of tree there are to choose from.</summary>
        public const int TreeSpecies = 19;

        /// <summary>The kind of tree chosen for a tile, or -1 for a mixed wood.</summary>
        public int SpeciesAt(TileCoord c) => species.TryGetValue(c, out var kind) ? kind : -1;

        internal void SetSpecies(TileCoord c, int kind)
        {
            if (kind >= 0 && kind < TreeSpecies) species[c] = kind;
            else species.Remove(c);
        }

        public GroundCover CoverAt(TileCoord c) => (GroundCover)cover[c.Y * Width + c.X];

        public bool IsField(TileCoord c) => CoverAt(c) >= GroundCover.Field && CoverAt(c) <= GroundCover.FieldFour;

        /// <summary>Only open grass takes a cover.</summary>
        internal void SetCover(TileCoord c, GroundCover what)
        {
            if (this[c] != TileType.Grass) return;
            cover[c.Y * Width + c.X] = (byte)what;
            changedTiles.Add(c);
        }

        /// <summary>Months until the trees on a tile are grown, 0 for grown ones.</summary>
        public int TreeMonthsToGrow(TileCoord c) => saplings.TryGetValue(c, out int months) ? months : 0;

        internal void SetSapling(TileCoord c, int months)
        {
            if (months > 0) saplings[c] = months;
            else saplings.Remove(c);
            (onlyWoodsChange ? changedWoods : changedTiles).Add(c);
        }

        internal List<TileCoord> Saplings => new List<TileCoord>(saplings.Keys);

        private void ForgetGround(TileCoord c, TileType now)
        {
            if (now != TileType.Grass) cover[c.Y * Width + c.X] = 0;
            if (now != TileType.Trees) saplings.Remove(c);
        }

        /// <summary>The height of the highest corner on the map.</summary>
        public int HighestPoint
        {
            get
            {
                int highest = 0;
                foreach (int height in heights) highest = System.Math.Max(highest, height);
                return highest;
            }
        }
    }
}
