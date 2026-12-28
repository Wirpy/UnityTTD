using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Moving orders, and the choices an order carries beyond loading and unloading.</summary>
    public partial class Simulation
    {
        /// <summary>OpenTTD's speed number for one tile a second, shown to the player as km/h.</summary>
        public const float KmhPerTilePerSecond = 56f;

        /// <summary>Moves an order to another place in the list. Each vehicle stays on the order it was on.</summary>
        public CommandResult MoveOrder(IHasOrders vehicle, int from, int to)
        {
            if (!HasOrder(vehicle, from) || !HasOrder(vehicle, to)) return NoSuchOrder();
            if (from == to) return CommandResult.Success;
            var sharing = new List<IHasOrders>(Sharing(vehicle));
            vehicle.Orders.Move(from, to);
            foreach (var other in sharing) other.Orders.Moved(from, to);
            Changed(vehicle);
            return CommandResult.Success;
        }

        /// <summary>Adds a call at whichever depot or hangar is nearest when the vehicle sets out for it.</summary>
        public CommandResult AddNearestDepotOrder(IHasOrders vehicle)
        {
            var allowed = MayChange(((IVehicle)vehicle).Owner);
            if (!allowed.Ok) return allowed;
            vehicle.Orders.Add(new Order(default, OrderKind.Depot) { Nearest = true });
            Changed(vehicle);
            return CommandResult.Success;
        }

        /// <summary>Why this vehicle cannot be refitted at an order, or success.</summary>
        public CommandResult SetOrderRefit(IHasOrders vehicle, int index, string cargo)
        {
            if (!HasOrder(vehicle, index)) return NoSuchOrder();
            var order = vehicle.Orders.All[index];
            cargo = cargo ?? "";
            if (order.Kind != OrderKind.Station && !order.IsDepot) return CommandResult.Fail("Refit at a station or depot.");
            if (cargo.Length > 0)
            {
                if (vehicle is Bus || vehicle is Craft craft && craft.CargoId == null) return CommandResult.Fail("It only carries passengers.");
                if (cargo == Order.AnyCargo)
                {
                    if (order.IsDepot) return CommandResult.Fail("Only a station has cargo waiting to choose from.");
                }
                else if (Cargo.Content.Cargo(cargo) == null) return CommandResult.Fail("There is no such cargo.");
            }
            order.Refit = cargo;
            return CommandResult.Success;
        }

        /// <summary>Whether the vehicle calls at every station or stop it passes on the way to this order.</summary>
        public CommandResult SetOrderCallsOnTheWay(IHasOrders vehicle, int index, bool calls)
        {
            if (!HasOrder(vehicle, index) || vehicle.Orders.All[index].Kind == OrderKind.Conditional) return NoSuchOrder();
            if (vehicle is Craft) return CommandResult.Fail("Ships and aircraft only call where they are ordered to.");
            vehicle.Orders.All[index].CallsOnTheWay = calls;
            return CommandResult.Success;
        }

        public CommandResult SetOrderStopAt(IHasOrders vehicle, int index, PlatformStop stopAt)
        {
            if (!HasOrder(vehicle, index) || vehicle.Orders.All[index].Kind != OrderKind.Station || !Enum.IsDefined(typeof(PlatformStop), stopAt)) return NoSuchOrder();
            if (!(vehicle is Train)) return CommandResult.Fail("Only trains have a place to stop along a platform.");
            vehicle.Orders.All[index].StopAt = stopAt;
            return CommandResult.Success;
        }

        /// <summary>The most to do on the way to an order, in km/h. Zero is no limit.</summary>
        public CommandResult SetOrderSpeedLimit(IHasOrders vehicle, int index, int kmh)
        {
            if (!HasOrder(vehicle, index) || vehicle.Orders.All[index].Kind == OrderKind.Conditional) return NoSuchOrder();
            vehicle.Orders.All[index].SpeedLimit = Math.Max(0, Math.Min(1000, kmh));
            return CommandResult.Success;
        }

        /// <summary>Has a vehicle's timetable start this many days from now. Zero drops the date.</summary>
        public CommandResult SetTimetableStart(IHasOrders vehicle, int days)
        {
            if (vehicle.Orders.All.Count == 0) return CommandResult.Fail("Give it orders first.");
            vehicle.Orders.StartOn(Math.Max(0, Math.Min(MaximumTimetableDays, days)));
            return CommandResult.Success;
        }

        /// <summary>The speed limit of the order being followed, in tiles a second.</summary>
        private static float OrderedSpeed(OrderList orders)
        {
            int limit = orders.Current?.SpeedLimit ?? 0;
            return limit > 0 ? limit / KmhPerTilePerSecond : float.MaxValue;
        }

        private int TopSpeed(IHasOrders vehicle)
        {
            float speed = vehicle is Train train ? train.TopSpeed
                : vehicle is Craft craft ? craft.Type.tilesPerSecond : ((RoadVehicle)vehicle).CruiseSpeed(Settings);
            return (int)Math.Round(speed * KmhPerTilePerSecond);
        }

        private int RemainingLifetime(IHasOrders vehicle)
        {
            int life, age;
            if (vehicle is Train train) (life, age) = (Settings.trainLifeYears, train.AgeYears(Settings));
            else if (vehicle is Craft craft) (life, age) = (craft is Ship ? Settings.shipLifeYears : Settings.aircraftLifeYears, craft.AgeDays / 365);
            else (life, age) = (Settings.roadVehicleLifeYears, ((RoadVehicle)vehicle).AgeDays / 365);
            return Math.Max(0, life - age);
        }

        // ---- Nearest depots.

        private TileCoord? NearestRoadDepot(RoadVehicle vehicle, TileCoord from)
        {
            TileCoord? best = null;
            float shortest = float.MaxValue;
            var depots = vehicle is Tram ? TramDepots : RoadDepots;
            foreach (var depot in depots)
            {
                if (Map.OwnerAt(depot) != vehicle.Owner) continue;
                if (depot.Equals(from)) return depot;
                var way = WayFor(vehicle, from, depot);
                if (way == null) continue;
                float length = 0f;
                for (int i = 1; i < way.Count; i++) length += PathFinder.StepLength(way[i - 1], way[i]);
                if (length >= shortest) continue;
                shortest = length;
                best = depot;
            }
            return best;
        }

        private TileCoord? NearestRailDepot(Train train)
        {
            if (train.State == TrainState.InDepot) return train.Depot;
            var way = WayToRailDepot(train);
            return way == null ? (TileCoord?)null : way[way.Count - 1].Tile;
        }

        private TileCoord? NearestShipDepot(Ship ship)
        {
            TileCoord? best = null;
            int shortest = int.MaxValue;
            foreach (var depot in shipDepots)
            {
                if (Map.OwnerAt(depot) != ship.Owner) continue;
                if (depot.Equals(ship.Tile)) return depot;
                var way = FindWaterRoute(ship.Tile, depot);
                if (way == null || way.Count >= shortest) continue;
                shortest = way.Count;
                best = depot;
            }
            return best;
        }

        private TileCoord? NearestHangar(Aircraft plane)
        {
            TileCoord? best = null;
            int shortest = int.MaxValue;
            foreach (var airport in Airports)
            {
                if (airport.Owner != plane.Owner || airport.Type.HelicoptersOnly || airport.Closed || !Takes(airport, plane.Type)) continue;
                int distance = airport.Tile.ManhattanDistance(plane.At);
                if (distance >= shortest) continue;
                shortest = distance;
                best = airport.Tile;
            }
            return best;
        }

        // ---- Refitting at an order.

        /// <summary>The cargo an order wants an empty vehicle or wagon carrying <paramref name="now"/> to take.</summary>
        private string RefitChoice(Order order, CargoStation station, string now)
        {
            if (order.Refit.Length == 0) return now;
            if (order.Refit != Order.AnyCargo) return Cargo.Content.Cargo(order.Refit) != null ? order.Refit : now;
            if (station == null || station.Waiting(now) > 0) return now;
            return Cargo.MostWaiting(station) ?? now;
        }

        /// <summary>
        /// Refits the wagons of a train, empty ones only at a station, at the price a depot
        /// refit costs. Passenger carriages are left as they are.
        /// </summary>
        private void RefitWagons(Train train, Order order, CargoStation station)
        {
            if (order.Refit.Length == 0) return;
            var cars = new List<string>();
            bool changes = false;
            foreach (var wagon in train.Wagons)
            {
                var cargo = wagon.CargoId;
                if (!wagon.IsCarriage && !wagon.Unloading && (station == null || wagon.Load == 0)) cargo = RefitChoice(order, station, cargo);
                changes |= cargo != wagon.CargoId;
                cars.Add(cargo);
            }
            if (changes && Pay(TrainRefitPrice(train, cars), FinanceCategory.Vehicles).Ok)
            {
                train.Refit(cars);
                train.TrimRiders(Seats(train));
            }
        }

        private void RefitCraft(Craft craft, Order order, CargoStation station)
        {
            if (order == null || craft.CargoId == null || (station != null && craft.Load > 0)) return;
            var cargo = RefitChoice(order, station, craft.CargoId);
            if (cargo == craft.CargoId) return;
            craft.Hold.Clear();
            craft.CargoId = cargo;
        }
    }
}
