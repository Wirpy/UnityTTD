namespace UnityTTD.Core
{
    /// <summary>Sending a vehicle to be serviced, after which it carries on with its orders.</summary>
    public partial class Simulation
    {
        public static int VehicleId(IVehicle vehicle) => IdOf(vehicle);

        public CommandResult SendToService(IHasOrders vehicle)
        {
            if (vehicle is Train train)
            {
                var sent = SendToDepot(train);
                if (sent.Ok) train.Servicing = true;
                return sent;
            }
            if (vehicle is Craft craft)
            {
                if (craft.State == CraftState.InDepot) return CommandResult.Fail("It is in a depot already.");
                var sent = SendToHome(craft);
                if (sent.Ok) craft.Servicing = true;
                return sent;
            }
            var road = (RoadVehicle)vehicle;
            if (!road.CanBeCalledIn) return CommandResult.Fail("It cannot turn to a depot just now.");
            var way = WayToDepot(road, out var fraction);
            if (way == null) return CommandResult.Fail("No depot can be reached.");
            road.GoForService(way, fraction);
            return CommandResult.Success;
        }
    }
}
