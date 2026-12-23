using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Industries, truck stops and trucks.</summary>
    public partial class Simulation
    {
        public CargoNetwork Cargo { get; private set; }
        public IReadOnlyList<TruckStop> TruckStops => truckStops;
        public IReadOnlyList<Truck> Trucks => trucks;

        private readonly List<TruckStop> truckStops = new List<TruckStop>();
        private readonly List<Truck> trucks = new List<Truck>();

        public TruckStop TruckStopAt(TileCoord tile) => truckStops.Find(s => s.Tile.Equals(tile));

        public CommandResult BuildTruckStop(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Road) return CommandResult.Fail("A truck stop has to be on a road.");
            if (StopAt(tile) != null || TruckStopAt(tile) != null) return CommandResult.Fail("There is already a stop there.");
            if (!IsStraightRoad(tile)) return CommandResult.Fail("A stop cannot go on a corner or junction.");
            if (!CargoInReach(tile)) return CommandResult.Fail("No industry or big enough group of houses is close enough.");
            var result = Pay(Settings.truckStopCost);
            if (result.Ok) truckStops.Add(new TruckStop(Cargo.AddStation(tile, Settings.stopCatchmentTiles)));
            return result;
        }

        /// <summary>Buys a truck that carries whatever the first stop can supply and the second can take.</summary>
        public CommandResult BuyTruck(TruckStop from, TruckStop to, bool fullLoad = false)
        {
            if (from == null || to == null || from == to) return CommandResult.Fail("Pick two different truck stops.");

            string cargoId = null;
            string unwanted = null;
            foreach (var industry in Cargo.Near(from.Tile, Settings.stopCatchmentTiles))
            {
                if (string.IsNullOrEmpty(industry.Type.produces)) continue;
                unwanted = industry.Type.produces;
                if (Cargo.Accepts(to.Tile, Settings.stopCatchmentTiles, unwanted))
                {
                    cargoId = unwanted;
                    break;
                }
            }

            if (unwanted == null) return CommandResult.Fail("Nothing near the first stop produces cargo.");
            if (cargoId == null) return CommandResult.Fail($"Nothing near the second stop accepts {Cargo.Content.Cargo(unwanted).name.ToLowerInvariant()}.");

            var route = PathFinder.Find(Map, from.Tile, to.Tile, t => Map[t] == TileType.Road);
            if (route == null) return CommandResult.Fail("No road connects those stops.");
            var lead = PathFromDepot(from.Tile);
            if (lead == null) return CommandResult.Fail("No road depot is connected to the first stop.");
            var result = Pay(Settings.truckCost);
            if (result.Ok)
            {
                var truck = new Truck(route, from, to, cargoId, fullLoad, Cargo);
                truck.StartFrom(lead);
                trucks.Add(truck);
            }
            return result;
        }

        /// <summary>Sends the newest truck to a depot to be sold. Its cargo is lost.</summary>
        public CommandResult SellTruck() => SendNewestHome(trucks, "truck");

        private bool CargoInReach(TileCoord tile)
        {
            foreach (var _ in Cargo.Near(tile, Settings.stopCatchmentTiles)) return true;
            foreach (var type in Cargo.Content.cargo)
            {
                if (Cargo.Accepts(tile, Settings.stopCatchmentTiles, type.id)) return true;
            }
            return false;
        }

        private int HousesNear(TileCoord tile, int reach)
        {
            int houses = 0;
            for (int y = -reach; y <= reach; y++)
            {
                for (int x = -reach; x <= reach; x++)
                {
                    var at = tile.Offset(x, y);
                    if (Map.Contains(at) && Map[at] == TileType.House) houses++;
                }
            }
            return houses;
        }

        private void CreateIndustries(Content content)
        {
            Cargo = new CargoNetwork(content ?? new Content(), HousesNear, Settings);
            MapGenerator.AddIndustries(Map, Cargo, Settings.seed, Towns);
        }

        private void StepCargo()
        {
            Cargo.Step(StepSeconds);
            foreach (var industry in Cargo.TakeClosed())
            {
                for (int y = 0; y < industry.Depth; y++)
                {
                    for (int x = 0; x < industry.Width; x++) Map[industry.Tile.Offset(x, y)] = TileType.Grass;
                }
            }

            for (int i = 0; i < trucks.Count; i++)
            {
                var truck = trucks[i];
                Company.Spend(Settings.truckRunningCostPerYear / (365 * Settings.daySeconds) * StepSeconds);
                Company.Earn(truck.Tick(StepSeconds, Settings, RoadVehicles));
                if (!truck.InDepot) continue;
                trucks.RemoveAt(i--);
                Company.Earn(truck.Value(Settings.truckCost));
            }
        }
    }
}
