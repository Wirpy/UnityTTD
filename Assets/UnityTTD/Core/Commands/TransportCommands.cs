using System;

namespace UnityTTD.Core
{
    // What a player can do with trams, ships and aircraft. See Command for how to add one.

    /// <summary>For commands that only need a tile.</summary>
    public abstract class TileCommand : Command
    {
        public TileCoord Tile;

        protected TileCommand()
        {
        }

        protected TileCommand(TileCoord tile) => Tile = tile;
    }

    public sealed class BuildTramCommand : TileCommand
    {
        public BuildTramCommand() { }
        public BuildTramCommand(TileCoord tile) : base(tile) { }
        protected internal override CommandResult Run(Simulation game) => game.BuildTram(Tile);
    }

    public sealed class RemoveTramCommand : TileCommand
    {
        public RemoveTramCommand() { }
        public RemoveTramCommand(TileCoord tile) : base(tile) { }
        protected internal override CommandResult Run(Simulation game) => game.RemoveTram(Tile);
    }

    public sealed class BuildTramDepotCommand : TileCommand
    {
        public BuildTramDepotCommand() { }
        public BuildTramDepotCommand(TileCoord tile) : base(tile) { }
        protected internal override CommandResult Run(Simulation game) => game.BuildTramDepot(Tile);
    }

    public sealed class BuildCanalCommand : TileCommand
    {
        public BuildCanalCommand() { }
        public BuildCanalCommand(TileCoord tile) : base(tile) { }
        protected internal override CommandResult Run(Simulation game) => game.BuildCanal(Tile);
    }

    public sealed class BuildLockCommand : TileCommand
    {
        public BuildLockCommand() { }
        public BuildLockCommand(TileCoord tile) : base(tile) { }
        protected internal override CommandResult Run(Simulation game) => game.BuildLock(Tile);
    }

    public sealed class BuildDockCommand : TileCommand
    {
        public BuildDockCommand() { }
        public BuildDockCommand(TileCoord tile) : base(tile) { }
        protected internal override CommandResult Run(Simulation game) => game.BuildDock(Tile);
    }

    public sealed class BuildShipDepotCommand : TileCommand
    {
        public BuildShipDepotCommand() { }
        public BuildShipDepotCommand(TileCoord tile) : base(tile) { }
        protected internal override CommandResult Run(Simulation game) => game.BuildShipDepot(Tile);
    }

    public sealed class BuildBuoyCommand : TileCommand
    {
        public BuildBuoyCommand() { }
        public BuildBuoyCommand(TileCoord tile) : base(tile) { }
        protected internal override CommandResult Run(Simulation game) => game.BuildBuoy(Tile);
    }

    public sealed class RemoveWaterWorkCommand : TileCommand
    {
        public RemoveWaterWorkCommand() { }
        public RemoveWaterWorkCommand(TileCoord tile) : base(tile) { }
        protected internal override CommandResult Run(Simulation game) => game.RemoveWaterWork(Tile);
    }

    public sealed class RemoveAirportCommand : TileCommand
    {
        public RemoveAirportCommand() { }
        public RemoveAirportCommand(TileCoord tile) : base(tile) { }
        protected internal override CommandResult Run(Simulation game) => game.RemoveAirport(Tile);
    }

    /// <summary>Closes an airport to incoming aircraft, or opens it again.</summary>
    public sealed class SetAirportClosedCommand : TileCommand
    {
        public bool Closed;

        public SetAirportClosedCommand() { }
        public SetAirportClosedCommand(TileCoord tile, bool closed) : base(tile) => Closed = closed;
        protected internal override CommandResult Run(Simulation game) => game.SetAirportClosed(Tile, Closed);
    }

    public sealed class BuildAirportCommand : Command
    {
        public TileCoord Corner;
        public string Type;

        public BuildAirportCommand()
        {
        }

        public BuildAirportCommand(TileCoord corner, string type)
        {
            Corner = corner;
            Type = type;
        }

        protected internal override CommandResult Run(Simulation game)
        {
            var type = AirportType.Get(Type);
            return type == null ? CommandResult.Fail("There is no such airport.") : game.BuildAirport(Corner, type);
        }
    }

    public sealed class BuyTramCommand : Command
    {
        public TileCoord From;
        public TileCoord To;

        public BuyTramCommand()
        {
        }

        public BuyTramCommand(TileCoord from, TileCoord to)
        {
            From = from;
            To = to;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuyTram(game.StopAt(From), game.StopAt(To));
    }

    public sealed class SellTramCommand : Command
    {
        protected internal override CommandResult Run(Simulation game) => game.SellTram();
    }

