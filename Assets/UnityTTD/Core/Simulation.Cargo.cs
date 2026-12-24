using System;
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
        private float wantedIndustries;
        private GameRandom builder;

        public TruckStop TruckStopAt(TileCoord tile) => truckStops.Find(s => s.Tile.Equals(tile));

        public CommandResult BuildTruckStop(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Road) return CommandResult.Fail("A truck stop has to be on a road.");
            if (StopAt(tile) != null || TruckStopAt(tile) != null) return CommandResult.Fail("There is already a stop there.");
            if (Map.TrackAt(tile) != TrackPieces.None) return CommandResult.Fail("A stop cannot go on a level crossing.");
            if (!Map.IsStraightRoad(tile)) return CommandResult.Fail("A stop cannot go on a corner or junction.");
            if (!Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);
            if (Map.SpanAt(tile) != null || Map.UnderBridge(tile)) return CommandResult.Fail("A bridge or tunnel is in the way.");
            if (!CargoInReach(tile)) return CommandResult.Fail("No industry or big enough group of houses is close enough.");
            var allowed = MayChange(Map.RoadOwnerAt(tile));
            if (!allowed.Ok) return allowed;
            allowed = AllowsNewStation(tile);
            if (!allowed.Ok) return allowed;
            var result = Pay(Settings.truckStopCost);
            if (result.Ok) truckStops.Add(new TruckStop(Cargo.AddStation(tile, Settings.stopCatchmentTiles)) { Owner = acting.Id });
            return result;
        }

        /// <summary>Buys a truck that carries whatever the first stop can supply and the second can take.</summary>
        public CommandResult BuyTruck(TruckStop from, TruckStop to, bool fullLoad = false)
        {
            if (from == null || to == null || from == to) return CommandResult.Fail("Pick two different truck stops.");

            var allowed = MayChange(from.Owner);
            if (allowed.Ok) allowed = MayChange(to.Owner);
            if (!allowed.Ok) return allowed;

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

            var route = PathFinder.FindRoad(Map, from.Tile, to.Tile);
            if (route == null) return CommandResult.Fail("No road connects those stops.");
            var lead = PathFromDepot(from.Tile);
            if (lead == null) return CommandResult.Fail("No road depot is connected to the first stop.");
            var result = Pay(Settings.truckCost, FinanceCategory.Vehicles);
            if (result.Ok)
            {
                var truck = new Truck(route, from, to, cargoId, fullLoad, Cargo, Price(Settings.truckCost)) { Owner = acting.Id };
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
            ListenForSupplies();
            // Those the climate places somewhere in particular wait until the land has its shape.
            MapGenerator.AddIndustries(Map, Cargo, Settings.seed, Towns, type => string.IsNullOrEmpty(type.zone));
            builder = new GameRandom(unchecked(Settings.seed * 17 + 3));
        }

        private void CreateZonedIndustries()
        {
            MapGenerator.AddIndustries(Map, Cargo, unchecked(Settings.seed + 1009), Towns, type => !string.IsNullOrEmpty(type.zone), SuitsZone);
            wantedIndustries = Cargo.Industries.Count;
        }

        /// <summary>
        /// As in OpenTTD, the map aims to keep its number of industries, growing slowly (more
        /// slowly the smaller the map), so closed ones are replaced by new ones over time.
        /// </summary>
        private void ConsiderNewIndustry()
        {
            const float StandardArea = 256f * 256f;
            wantedIndustries += Settings.newIndustriesPerDecade / 120f * Map.Size * Map.Size / StandardArea;
            if (Cargo.Industries.Count + 1 > wantedIndustries || builder.Next(4) != 0) return;

            // The kind that is furthest below its share.
            IndustryType pick = null;
            float lowest = float.MaxValue;
            foreach (var type in Cargo.Content.industries)
            {
                if (type.count <= 0) continue;
                int present = 0;
                foreach (var industry in Cargo.Industries)
                {
                    if (industry.Type == type) present++;
                }
                float share = present / (float)type.count + (float)builder.NextDouble() * 0.1f;
                if (share < lowest)
                {
                    lowest = share;
                    pick = type;
                }
            }

            if (pick != null && MapGenerator.TryAddIndustry(Map, Cargo, builder, pick, Towns, SuitsZone))
            {
                Cargo.Announce($"A new {pick.name.ToLowerInvariant()} has opened.");
            }
        }

        private void StepCargo()
        {
            Cargo.Step(StepSeconds);
            // No new industries open during a recession.
            for (int month = Cargo.TakeMonths(); month > 0; month--)
            {
                if (!Economy.InRecession) ConsiderNewIndustry();
            }

            foreach (var industry in Cargo.TakeClosed())
            {
                foreach (var cell in industry.Cells) Map[cell] = TileType.Grass;
            }

            for (int i = 0; i < trucks.Count; i++)
            {
                var truck = trucks[i];
                if (truck.TileClosed == null) truck.TileClosed = CrossingClosed;
                acting = companies[truck.Owner];
                Company.Spend(Settings.truckRunningCostPerYear * Economy.PriceFactor * (StepSeconds / (Settings.daySeconds * 365.0)), FinanceCategory.RunningCosts);
                Company.Earn(truck.Tick(StepSeconds, Settings, RoadVehicles, breakdownRandom) * Economy.PaymentFactor);
                if (truck.WantsService(Settings)) SendForService(truck);
                if (!truck.InDepot) continue;
                trucks.RemoveAt(i--);
                Company.Earn(truck.Value, FinanceCategory.Vehicles);
            }
        }
    }
}
