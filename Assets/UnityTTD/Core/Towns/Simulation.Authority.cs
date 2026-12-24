using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>How town councils judge the company, and what they refuse when they think badly of it.</summary>
    public partial class Simulation
    {
        /// <summary>A council has a say over what is closer than this to its town centre.</summary>
        private const int AuthorityReach = 20;
        private const int StationRefusedAt = -200;
        private const int Permissive = 3;

        private bool CouncilsObject => Settings.townCouncilTolerance < Permissive;

        /// <summary>The nearest town, if the tile is close enough for its council to care.</summary>
        private Town AuthorityAt(TileCoord tile)
        {
            var town = NearestTown(tile);
            return town.Centre.ManhattanDistance(tile) < AuthorityReach ? town : null;
        }

        private static CommandResult Refused(Town town) =>
            CommandResult.Fail($"{town.Name}'s council will not allow that. It rates you {town.RatingName.ToLowerInvariant()}.");

        private CommandResult AllowsNewStation(TileCoord tile)
        {
            var town = AuthorityAt(tile);
            return town == null || !CouncilsObject || town.Rating > StationRefusedAt ? CommandResult.Success : Refused(town);
        }

        /// <summary>Felling trees near a town upsets its council.</summary>
        private void TreesCleared(TileCoord tile) => AuthorityAt(tile)?.ChangeRating(-35, Town.LowestRating);

        private int RatingNeededForRoad =>
            Settings.townCouncilTolerance <= 0 ? 16 : Settings.townCouncilTolerance == 1 ? 64 : 112;

        /// <summary>Pulls down a house, if its town's council thinks well enough of the company.</summary>
        public CommandResult DemolishHouse(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.House) return CommandResult.Fail("There is no house there.");
            var town = NearestTown(tile);
            if (CouncilsObject && town.Rating < Settings.houseRemovalRating) return Refused(town);
            var result = Pay(Settings.clearHouseCost);
            if (!result.Ok) return result;
            Map[tile] = TileType.Grass;
            town.Houses--;
            town.ChangeRating(-Settings.houseRemovalRating, Town.LowestRating);
            UpdateHousesInReach();
            return result;
        }

        /// <summary>Each month a council warms to busy stations and cools on neglected ones.</summary>
        private void UpdateTownRating(Town town)
        {
            town.ChangeRating(5, 200);
            foreach (var active in StationsNear(town))
            {
                town.ChangeRating(active ? 12 : -15, active ? Town.HighestRating : Town.LowestRating);
            }
        }

        /// <summary>
        /// For each station that belongs to a town, whether a vehicle has loaded or unloaded there lately.
        /// </summary>
        private IEnumerable<bool> StationsNear(Town town)
        {
            foreach (var station in Stations)
            {
                if (station.Town == town && AuthorityAt(station.Tile) == town) {
                    // A train station counts as used when only cargo trains call there, too.
                    yield return station.UsedWithin(ActivePeriods * Settings.periodSeconds)
                        || railStations.Exists(r => r.SameStationAs(station) && r.Cargo.UsedWithin(ActivePeriods));
                }
            }
            foreach (var stop in truckStops)
            {
                if (AuthorityAt(stop.Tile) == town) yield return stop.Cargo.UsedWithin(ActivePeriods);
            }
        }
    }
}
