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

        /// <summary>Builds a truck stop on a road, or as a bay beside one, like a bus stop.</summary>
        public CommandResult BuildTruckStop(TileCoord tile, Side? door = null)
        {
            if (Map.Contains(tile) && OpenForCompany(tile) && HasRoadBeside(tile)) return BuildBayStop(tile, door, true);
            if (!Map.Contains(tile) || Map[tile] != TileType.Road) return CommandResult.Fail("A truck stop has to be on a road.");
            if (StopAt(tile) != null || TruckStopAt(tile) != null) return CommandResult.Fail("There is already a stop there.");
            if (IsRoadWaypoint(tile)) return CommandResult.Fail("A waypoint is in the way.");
            if (Map.TrackAt(tile) != TrackPieces.None) return CommandResult.Fail("A stop cannot go on a level crossing.");
            if (!Map.IsStraightRoad(tile)) return CommandResult.Fail("A stop cannot go on a corner or junction.");
            if (!Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);
            if (Map.SpanAt(tile) != null || !ClearsBridges(tile)) return CommandResult.Fail("A bridge or tunnel is in the way.");
            var allowed = MayStopOn(tile);
            if (!allowed.Ok) return allowed;
            allowed = AllowsNewStation(tile);
            if (!allowed.Ok) return allowed;
            var result = Pay(Settings.truckStopCost);
            if (result.Ok)
            {
                var stop = new TruckStop(Cargo.AddStation(tile, Settings.stopCatchmentTiles)) { Owner = acting.Id };
                truckStops.Add(stop);
                JoinCargo(stop.Cargo, stop.Owner, new[] { tile });
            }
            return result;
        }

        /// <summary>The cargoes made near a stop: by industries, and by houses.</summary>
        public List<string> CargoMadeNear(CargoStation station)
        {
            var result = new List<string>();
            foreach (var industry in Cargo.Near(station))
            {
                foreach (var cargoId in industry.Type.Outputs)
                {
                    if (!result.Contains(cargoId)) result.Add(cargoId);
                }
            }
            foreach (var type in Cargo.Content.cargo)
            {
                if (type.perHouse <= 0 || result.Contains(type.id)) continue;
                foreach (var tile in station.Catchment)
                {
                    if (HousesNear(tile, 0) == 0) continue;
                    result.Add(type.id);
                    break;
                }
            }
            return result;
        }

        /// <summary>The cargoes made near the first stop that something near the second accepts.</summary>
        public List<string> CargoBetween(TruckStop from, TruckStop to) =>
            CargoMadeNear(from.Cargo).FindAll(id => Cargo.Accepts(to.Cargo, id));

        /// <summary>
        /// Buys a truck to carry one cargo from the first stop to the second. Left out, it is the
        /// first cargo the two stops have in common.
        /// </summary>
        public CommandResult BuyTruck(TruckStop from, TruckStop to, bool fullLoad = false, string cargoId = null,
            RoadVehicleType type = null)
        {
            if (from == null || to == null || from == to) return CommandResult.Fail("Pick two different truck stops.");
            var allowed = MayChange(from.Owner);
            if (allowed.Ok) allowed = MayChange(to.Owner);
            if (!allowed.Ok) return allowed;

            var made = CargoMadeNear(from.Cargo);
            if (made.Count == 0) return CommandResult.Fail("Nothing near the first stop produces cargo.");
            var wanted = CargoBetween(from, to);
            if (wanted.Count == 0)
            {
                var names = string.Join(" or ", made.ConvertAll(id => Cargo.Content.Cargo(id).name.ToLowerInvariant()));
                return CommandResult.Fail($"Nothing near the second stop accepts {names}.");
            }
            if (cargoId == null) cargoId = wanted[0];
            else if (!wanted.Contains(cargoId)) return CommandResult.Fail("Those stops cannot trade that cargo.");

            var route = PathFinder.FindRoad(Map, from.Tile, to.Tile);
            if (route == null) return CommandResult.Fail("No road connects those stops.");
            var lead = PathFromDepot(from.Tile);
            if (lead == null) return CommandResult.Fail("No road depot is connected to the first stop.");
            var room = RoomFor(VehicleKind.Truck);
            if (!room.Ok) return room;
            if (type == null) type = NewestRoadType(cargoId);
            if (type == null) return NoneOnSale(cargoId);
            if (!RoadTypesOnSale(cargoId).Contains(type)) return CommandResult.Fail($"The {type.name} is not on sale for that cargo.");
            var result = Pay(type.price, FinanceCategory.Vehicles);
            if (result.Ok)
            {
                var truck = new Truck(lead, cargoId, Cargo, Price(type.price)) { Type = type, Id = nextVehicleId++, Owner = acting.Id, Number = NextNumber(VehicleKind.Truck) };
                truck.Orders.Add(new Order(from.Tile) { FullLoad = fullLoad });
                truck.Orders.Add(new Order(to.Tile));
                truck.StartFrom(lead);
                Connect(truck);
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

        /// <summary>As often as in OpenTTD, where a map of 256 by 256 has about one a month.</summary>
        private float IndustryChangesAMonth => MapGenerator.IndustryArea(Map.Area) / 65536f;

        /// <summary>How many of each kind a new map is to get, or null for the content's own counts.</summary>
        private Dictionary<IndustryType, int> IndustryShares() => Settings.industryCount > 0
            ? MapGenerator.IndustryShares(Cargo.Content, Settings.startYear, Settings.industryCount) : null;

        private void CreateIndustries(Content content)
        {
            Cargo = new CargoNetwork(content ?? new Content(), HousesNear, Settings) { RatingBonus = TruckStopBonus, OriginalChanges = IndustryChangesAMonth };
            ListenForSupplies();
            ConnectHeadquarters();
            // Those the climate places somewhere in particular wait until the land has its shape.
            MapGenerator.AddIndustries(Map, Cargo, Settings.seed, Towns, Settings.startYear, type => string.IsNullOrEmpty(type.zone),
                counts: IndustryShares());
            builder = new GameRandom(unchecked(Settings.seed * 17 + 3));
        }

        private void CreateZonedIndustries()
        {
            MapGenerator.AddIndustries(Map, Cargo, unchecked(Settings.seed + 1009), Towns, Settings.startYear, type => !string.IsNullOrEmpty(type.zone),
                SuitsZone, IndustryShares());
            // What had no room is made up with other kinds.
            if (Settings.industryCount > 0)
            {
                MapGenerator.TopUpIndustries(Map, Cargo, Settings.seed, Towns, Settings.startYear, Settings.industryCount, SuitsZone);
            }
            wantedIndustries = Cargo.Industries.Count;
        }

        /// <summary>
        /// As in OpenTTD, the map aims to keep its number of industries, growing slowly (more
        /// slowly the smaller the map), so closed ones are replaced by new ones over time.
        /// </summary>
        private void ConsiderNewIndustry()
        {
            const float StandardArea = 256f * 256f;
            wantedIndustries += Settings.newIndustriesPerDecade / 120f * MapGenerator.IndustryArea(Map.Area) / StandardArea;
            if (Cargo.Industries.Count + 1 > wantedIndustries || builder.Next(4) != 0) return;

            // The kind furthest below its share, or the next one if that has nowhere to go.
            var kinds = new List<KeyValuePair<float, IndustryType>>();
            foreach (var type in Cargo.Content.industries)
            {
                if (type.count <= 0 || !type.AvailableIn(Calendar.Date.Year)) continue;
                int present = 0;
                foreach (var industry in Cargo.Industries)
                {
                    if (industry.Type == type) present++;
                }
                kinds.Add(new KeyValuePair<float, IndustryType>(present / (float)type.count + (float)builder.NextDouble() * 0.1f, type));
            }
            kinds.Sort((a, b) => a.Key.CompareTo(b.Key));

            foreach (var kind in kinds)
            {
                if (!MapGenerator.TryAddIndustry(Map, Cargo, builder, kind.Value, Towns, SuitsZone)) continue;
                Cargo.Announce($"A new {kind.Value.name.ToLowerInvariant()} has opened.", NewsKind.Industry, Cargo.Industries[Cargo.Industries.Count - 1].Tile);
                break;
            }
        }

        private void StepCargo()
        {
            Cargo.Step(StepSeconds);
            // No new industries open during a recession.
            for (int month = Cargo.TakeMonths(); month > 0; month--)
            {
                CloseFigures();
                if (!Economy.InRecession) ConsiderNewIndustry();
            }

            foreach (var industry in Cargo.TakeClosing()) WarnOfClosure(industry);
            foreach (var industry in Cargo.TakeClosed())
            {
                foreach (var cell in industry.Cells) Map[cell] = industry.Type.place == "sea" ? TileType.Water : TileType.Grass;
            }

            // Trains, ships and the rest have moved since the buses and trams did.
            traffic.Fill(RoadVehicles);
            for (int i = 0; i < trucks.Count; i++)
            {
                var truck = trucks[i];
                if (truck.TileClosed == null) Watch(truck);
                acting = companies[truck.Owner];
                double cost = truck.Type.runningCostPerYear * RunningFactor * (StepSeconds / (Settings.daySeconds * 365.0));
                Company.SpendRunning(VehicleKind.Truck, cost);
                Drive(truck, cost);
                if (truck.WantsService(Settings))
                {
                    SendForService(truck);
                    traffic.Place(truck);
                }
                if (!truck.InDepot) continue;
                trucks.RemoveAt(i--);
                Company.Earn(truck.Value, FinanceCategory.Vehicles);
            }
        }
    }
}
