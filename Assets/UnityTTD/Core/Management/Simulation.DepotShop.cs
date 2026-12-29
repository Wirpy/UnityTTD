using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>What a depot's own window does: buying straight into it, and orders for all that stands in it.</summary>
    public partial class Simulation
    {
        /// <summary>Whether a depot or hangar is for this kind of vehicle.</summary>
        public bool TakesKind(TileCoord depot, VehicleKind kind)
        {
            if (!Map.Contains(depot)) return false;
            switch (DepotKindAt(depot))
            {
                case DepotKind.Rail: return kind == VehicleKind.Train;
                case DepotKind.Road: return kind == VehicleKind.Bus || kind == VehicleKind.Truck;
                case DepotKind.Tram: return kind == VehicleKind.Tram;
                case DepotKind.Ship: return kind == VehicleKind.Ship;
                case DepotKind.Hangar: return kind == VehicleKind.Aircraft;
                default: return false;
            }
        }

        /// <summary>The short way into a road or tram depot, or null if it opens onto nothing.</summary>
        private List<TileCoord> WayInto(TileCoord depot, VehicleKind kind)
        {
            TileCoord entrance;
            bool open = kind == VehicleKind.Tram ? TramDepotEntrance(depot, out entrance) : RoadDepotEntrance(depot, out entrance);
            return open ? new List<TileCoord> { entrance, depot } : null;
        }

        private void AddRoadVehicle(RoadVehicle vehicle)
        {
            Connect(vehicle);
            if (vehicle is Tram tram) trams.Add(tram);
            else if (vehicle is Bus bus) buses.Add(bus);
            else trucks.Add((Truck)vehicle);
        }

        /// <summary>
        /// Buys a bus, truck or tram into a depot, where it stands without orders until it is given
        /// some and started. A truck needs the cargo it is to carry; only a tram has no model.
        /// </summary>
        public CommandResult BuyRoadVehicle(TileCoord depot, VehicleKind kind, string model = null, string cargoId = null)
        {
            if (kind != VehicleKind.Bus && kind != VehicleKind.Truck && kind != VehicleKind.Tram) return CommandResult.Fail("That is not a road vehicle.");
            if (!TakesKind(depot, kind)) return CommandResult.Fail("That kind of vehicle is not kept in this depot.");
            var allowed = MayChange(Map.OwnerAt(depot));
            if (!allowed.Ok) return allowed;

            RoadVehicleType type = null;
            if (kind != VehicleKind.Tram)
            {
                if (kind == VehicleKind.Bus) cargoId = null;
                else if (string.IsNullOrEmpty(cargoId) || Cargo.Content.Cargo(cargoId) == null) return CommandResult.Fail("Pick what the truck is to carry.");
                type = string.IsNullOrEmpty(model) ? NewestRoadType(cargoId) : RoadType(model);
                if (type == null) return string.IsNullOrEmpty(model) ? NoneOnSale(cargoId) : CommandResult.Fail("There is no such vehicle.");
                if (!RoadTypesOnSale(cargoId).Contains(type)) return CommandResult.Fail($"The {type.name} is not on sale.");
            }
            var room = RoomFor(kind);
            if (!room.Ok) return room;
            var way = WayInto(depot, kind);
            if (way == null) return CommandResult.Fail("That depot opens onto no road.");
            int price = type?.price ?? Settings.tramVehicleCost;
            int now = Price(price);
            var result = Pay(price, FinanceCategory.Vehicles);
            if (!result.Ok) return result;

            RoadVehicle bought = kind == VehicleKind.Truck ? new Truck(way, cargoId, Cargo, now) { Type = type }
                : kind == VehicleKind.Tram ? new Tram(way, StopAt, now) : new Bus(way, StopAt, now) { Type = type };
            bought.Id = nextVehicleId++;
            bought.Owner = acting.Id;
            bought.Number = NextNumber(kind);
            bought.StandInDepot(way);
            AddRoadVehicle(bought);
            return result;
        }

        private List<IVehicle> OursIn(TileCoord depot)
        {
            var ours = Map.Contains(depot) ? VehiclesInDepot(depot) : new List<IVehicle>();
            ours.RemoveAll(v => v.Owner != acting.Id);
            return ours;
        }

        /// <summary>
        /// Starts or stops every vehicle of the company in a depot. Those that cannot start, such as
        /// ones without orders, stay; it fails only if none could.
        /// </summary>
        public CommandResult StartStopDepot(TileCoord depot, bool start)
        {
            var last = CommandResult.Fail(start ? "There is nothing to start in there." : "There is nothing to stop in there.");
            bool any = false;
            foreach (var vehicle in OursIn(depot))
            {
                CommandResult result;
                if (vehicle is Train train && train.Started != start) result = StartStopTrain(train);
                else if (vehicle is Craft craft && craft.Started != start) result = craft is Ship ship ? StartStopShip(ship) : StartStopAircraft((Aircraft)craft);
                // A bus or truck in a depot is either stopped there or already on its way out.
                else if (vehicle is RoadVehicle road && road.Parked && start) result = StartVehicle(road);
                else continue;
                any |= result.Ok;
                last = result;
            }
            return any ? CommandResult.Success : last;
        }

        /// <summary>What everything in a depot that <see cref="SellDepot"/> would sell is worth.</summary>
        public double ValueInDepot(TileCoord depot, int company)
        {
            double value = 0;
            foreach (var vehicle in VehiclesInDepot(depot))
            {
                if (vehicle.Owner == company && !(vehicle is RoadVehicle road && !road.Parked)) value += FactsOf(vehicle).Value;
            }
            if (DepotOwner(depot) != company) return value;
            foreach (var wagon in LooseWagons(depot)) value += LooseValue(wagon);
            return value;
        }

        /// <summary>Sells every vehicle of the company in a depot, and the wagons left there.</summary>
        public CommandResult SellDepot(TileCoord depot)
        {
            var last = CommandResult.Fail("There is nothing to sell in there.");
            bool any = false;
            foreach (var vehicle in OursIn(depot))
            {
                if (vehicle is RoadVehicle road && !road.Parked) continue;
                var result = SellVehicle(vehicle);
                any |= result.Ok;
                last = result;
            }
            if (LooseWagons(depot).Count > 0)
            {
                var result = SellLoose(depot, 0, true);
                any |= result.Ok;
                last = result;
            }
            return any ? CommandResult.Success : last;
        }

        /// <summary>How reliable a model is when bought today, out of 100.</summary>
        public int ReliabilityOf(EngineType type) => Reliability(type.name, type.year, type.life) * 100 / 65535;

        public int ReliabilityOf(RoadVehicleType type) => Reliability(type.name, type.year, type.life) * 100 / 65535;

        public int ReliabilityOf(CraftType type) => Reliability(type.name, type.year, type.life) * 100 / 65535;
    }
}
