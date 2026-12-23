using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Track, stations and trains. Neighbouring track tiles are always joined. There are no
    /// signals yet, so two trains may never use the same piece of track.
    /// </summary>
    public partial class Simulation
    {
        private readonly List<RailStation> railStations = new List<RailStation>();
        private readonly List<Train> trains = new List<Train>();

        public IReadOnlyList<RailStation> RailStations => railStations;
        public IReadOnlyList<Train> Trains => trains;

        public RailStation RailStationAt(TileCoord tile) => railStations.Find(s => s.Tile.Equals(tile));

        public CommandResult BuildRail(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (type != TileType.Grass && type != TileType.Trees) return CommandResult.Fail("You can only lay track on open ground.");
            var result = Pay(Settings.railCost + (type == TileType.Trees ? Settings.clearTreesCost : 0));
            if (result.Ok) Map[tile] = TileType.Rail;
            return result;
        }

        /// <summary>Removes the station on a tile, or the track if there is no station.</summary>
        public CommandResult RemoveRail(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Rail) return CommandResult.Fail("There is no track there.");
            if (trains.Exists(t => t.Uses(tile))) return CommandResult.Fail("A train uses that track.");
            var result = Pay(Settings.removeRailCost);
            if (!result.Ok) return result;

            var station = RailStationAt(tile);
            if (station == null)
            {
                Map[tile] = TileType.Grass;
            }
            else
            {
                railStations.Remove(station);
                UpdateDemand();
            }
            return result;
        }

        public CommandResult BuildRailStation(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Rail) return CommandResult.Fail("A station has to be on track.");
            if (RailStationAt(tile) != null) return CommandResult.Fail("There is already a station there.");
            var result = Pay(Settings.stationCost);
            if (result.Ok)
            {
                railStations.Add(new RailStation(NearestTown(tile), tile));
                UpdateDemand();
            }
            return result;
        }

        public CommandResult BuyTrain(RailStation from, RailStation to)
        {
            if (from == null || to == null || from == to) return CommandResult.Fail("Pick two different stations.");
            var route = PathFinder.Find(Map, from.Tile, to.Tile, t => Map[t] == TileType.Rail);
            if (route == null) return CommandResult.Fail("No track connects those stations.");
            if (trains.Exists(t => t.SharesTrackWith(route))) return CommandResult.Fail("Another train uses that track. Signals are not built yet.");
            var result = Pay(Settings.trainCost);
            if (result.Ok) trains.Add(new Train(route, from, to, Settings.trainCapacity));
            return result;
        }

        /// <summary>Sells the most recently bought train. Its passengers are lost.</summary>
        public CommandResult SellTrain()
        {
            if (trains.Count == 0) return CommandResult.Fail("You have no trains.");
            trains.RemoveAt(trains.Count - 1);
            Company.Earn(Settings.trainSaleValue);
            return CommandResult.Success;
        }

        private void StepRail()
        {
            foreach (var station in railStations)
            {
                station.Generate(station.Demand * StepSeconds, Settings.maxWaitingPassengers);
            }

            foreach (var train in trains)
            {
                Company.Spend(Settings.trainRunningCostPerSecond * StepSeconds);
                Company.Earn(train.Tick(StepSeconds, Settings));
            }
        }
    }
}
