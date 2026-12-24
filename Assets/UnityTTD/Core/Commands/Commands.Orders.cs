namespace UnityTTD.Core
{
    // Moving orders and the choices they carry. A vehicle is named by its id, as for other orders.

    /// <summary>Adds a call and puts it before the order in this place.</summary>
    public sealed class InsertOrderCommand : Command
    {
        public int Vehicle;
        public int Index;
        public TileCoord Tile;

        public InsertOrderCommand()
        {
        }

        public InsertOrderCommand(int vehicle, int index, TileCoord tile)
        {
            Vehicle = vehicle;
            Index = index;
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v =>
        {
            int count = v.Orders.All.Count;
            if (Index < 0 || Index > count) return CommandResult.Fail("There is no such order.");
            var added = new AddOrderCommand(Vehicle, Tile) { Company = Company }.Run(game);
            if (!added.Ok || v.Orders.All.Count == count) return added;
            var moved = game.MoveOrder(v, count, Index);
            return moved.Ok ? added : moved;
        });
    }

    public sealed class MoveOrderCommand : Command
    {
        public int Vehicle;
        public int From;
        public int To;

        public MoveOrderCommand()
        {
        }

        public MoveOrderCommand(int vehicle, int from, int to)
        {
            Vehicle = vehicle;
            From = from;
            To = to;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => game.MoveOrder(v, From, To));
    }

    public sealed class AddNearestDepotOrderCommand : Command
    {
        public int Vehicle;

        public AddNearestDepotOrderCommand()
        {
        }

        public AddNearestDepotOrderCommand(int vehicle) => Vehicle = vehicle;

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, game.AddNearestDepotOrder);
    }

    public sealed class SetOrderRefitCommand : Command
    {
        public int Vehicle;
        public int Index;
        public string Cargo;

        public SetOrderRefitCommand()
        {
        }

        public SetOrderRefitCommand(int vehicle, int index, string cargo)
        {
            Vehicle = vehicle;
            Index = index;
            Cargo = cargo;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => game.SetOrderRefit(v, Index, Cargo));
    }

    public sealed class SetOrderCallsOnTheWayCommand : Command
    {
        public int Vehicle;
        public int Index;
        public bool Calls;

        public SetOrderCallsOnTheWayCommand()
        {
        }

        public SetOrderCallsOnTheWayCommand(int vehicle, int index, bool calls)
        {
            Vehicle = vehicle;
            Index = index;
            Calls = calls;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => game.SetOrderCallsOnTheWay(v, Index, Calls));
    }

    public sealed class SetOrderStopAtCommand : Command
    {
        public int Vehicle;
        public int Index;
        public PlatformStop StopAt;

        public SetOrderStopAtCommand()
        {
        }

        public SetOrderStopAtCommand(int vehicle, int index, PlatformStop stopAt)
        {
            Vehicle = vehicle;
            Index = index;
            StopAt = stopAt;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => game.SetOrderStopAt(v, Index, StopAt));
    }

    public sealed class SetOrderSpeedLimitCommand : Command
    {
        public int Vehicle;
        public int Index;
        public int Kmh;

        public SetOrderSpeedLimitCommand()
        {
        }

        public SetOrderSpeedLimitCommand(int vehicle, int index, int kmh)
        {
            Vehicle = vehicle;
            Index = index;
            Kmh = kmh;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => game.SetOrderSpeedLimit(v, Index, Kmh));
    }

    public sealed class SetTimetableStartCommand : Command
    {
        public int Vehicle;
        public int Days;

        public SetTimetableStartCommand()
        {
        }

        public SetTimetableStartCommand(int vehicle, int days)
        {
            Vehicle = vehicle;
            Days = days;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => game.SetTimetableStart(v, Days));
    }
}
