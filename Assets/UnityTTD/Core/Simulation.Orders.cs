using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityTTD.Core
{
    /// <summary>What the player can do to a vehicle's orders.</summary>
    public partial class Simulation
    {
        /// <summary>Adds a call at a stop, depot or waypoint to the end of a road vehicle's orders.</summary>
        public CommandResult AddOrder(RoadVehicle vehicle, TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var tram = vehicle is Tram;
            var bus = vehicle is Bus;
            OrderKind kind;
            if (Map[tile] == (tram ? TileType.TramDepot : TileType.RoadDepot)) kind = OrderKind.Depot;
            else if (IsRoadWaypoint(tile) && (!tram || Map.HasTram(tile))) kind = OrderKind.Waypoint;
            else if (bus ? StopAt(tile) != null && (tram ? Map.HasTram(tile) : Map[tile] == TileType.Road) : TruckStopAt(tile) != null) kind = OrderKind.Station;
            else return CommandResult.Fail(tram ? "Pick a stop on tramway or a tram depot." : $"Pick a {(bus ? "bus" : "truck")} stop, a road depot or a road waypoint.");

            // Depots and waypoints are marked on the map; stops carry their owner themselves.
            int owner = kind != OrderKind.Station ? Map.OwnerAt(tile) : bus ? StopAt(tile).Owner : TruckStopAt(tile).Owner;
            var allowed = MayChange(owner);
            if (!allowed.Ok) return allowed;

            var last = LastPlace(vehicle.Orders, vehicle.Orders.All.Count);
            if (last.HasValue && !last.Value.Equals(tile) && WayFor(vehicle, last.Value, tile) == null)
            {
                return CommandResult.Fail(tram ? "No tramway leads there." : "No road leads there.");
            }
            vehicle.Orders.Add(new Order(tile, kind));
            Changed(vehicle);
            return CommandResult.Success;
        }

        public CommandResult RemoveOrder(IHasOrders vehicle, int index)
        {
            if (!HasOrder(vehicle, index)) return NoSuchOrder();
            var sharing = new List<IHasOrders>(Sharing(vehicle));
            vehicle.Orders.Remove(index);
            foreach (var other in sharing)
            {
                if (other != vehicle) other.Orders.Removed(index);
            }
            Changed(vehicle);
            return CommandResult.Success;
        }

        /// <summary>Makes the vehicle head for this order now.</summary>
        public CommandResult SkipToOrder(IHasOrders vehicle, int index)
        {
            if (!HasOrder(vehicle, index)) return NoSuchOrder();
            vehicle.Orders.SkipTo(index);
            Changed(vehicle);
            return CommandResult.Success;
        }

        public CommandResult SetOrderLoad(IHasOrders vehicle, int index, LoadChoice load)
        {
            if (!HasOrder(vehicle, index) || vehicle.Orders.All[index].Kind != OrderKind.Station || !Enum.IsDefined(typeof(LoadChoice), load)) return NoSuchOrder();
            if ((load == LoadChoice.Full || load == LoadChoice.FullAny) && Unbunches(vehicle)) return CommandResult.Fail("A vehicle that unbunches cannot wait for a full load.");
            vehicle.Orders.All[index].Load = load;
            return CommandResult.Success;
        }

        private static bool Unbunches(IHasOrders vehicle)
        {
            foreach (var order in vehicle.Orders.All)
            {
                if (order.IsDepot && order.Depot == DepotChoice.Unbunch) return true;
            }
            return false;
        }

        public CommandResult SetOrderUnload(IHasOrders vehicle, int index, UnloadChoice unload)
        {
            if (!HasOrder(vehicle, index) || vehicle.Orders.All[index].Kind != OrderKind.Station || !Enum.IsDefined(typeof(UnloadChoice), unload)) return NoSuchOrder();
            vehicle.Orders.All[index].Unload = unload;
            return CommandResult.Success;
        }

        public CommandResult SetOrderDepot(IHasOrders vehicle, int index, DepotChoice choice)
        {
            if (!HasOrder(vehicle, index) || !vehicle.Orders.All[index].IsDepot || !Enum.IsDefined(typeof(DepotChoice), choice)) return NoSuchOrder();
            if (vehicle is Craft && choice == DepotChoice.ServiceIfNeeded) return CommandResult.Fail("Ships and aircraft need no service.");
            if (choice == DepotChoice.Unbunch)
            {
                for (int i = 0; i < vehicle.Orders.All.Count; i++)
                {
                    var other = vehicle.Orders.All[i];
                    if (other.Kind == OrderKind.Conditional || other.FullLoad || i != index && other.IsDepot && other.Depot == DepotChoice.Unbunch)
                    {
                        return CommandResult.Fail("Unbunching takes one such order, and no full load or conditional orders.");
                    }
                }
            }
            vehicle.Orders.All[index].Depot = choice;
            Changed(vehicle);
            return CommandResult.Success;
        }

        /// <summary>Sends a road vehicle that an order stopped in a depot on its way again.</summary>
        public CommandResult StartVehicle(RoadVehicle vehicle)
        {
            if (!vehicle.Parked) return CommandResult.Fail("It is not stopped in a depot.");
            if (vehicle.Orders.All.Count == 0) return CommandResult.Fail("Give it orders first.");
            vehicle.Unpark();
            return CommandResult.Success;
        }

        /// <summary>The start and stop button of a bus, truck or tram.</summary>
        public CommandResult StartStopVehicle(RoadVehicle vehicle)
        {
            if (vehicle.Parked) return StartVehicle(vehicle);
            if (vehicle.GoingToDepot) return CommandResult.Fail("It is on its way to be sold.");
            vehicle.ToggleHalt();
            return CommandResult.Success;
        }

        /// <summary>Has a bus, truck or tram turn back the way it came.</summary>
        public CommandResult TurnVehicleRound(RoadVehicle vehicle)
        {
            if (vehicle.Parked || vehicle.GoingToDepot) return CommandResult.Fail("It cannot turn round now.");
            vehicle.PathSegment(out var from, out var to, out _);
            if (Map.OneWayRoads.ContainsKey(from) || Map.OneWayRoads.ContainsKey(to)) return CommandResult.Fail("It cannot turn round on a one-way road.");
            return vehicle.TurnRound() ? CommandResult.Success : CommandResult.Fail("It cannot turn round here.");
        }

        /// <summary>
        /// Sends a bus, truck or tram to a depot to stop there. Asked again on the way, it carries
        /// on with its orders instead.
        /// </summary>
        public CommandResult SendVehicleToDepot(RoadVehicle vehicle)
        {
            if (vehicle.Parked) return CommandResult.Fail("It is already stopped in a depot.");
            if (vehicle.GoingToDepot) return CommandResult.Fail("It is on its way to be sold.");
            if (vehicle.StoppingAtDepot)
            {
                vehicle.CarryOn();
                return CommandResult.Success;
            }
            var way = WayToDepot(vehicle, out var fraction);
            if (way == null) return CommandResult.Fail("No road depot is connected to it.");
            vehicle.StopInDepot(way, fraction);
            return CommandResult.Success;
        }

        private static bool HasOrder(IHasOrders vehicle, int index) =>
            vehicle != null && index >= 0 && index < vehicle.Orders.All.Count;

        private static CommandResult NoSuchOrder() => CommandResult.Fail("There is no such order.");

        /// <summary>Tells the vehicle, and any sharing its orders, that they are different.</summary>
        private void Changed(IHasOrders vehicle)
        {
            foreach (var other in Sharing(vehicle))
            {
                if (other is RoadVehicle road) road.OrdersChanged();
            }
        }

        /// <summary>The vehicles with these orders, this one among them.</summary>
        public IEnumerable<IHasOrders> Sharing(IHasOrders vehicle)
        {
            foreach (var other in Vehicles)
            {
                if (((IHasOrders)other).Orders.SharesWith(vehicle.Orders)) yield return (IHasOrders)other;
            }
        }

        /// <summary>The tile of the last order before this place that is somewhere to go.</summary>
        private static TileCoord? LastPlace(OrderList orders, int before)
        {
            for (int i = before - 1; i >= 0; i--)
            {
                if (orders.All[i].Kind != OrderKind.Conditional && !orders.All[i].Nearest) return orders.All[i].Tile;
            }
            return null;
        }

        /// <summary>Why one vehicle cannot take another's orders, or success.</summary>
        private CommandResult SameSort(IHasOrders vehicle, IHasOrders source)
        {
            if (vehicle == null || source == null || vehicle == source) return CommandResult.Fail("Pick another vehicle.");
            var a = (IVehicle)vehicle;
            var b = (IVehicle)source;
            var allowed = MayChange(a.Owner);
            if (allowed.Ok) allowed = MayChange(b.Owner);
            if (!allowed.Ok) return allowed;
            return a.Kind == b.Kind ? CommandResult.Success : CommandResult.Fail("Orders can only pass between vehicles of one kind.");
        }

        /// <summary>Gives a vehicle the same orders as another, so that changing one changes both.</summary>
        public CommandResult ShareOrders(IHasOrders vehicle, IHasOrders source)
        {
            var result = SameSort(vehicle, source);
            if (!result.Ok) return result;
            vehicle.Orders.ShareWith(source.Orders);
            if (vehicle is RoadVehicle road) road.OrdersChanged();
            return result;
        }

        /// <summary>Gives a vehicle its own copy of another's orders.</summary>
        public CommandResult CopyOrders(IHasOrders vehicle, IHasOrders source)
        {
            var result = SameSort(vehicle, source);
            if (!result.Ok) return result;
            vehicle.Orders.CopyFrom(source.Orders);
            if (vehicle is RoadVehicle road) road.OrdersChanged();
            return result;
        }

        public CommandResult StopSharing(IHasOrders vehicle)
        {
            vehicle.Orders.Unshare();
            return CommandResult.Success;
        }

        /// <summary>Adds an order that jumps to another when a condition holds.</summary>
        public CommandResult AddConditionalOrder(IHasOrders vehicle)
        {
            if (!vehicle.Orders.All.Any(o => o.Kind != OrderKind.Conditional)) return CommandResult.Fail("Give it somewhere to go first.");
            vehicle.Orders.Add(new Order(default, OrderKind.Conditional) { Compare = Comparator.MoreOrEqual, Value = 50 });
            Changed(vehicle);
            return CommandResult.Success;
        }

        public CommandResult SetOrderCondition(IHasOrders vehicle, int index, ConditionVariable variable, Comparator compare, int value, int jumpTo)
        {
            if (!HasOrder(vehicle, index) || vehicle.Orders.All[index].Kind != OrderKind.Conditional) return NoSuchOrder();
            if (!Enum.IsDefined(typeof(ConditionVariable), variable) || !Enum.IsDefined(typeof(Comparator), compare)) return CommandResult.Fail("That is not a condition.");
            if (!HasOrder(vehicle, jumpTo) || jumpTo == index) return CommandResult.Fail("Pick another order to jump to.");
            var order = vehicle.Orders.All[index];
            order.Variable = variable;
            order.Compare = compare;
            order.Value = Math.Max(0, Math.Min(1000, value));
            order.JumpTo = jumpTo;
            return CommandResult.Success;
        }

        /// <summary>Whether a conditional order's condition holds for this vehicle now.</summary>
        private bool Holds(Order order, IHasOrders vehicle)
        {
            if (order.Variable == ConditionVariable.Always) return true;
            var road = vehicle as RoadVehicle;
            var train = vehicle as Train;
            if (order.Variable == ConditionVariable.RequiresService)
            {
                bool due = road != null ? road.ServiceDue(Settings) : train != null && train.Upkeep.Due(Settings);
                return order.Compare == Comparator.NotEqual ? !due : due;
            }

            int actual;
            // Ships and aircraft never break down.
            if (order.Variable == ConditionVariable.Reliability) actual = road != null ? road.ReliabilityPercent : train != null ? train.Upkeep.ReliabilityPercent : 100;
            else if (order.Variable == ConditionVariable.AgeYears) actual = road != null ? road.AgeDays / 365 : train != null ? train.AgeYears(Settings) : ((Craft)vehicle).AgeDays / 365;
            else if (order.Variable == ConditionVariable.MaxSpeed) actual = TopSpeed(vehicle);
            else if (order.Variable == ConditionVariable.RemainingLifetime) actual = RemainingLifetime(vehicle);
            else if (order.Variable == ConditionVariable.MaxReliability) actual = UpkeepOf((IVehicle)vehicle).BestPercent;
            else actual = LoadPercentage(vehicle);

            switch (order.Compare)
            {
                case Comparator.Equal: return actual == order.Value;
                case Comparator.NotEqual: return actual != order.Value;
                case Comparator.Less: return actual < order.Value;
                case Comparator.LessOrEqual: return actual <= order.Value;
                case Comparator.More: return actual > order.Value;
                default: return actual >= order.Value;
            }
        }

        private int LoadPercentage(IHasOrders vehicle)
        {
            int load, capacity;
            if (vehicle is Bus bus) (load, capacity) = (bus.Passengers, bus.Capacity(Settings));
            else if (vehicle is Truck truck) (load, capacity) = (truck.Load, truck.Capacity);
            else if (vehicle is Craft craft) (load, capacity) = (craft.Load, craft.Capacity);
            else
            {
                var train = (Train)vehicle;
                (load, capacity) = (train.Passengers, 0);
                foreach (var wagon in train.Wagons)
                {
                    capacity += WagonCapacity(wagon, train.RailType);
                    if (!wagon.IsCarriage) load += wagon.Load;
                }
            }
            return capacity > 0 ? load * 100 / capacity : 0;
        }

        /// <summary>Sets how long to take getting to an order, and how long to stay. Zero leaves it open.</summary>
        public CommandResult SetTimetable(IHasOrders vehicle, int index, int waitDays, int travelDays)
        {
            if (!HasOrder(vehicle, index) || vehicle.Orders.All[index].Kind == OrderKind.Conditional) return NoSuchOrder();
            var order = vehicle.Orders.All[index];
            // Only a stop or station can be waited at.
            order.WaitDays = order.Kind == OrderKind.Station ? Math.Max(0, Math.Min(MaximumTimetableDays, waitDays)) : 0;
            order.TravelDays = Math.Max(0, Math.Min(MaximumTimetableDays, travelDays));
            return CommandResult.Success;
        }

        private const int MaximumTimetableDays = 2000;

        /// <summary>Times the vehicle's next round to fill in the timetable, or gives that up.</summary>
        public CommandResult AutofillTimetable(IHasOrders vehicle, bool on)
        {
            if (on && !vehicle.Orders.All.Any(o => o.Kind != OrderKind.Conditional)) return CommandResult.Fail("Give it orders first.");
            if (on) vehicle.Orders.StartAutofill();
            else vehicle.Orders.StopAutofill();
            return CommandResult.Success;
        }

        public CommandResult ResetLateness(IHasOrders vehicle)
        {
            vehicle.Orders.ResetLateness();
            return CommandResult.Success;
        }
    }
}
