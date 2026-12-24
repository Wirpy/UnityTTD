using System;

namespace UnityTTD.Core
{
    /// <summary>What the player can do to a vehicle's orders.</summary>
    public partial class Simulation
    {
        /// <summary>Adds a call at a stop, depot or waypoint to the end of a road vehicle's orders.</summary>
        public CommandResult AddOrder(RoadVehicle vehicle, TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            OrderKind kind;
            if (Map[tile] == TileType.RoadDepot) kind = OrderKind.Depot;
            else if (IsRoadWaypoint(tile)) kind = OrderKind.Waypoint;
            else if (vehicle is Bus ? StopAt(tile) != null : TruckStopAt(tile) != null) kind = OrderKind.Station;
            else return CommandResult.Fail($"Pick a {(vehicle is Bus ? "bus" : "truck")} stop, a road depot or a road waypoint.");

            // Depots and waypoints are marked on the map; stops carry their owner themselves.
            int owner = kind != OrderKind.Station ? Map.OwnerAt(tile) : vehicle is Bus ? StopAt(tile).Owner : TruckStopAt(tile).Owner;
            var allowed = MayChange(owner);
            if (!allowed.Ok) return allowed;

            if (vehicle.Orders.All.Count > 0 && RoadWay(vehicle.Orders.All[vehicle.Orders.All.Count - 1].Tile, tile) == null
                && !vehicle.Orders.All[vehicle.Orders.All.Count - 1].Tile.Equals(tile))
            {
                return CommandResult.Fail("No road leads there.");
            }
            vehicle.Orders.Add(new Order(tile, kind));
            vehicle.OrdersChanged();
            return CommandResult.Success;
        }

        public CommandResult RemoveOrder(IHasOrders vehicle, int index)
        {
            if (!HasOrder(vehicle, index)) return NoSuchOrder();
            vehicle.Orders.Remove(index);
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
            vehicle.Orders.All[index].Load = load;
            return CommandResult.Success;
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
            vehicle.Orders.All[index].Depot = choice;
            return CommandResult.Success;
        }

        /// <summary>Sends a road vehicle that an order stopped in a depot on its way again.</summary>
        public CommandResult StartVehicle(RoadVehicle vehicle)
        {
            if (!vehicle.Parked) return CommandResult.Fail("It is not stopped in a depot.");
            vehicle.Unpark();
            return CommandResult.Success;
        }

        private static bool HasOrder(IHasOrders vehicle, int index) =>
            vehicle != null && index >= 0 && index < vehicle.Orders.All.Count;

        private static CommandResult NoSuchOrder() => CommandResult.Fail("There is no such order.");

        private static void Changed(IHasOrders vehicle)
        {
            if (vehicle is RoadVehicle road) road.OrdersChanged();
        }
    }
}