    /// <summary>Buys a ship in a ship depot or an aircraft in an airport's hangar.</summary>
    public sealed class BuyCraftCommand : Command
    {
        public bool Ship;
        public TileCoord Tile;
        public string Type;
        /// <summary>The cargo to fit it for; empty for passengers.</summary>
        public string Cargo;

        public BuyCraftCommand()
        {
        }

        public BuyCraftCommand(bool ship, TileCoord tile, string type, string cargo)
        {
            Ship = ship;
            Tile = tile;
            Type = type;
            Cargo = cargo;
        }

        protected internal override CommandResult Run(Simulation game)
        {
            var type = Array.Find(Ship ? game.Settings.ships : game.Settings.planes, t => t.name == Type);
            if (type == null) return CommandResult.Fail("There is no such vehicle.");
            var cargo = string.IsNullOrEmpty(Cargo) ? null : Cargo;
            return Ship ? game.BuyShip(Tile, type, cargo) : game.BuyAircraft(Tile, type, cargo);
        }
    }

    /// <summary>For commands about one ship or aircraft, named by its id.</summary>
    public abstract class CraftCommand : Command
    {
        public int Id;

        protected CraftCommand()
        {
        }

        protected CraftCommand(int id) => Id = id;

        protected internal override CommandResult Run(Simulation game)
        {
            var craft = (Craft)game.ShipWithId(Id) ?? game.AircraftWithId(Id);
            if (craft == null) return CommandResult.Fail("That vehicle is gone.");
            if (craft.Owner != game.Company.Id) return game.NotYours(craft.Owner);
            return Run(game, craft);
        }

        private protected abstract CommandResult Run(Simulation game, Craft craft);
    }

    /// <summary>Fits a ship or aircraft in its depot for another cargo, or an empty name for passengers.</summary>
    public sealed class RefitCraftCommand : CraftCommand
    {
        public string Cargo;

        public RefitCraftCommand() { }
        public RefitCraftCommand(int id, string cargo) : base(id) => Cargo = cargo ?? "";
        private protected override CommandResult Run(Simulation game, Craft craft) => game.RefitCraftInDepot(craft, Cargo);
    }

    public sealed class SellCraftCommand : CraftCommand
    {
        public SellCraftCommand() { }
        public SellCraftCommand(int id) : base(id) { }

        private protected override CommandResult Run(Simulation game, Craft craft) =>
            craft is Ship ship ? game.SellShip(ship) : game.SellAircraft((Aircraft)craft);
    }

    public sealed class StartStopCraftCommand : CraftCommand
    {
        public StartStopCraftCommand() { }
        public StartStopCraftCommand(int id) : base(id) { }

        private protected override CommandResult Run(Simulation game, Craft craft) =>
            craft is Ship ship ? game.StartStopShip(ship) : game.StartStopAircraft((Aircraft)craft);
    }

    public sealed class SendCraftToDepotCommand : CraftCommand
    {
        public SendCraftToDepotCommand() { }
        public SendCraftToDepotCommand(int id) : base(id) { }

        private protected override CommandResult Run(Simulation game, Craft craft) =>
            craft is Ship ship ? game.SendShipToDepot(ship) : game.SendAircraftToHangar((Aircraft)craft);
    }

    public sealed class AddCraftOrderCommand : CraftCommand
    {
        public TileCoord Tile;

        public AddCraftOrderCommand() { }
        public AddCraftOrderCommand(int id, TileCoord tile) : base(id) => Tile = tile;

        private protected override CommandResult Run(Simulation game, Craft craft) =>
            !game.Map.Contains(Tile) ? CommandResult.Fail("That is outside the map.")
            : craft is Ship ship ? game.AddShipOrder(ship, Tile) : game.AddAircraftOrder((Aircraft)craft, Tile);
    }

    public sealed class RemoveCraftOrderCommand : CraftCommand
    {
        public int Index;

        public RemoveCraftOrderCommand() { }
        public RemoveCraftOrderCommand(int id, int index) : base(id) => Index = index;

        private protected override CommandResult Run(Simulation game, Craft craft)
        {
            return game.RemoveOrder(craft, Index);
        }
    }

    public sealed class SetCraftFullLoadCommand : CraftCommand
    {
        public int Index;
        public bool FullLoad;

        public SetCraftFullLoadCommand() { }

        public SetCraftFullLoadCommand(int id, int index, bool fullLoad) : base(id)
        {
            Index = index;
            FullLoad = fullLoad;
        }

        private protected override CommandResult Run(Simulation game, Craft craft)
        {
            if (Index < 0 || Index >= craft.Orders.All.Count) return CommandResult.Fail("There is no such order.");
            craft.Orders.All[Index].FullLoad = FullLoad;
            return CommandResult.Success;
        }
    }
}
