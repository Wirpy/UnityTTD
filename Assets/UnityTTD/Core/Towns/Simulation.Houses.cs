using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// Which house stands on a tile, and so how many live there and what is accepted. It follows
    /// from the tile, how far out it is and how often it was rebuilt, so nothing is saved.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>A number that looks random but is always the same for a tile.</summary>
        public static int TileMix(int x, int y, int salt)
        {
            unchecked
            {
                uint n = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(salt * 83492791);
                n ^= n >> 13;
                n *= 1274126177;
                return (int)((n ^ (n >> 16)) & 0x7fffffff);
            }
        }

        /// <summary>What is on a house tile. Taller buildings stand near the middle of a town, cottages further out.</summary>
        public HouseType HouseOn(TileCoord tile)
        {
            var building = Map.BuildingAt(tile);
            switch (building?.Kind)
            {
                case BuildingKind.Church: return HouseType.Church;
                case BuildingKind.Theatre: return HouseType.Theatre;
                case BuildingKind.Hotel: return HouseType.Hotel;
                case BuildingKind.Stadium: return HouseType.Stadium;
                case BuildingKind.Mall: return HouseType.Mall;
            }

            int rebuilt = building?.Rebuilt ?? 0;
            int away = TilesFromCentre(tile);

            // What replaces an old house is built like those nearer the middle.
            if (rebuilt > 0) away = Math.Max(0, away - 1);
            int pick = TileMix(tile.X, tile.Y, 1 + rebuilt * 10);
            var kinds = away <= 1
                ? (pick % 4 == 0 ? HouseType.Tall : HouseType.Middle)
                : away == 2 && pick % 2 == 0 ? HouseType.Middle : HouseType.Small;
            return OfItsTime(kinds, Map.HouseYear(tile), TileMix(tile.X, tile.Y, 2 + rebuilt * 10));
        }

        /// <summary>
        /// One of these kinds as built in a year. A year of 0, as in saves from before houses had
        /// one, allows them all. Where none of them was built yet, a lower building stands.
        /// </summary>
        private static HouseType OfItsTime(HouseType[] kinds, int year, int pick)
        {
            if (year == 0) return kinds[pick % kinds.Length];
            int count = 0;
            foreach (var kind in kinds)
            {
                if (kind.BuiltIn(year)) count++;
            }
            if (count == 0) return OfItsTime(kinds == HouseType.Tall ? HouseType.Middle : HouseType.Small, year, pick);
            int left = pick % count;
            foreach (var kind in kinds)
            {
                if (kind.BuiltIn(year) && left-- == 0) return kind;
            }
            return kinds[0];
        }

        /// <summary>How much of what a station needs one house tile accepts, in eighths, or -1 if houses are all alike for this cargo.</summary>
        private int HouseAccepts(TileCoord tile, string cargoId)
        {
            if (Settings.climate != "temperate") return -1;
            if (cargoId == "goods") return HouseOn(tile).AcceptsGoods;
            if (cargoId == "mail") return HouseOn(tile).AcceptsMail;
            return -1;
        }
    }
}
