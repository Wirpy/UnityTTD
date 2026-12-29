using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Buildings: what a house tile is part of, when that says more than "a house".</summary>
    public partial class GameMap
    {
        /// <summary>Every tile of a building leads to the same one.</summary>
        private readonly Building[] buildings;

        private readonly SortedSet<int> buildingCorners = new SortedSet<int>();

        /// <summary>The year each house tile was built, by tile index. Tiles without one are left out.</summary>
        private readonly SortedDictionary<int, int> houseYears = new SortedDictionary<int, int>();

        /// <summary>The year houses put up now are built in, which the game sets. 0 none yet.</summary>
        internal int BuildYear;

        /// <summary>The year the house on a tile was built, or 0 if nobody knows.</summary>
        public int HouseYear(TileCoord c) => houseYears.TryGetValue(c.Y * Width + c.X, out int year) ? year : 0;

        /// <summary>The building on a tile, or null for an ordinary finished house or no house at all.</summary>
        public Building BuildingAt(TileCoord c) => buildings[c.Y * Width + c.X];

        /// <summary>Each building once, row by row from south to north.</summary>
        public IEnumerable<Building> Buildings
        {
            get
            {
                foreach (int i in buildingCorners) yield return buildings[i];
            }
        }

        /// <summary>Whether there is a house or larger building here that people have moved into.</summary>
        public bool IsFinishedHouse(TileCoord c) => this[c] == TileType.House && (BuildingAt(c)?.IsFinished ?? true);

        internal static IEnumerable<TileCoord> TilesOf(Building building)
        {
            for (int y = 0; y < building.Depth; y++)
            {
                for (int x = 0; x < building.Width; x++) yield return building.Tile.Offset(x, y);
            }
        }

        /// <summary>Puts a building on its tiles, which become house tiles.</summary>
        internal void AddBuilding(Building building)
        {
            buildingCorners.Add(building.Tile.Y * Width + building.Tile.X);
            foreach (var tile in TilesOf(building))
            {
                this[tile] = TileType.House;
                buildings[tile.Y * Width + tile.X] = building;
                changedHouses.Add(tile.Y * Width + tile.X);
            }
        }

        /// <summary>Forgets what makes a building more than an ordinary house, leaving its tiles.</summary>
        internal void ForgetBuilding(Building building)
        {
            buildingCorners.Remove(building.Tile.Y * Width + building.Tile.X);
            foreach (var tile in TilesOf(building))
            {
                buildings[tile.Y * Width + tile.X] = null;
                changedHouses.Add(tile.Y * Width + tile.X);
            }
        }

        /// <summary>A large building comes down whole: its other tiles are left bare.</summary>
        private void PullDown(TileCoord c)
        {
            var building = BuildingAt(c);
            if (building == null) return;
            ForgetBuilding(building);
            foreach (var tile in TilesOf(building))
            {
                if (!tile.Equals(c)) this[tile] = TileType.Grass;
            }
        }
    }
}
