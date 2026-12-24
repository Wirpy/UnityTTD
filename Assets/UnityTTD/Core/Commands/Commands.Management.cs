using System;

namespace UnityTTD.Core
{
    // The commands for running a big company. A vehicle is named by its kind and number, which
    // are its own company's.

    /// <summary>A command about one of the company's vehicles.</summary>
    public abstract class VehicleCommand : Command
    {
        public VehicleKind Kind;
        public int Number;

        protected VehicleCommand()
        {
        }

        protected VehicleCommand(IVehicle vehicle)
        {
            Kind = vehicle.Kind;
            Number = vehicle.Number;
        }

        protected internal override CommandResult Run(Simulation game)
        {
            var vehicle = game.VehicleNumbered(Kind, Number);
            return vehicle == null ? CommandResult.Fail("That vehicle is gone.") : Run(game, vehicle);
        }

        private protected abstract CommandResult Run(Simulation game, IVehicle vehicle);
    }

    public sealed class CloneVehicleCommand : VehicleCommand
    {
        public CloneVehicleCommand()
        {
        }

        public CloneVehicleCommand(IVehicle vehicle) : base(vehicle)
        {
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) => game.CloneVehicle(vehicle);
    }

    public sealed class SellVehicleCommand : VehicleCommand
    {
        public SellVehicleCommand()
        {
        }

        public SellVehicleCommand(IVehicle vehicle) : base(vehicle)
        {
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) => game.SellVehicle(vehicle);
    }

    public sealed class SetGroupCommand : VehicleCommand
    {
        public int Group;

        public SetGroupCommand()
        {
        }

        public SetGroupCommand(IVehicle vehicle, int group) : base(vehicle)
        {
            Group = group;
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) => game.SetGroup(vehicle, Group);
    }

    public sealed class RefitTruckCommand : VehicleCommand
    {
        public string Cargo;

        public RefitTruckCommand()
        {
        }

        public RefitTruckCommand(Truck truck, string cargo) : base(truck)
        {
            Cargo = cargo;
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            vehicle is Truck truck ? game.RefitTruck(truck, Cargo) : CommandResult.Fail("Only trucks can be refitted.");
    }

    public sealed class CreateGroupCommand : Command
    {
        public VehicleKind Kind;
        public string Name;

        public CreateGroupCommand()
        {
        }

        public CreateGroupCommand(VehicleKind kind, string name = null)
        {
            Kind = kind;
            Name = name;
        }

        protected internal override CommandResult Run(Simulation game) =>
            Enum.IsDefined(typeof(VehicleKind), Kind) && (Name == null || Name.Length <= 30)
                ? game.CreateGroup(Kind, Name) : CommandResult.Fail("That group cannot be made.");
    }

    public sealed class RenameGroupCommand : Command
    {
        public int Group;
        public string Name;

        public RenameGroupCommand()
        {
        }

        public RenameGroupCommand(int group, string name)
        {
            Group = group;
            Name = name;
        }

        protected internal override CommandResult Run(Simulation game) =>
            Name != null && Name.Length <= 30 ? game.RenameGroup(Group, Name) : CommandResult.Fail("Pick a shorter name.");
    }

    public sealed class DeleteGroupCommand : Command
    {
        public int Group;

        public DeleteGroupCommand()
        {
        }

        public DeleteGroupCommand(int group)
        {
            Group = group;
        }

        protected internal override CommandResult Run(Simulation game) => game.DeleteGroup(Group);
    }

    /// <summary>Replacing an engine with itself removes the rule.</summary>
    public sealed class SetReplacementCommand : Command
    {
        public string From;
        public string To;
        public int Group;

        public SetReplacementCommand()
        {
        }

        public SetReplacementCommand(string from, string to, int group)
        {
            From = from;
            To = to;
            Group = group;
        }

        protected internal override CommandResult Run(Simulation game) => game.SetReplacement(From, To, Group);
    }

    public sealed class TownActionCommand : Command
    {
        /// <summary>The town's place in the list.</summary>
        public int Town;
        public TownAction Action;

        public TownActionCommand()
        {
        }

        public TownActionCommand(int town, TownAction action)
        {
            Town = town;
            Action = action;
        }

        protected internal override CommandResult Run(Simulation game) =>
            Town >= 0 && Town < game.Towns.Count && Enum.IsDefined(typeof(TownAction), Action)
                ? game.DoTownAction(game.Towns[Town], Action) : CommandResult.Fail("There is no such town or action.");
    }

    public sealed class FoundTownCommand : Command
    {
        public TileCoord Tile;
        public bool Large;

        public FoundTownCommand()
        {
        }

        public FoundTownCommand(TileCoord tile, bool large)
        {
            Tile = tile;
            Large = large;
        }

        protected internal override CommandResult Run(Simulation game) => game.FoundTown(Tile, Large);
    }

    public sealed class FundIndustryCommand : Command
    {
        public string Industry;
        /// <summary>Where to build it. Not used for one that is prospected for.</summary>
        public TileCoord Tile;

        public FundIndustryCommand()
        {
        }

        public FundIndustryCommand(string industry, TileCoord tile = default)
        {
            Industry = industry;
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game)
        {
            var type = Array.Find(game.Cargo.Content.industries, t => t.id == Industry);
            return type == null ? CommandResult.Fail("There is no such industry.") : game.FundIndustry(type, Tile);
        }
    }

    public sealed class SetRuleCommand : Command
    {
        public GameRule Rule;
        public int Value;

        public SetRuleCommand()
        {
        }

        public SetRuleCommand(GameRule rule, int value)
        {
            Rule = rule;
            Value = value;
        }

        protected internal override CommandResult Run(Simulation game) =>
            Enum.IsDefined(typeof(GameRule), Rule) ? game.SetRule(Rule, Value) : CommandResult.Fail("There is no such rule.");
    }
}
