using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// What towns put up. A new house takes a while to build. A growing town now and then pulls
    /// an old house down to build a grander one, and a town big enough gets a church, a theatre,
    /// a hotel, a stadium and a shopping mall.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>A town sees to each of its houses about this often, in OpenTTD's ticks.</summary>
        private const float TicksPerHouseVisit = 256f;
        /// <summary>Visits a building spends in each stage of its construction.</summary>
        private const int VisitsPerStage = 8;

        private float SecondsPerHouseVisit => TicksPerHouseVisit * (Settings.daySeconds / TicksPerDay);

        /// <summary>How long a building takes to go from one construction stage to the next.</summary>
        public float SecondsPerStage => VisitsPerStage * SecondsPerHouseVisit;

        private readonly struct Kind
        {
            public readonly BuildingKind Building;
            public readonly int Width, Depth;
            /// <summary>Out of a hundred new buildings.</summary>
            public readonly int Chance;
            public readonly int FromYear;
            /// <summary>The town needs this many buildings for its first, and each further one.</summary>
            public readonly int Houses, HousesForNext;
            /// <summary>How far from the centre it may stand.</summary>
            public readonly int Nearest, Furthest;

            public Kind(BuildingKind building, int width, int depth, int chance, int fromYear, int houses, int housesForNext, int nearest, int furthest)
            {
                Building = building;
                Width = width;
                Depth = depth;
                Chance = chance;
                FromYear = fromYear;
                Houses = houses;
                HousesForNext = housesForNext;
                Nearest = nearest;
                Furthest = furthest;
            }
        }

        // As in OpenTTD, a town has one church and one stadium at most. The hotel and the mall
        // come in the years theirs do.
        private static readonly Kind[] SpecialKinds =
        {
            new Kind(BuildingKind.Church, 1, 1, 8, 0, 12, 0, 1, 99),
            new Kind(BuildingKind.Stadium, 2, 2, 6, 0, 30, 0, 3, 99),
            new Kind(BuildingKind.Theatre, 1, 1, 4, 0, 20, 60, 0, 7),
            new Kind(BuildingKind.Hotel, 2, 1, 6, 1959, 25, 40, 0, 8),
            new Kind(BuildingKind.Mall, 2, 2, 5, 1983, 40, 80, 0, 99),
        };

        /// <summary>Puts a new building on this flat open tile, and maybe the ones beside it.</summary>
        private void RaiseBuilding(Town town, TileCoord tile, int rebuilt, bool atOnce = false)
        {
            var building = SpecialBuilding(town, tile);
            float age = atOnce || Editing ? Building.Finished : 0f;
            if (building != null) building.Age = age;
            else building = new Building(tile, BuildingKind.House, 1, 1, age);
            building.Rebuilt = rebuilt;

            Map.AddBuilding(building);
            foreach (var part in GameMap.TilesOf(building)) changedTiles.Add(part);
            ForgetIfPlain(building);
            town.Houses++;
            HousesChanged();
        }

        /// <summary>A finished house that replaced nothing has nothing more to remember.</summary>
        private void ForgetIfPlain(Building building)
        {
            if (building.Kind == BuildingKind.House && building.IsFinished && building.Rebuilt == 0) Map.ForgetBuilding(building);
        }

        /// <summary>A church or the like that the town is due and has room for here, or null.</summary>
        private Building SpecialBuilding(Town town, TileCoord tile)
        {
            int roll = growth.Next(100);
            foreach (var kind in SpecialKinds)
            {
                roll -= kind.Chance;
                if (roll >= 0) continue;

                int away = Math.Max(Math.Abs(tile.X - town.Centre.X), Math.Abs(tile.Y - town.Centre.Y));
                if (Calendar.Date.Year < kind.FromYear || away < kind.Nearest || away > kind.Furthest) return null;
                int present = CountBuildings(town, kind.Building);
                if (town.Houses < kind.Houses + present * kind.HousesForNext || present > 0 && kind.HousesForNext == 0) return null;

                // Any corner of it may be the tile the town picked.
                for (int dy = 0; dy < kind.Depth; dy++)
                {
                    for (int dx = 0; dx < kind.Width; dx++)
                    {
                        var building = new Building(tile.Offset(-dx, -dy), kind.Building, kind.Width, kind.Depth);
                        if (HasRoomFor(town, building, tile)) return building;
                    }
                }
                return null;
            }
            return null;
        }

        private bool HasRoomFor(Town town, Building building, TileCoord picked)
        {
            foreach (var part in GameMap.TilesOf(building))
            {
                if (!IsOpenGround(part) || !Map.IsFlat(part) || Map.TileHeight(part) != Map.TileHeight(picked)) return false;
                if (NearestTown(part) != town || OnGridStreet(town, part)) return false;
            }
            return true;
        }

        private int CountBuildings(Town town, BuildingKind kind)
        {
            int count = 0;
            foreach (int index in HousesOf(town))
            {
                // Counted at the corner, so that a large building counts once.
                var tile = new TileCoord(index % Map.Width, index / Map.Width);
                var building = Map.BuildingAt(tile);
                if (building != null && building.Kind == kind && building.Tile.Equals(tile)) count++;
            }
            return count;
        }

        /// <summary>Carries on with whatever is being built.</summary>
        private void StepBuildings()
        {
            List<Building> moved = null;
            foreach (var building in Map.Buildings)
            {
                if (building.IsFinished) continue;
                int before = building.Stage;
                building.Age += StepSeconds / SecondsPerStage;
                if (building.Stage != before) (moved ?? (moved = new List<Building>())).Add(building);
            }
            if (moved == null) return;

            bool finished = false;
            foreach (var building in moved)
            {
                foreach (var tile in GameMap.TilesOf(building)) changedTiles.Add(tile);
                if (!building.IsFinished) continue;
                foreach (var tile in GameMap.TilesOf(building)) Map.changedHouses.Add(tile.Y * Map.Width + tile.X);
                finished = true;
                ForgetIfPlain(building);
            }
            if (finished) HousesChanged();
        }

        /// <summary>
        /// Counts down to the next house a growing town replaces. As in OpenTTD, the more houses
        /// there are, the sooner one of them comes up.
        /// </summary>
        private void ConsiderRebuilding(Town town)
        {
            town.RebuildIn -= town.Houses * StepSeconds / SecondsPerHouseVisit;
            if (town.RebuildIn > 0f) return;
            town.RebuildIn += 192 + growth.Next(256);
            Rebuild(town);
        }

        /// <summary>Pulls down one of the town's small houses and, nearly always, builds afresh there.</summary>
        internal void Rebuild(Town town)
        {
            var houses = new List<TileCoord>();
            foreach (int index in HousesOf(town))
            {
                var tile = new TileCoord(index % Map.Width, index / Map.Width);
                if (!Map.IsFinishedHouse(tile)) continue;
                var building = Map.BuildingAt(tile);
                if (building == null || building.Kind == BuildingKind.House) houses.Add(tile);
            }
            if (houses.Count == 0) return;

            var site = houses[growth.Next(houses.Count)];
            int rebuilt = (Map.BuildingAt(site)?.Rebuilt ?? 0) + 1;
            Map[site] = TileType.Grass;
            town.Houses--;
            changedTiles.Add(site);
            if (growth.Next(20) > 0 && IsOpenGround(site) && Map.IsFlat(site)) RaiseBuilding(town, site, rebuilt);
            else HousesChanged();
        }
    }
}
