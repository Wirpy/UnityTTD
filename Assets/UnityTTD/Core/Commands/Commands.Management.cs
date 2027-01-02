using System.Collections.Generic;
using System;

namespace UnityTTD.Core
{
    // The commands for running a big company. A vehicle is named by its id, as for orders.

    /// <summary>A command about one of the company's vehicles.</summary>
    public abstract class FleetCommand : Command
    {
        public int Vehicle;

        protected FleetCommand()
        {
        }

        protected FleetCommand(IHasOrders vehicle)
        {
            Vehicle = IdOf(vehicle);
        }

        internal static int IdOf(IHasOrders vehicle) => Simulation.IdOf((IVehicle)vehicle);

        protected internal override CommandResult Run(Simulation game) =>
            VehicleCommand.OnVehicle(game, Vehicle, v => Run(game, (IVehicle)v));

        private protected abstract CommandResult Run(Simulation game, IVehicle vehicle);
    }

    public sealed class CloneVehicleCommand : FleetCommand
    {
        public CloneVehicleCommand()
        {
        }

        public bool Share;
        /// <summary>Whether the copy is to stand in a depot of the player's choosing, and which.</summary>
        public bool Into;
        public TileCoord Depot;

        public CloneVehicleCommand(IVehicle vehicle, bool share = false) : base((IHasOrders)vehicle)
        {
            Share = share;
        }

        public CloneVehicleCommand(IVehicle vehicle, bool share, TileCoord depot) : this(vehicle, share)
        {
            Into = true;
            Depot = depot;
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            game.CloneVehicle(vehicle, Share, Into ? Depot : (TileCoord?)null);
    }

    /// <summary>Buys a bus, truck or tram that waits in the depot for orders.</summary>
    public sealed class BuyRoadVehicleCommand : Command
    {
        public TileCoord Depot;
        public VehicleKind Kind;
        /// <summary>The name of the bus or truck to buy. Left out, the newest on sale.</summary>
        public string Model;
        /// <summary>What a truck is to carry.</summary>
        public string Cargo;

        public BuyRoadVehicleCommand()
        {
        }

        public BuyRoadVehicleCommand(TileCoord depot, VehicleKind kind, string model = null, string cargo = null)
        {
            Depot = depot;
            Kind = kind;
            Model = model;
            Cargo = cargo;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuyRoadVehicle(Depot, Kind, Model, Cargo);
    }

    public sealed class StartStopDepotCommand : Command
    {
        public TileCoord Depot;
        public bool Start;

        public StartStopDepotCommand()
        {
        }

        public StartStopDepotCommand(TileCoord depot, bool start)
        {
            Depot = depot;
            Start = start;
        }

        protected internal override CommandResult Run(Simulation game) => game.StartStopDepot(Depot, Start);
    }

    public sealed class SellDepotCommand : Command
    {
        public TileCoord Depot;

        public SellDepotCommand()
        {
        }

        public SellDepotCommand(TileCoord depot)
        {
            Depot = depot;
        }

        protected internal override CommandResult Run(Simulation game) => game.SellDepot(Depot);
    }

    public sealed class SellVehicleCommand : FleetCommand
    {
        public SellVehicleCommand()
        {
        }

        public SellVehicleCommand(IVehicle vehicle) : base((IHasOrders)vehicle)
        {
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) => game.SellVehicle(vehicle);
    }

    public sealed class SetGroupCommand : FleetCommand
    {
        public int Group;

        public SetGroupCommand()
        {
        }

        public SetGroupCommand(IVehicle vehicle, int group) : base((IHasOrders)vehicle)
        {
            Group = group;
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) => game.SetGroup(vehicle, Group);
    }

    public sealed class StartStopRoadVehicleCommand : FleetCommand
    {
        public StartStopRoadVehicleCommand()
        {
        }

        public StartStopRoadVehicleCommand(RoadVehicle vehicle) : base(vehicle)
        {
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            vehicle is RoadVehicle road ? game.StartStopVehicle(road) : CommandResult.Fail("That is not a road vehicle.");
    }

    public sealed class TurnRoadVehicleCommand : FleetCommand
    {
        public TurnRoadVehicleCommand()
        {
        }

        public TurnRoadVehicleCommand(RoadVehicle vehicle) : base(vehicle)
        {
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            vehicle is RoadVehicle road ? game.TurnVehicleRound(road) : CommandResult.Fail("That is not a road vehicle.");
    }

    public sealed class SendRoadVehicleToDepotCommand : FleetCommand
    {
        public SendRoadVehicleToDepotCommand()
        {
        }

        public SendRoadVehicleToDepotCommand(RoadVehicle vehicle) : base(vehicle)
        {
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            vehicle is RoadVehicle road ? game.SendVehicleToDepot(road) : CommandResult.Fail("That is not a road vehicle.");
    }

    public sealed class RenameVehicleCommand : FleetCommand
    {
        public string Name;

        public RenameVehicleCommand()
        {
        }

        public RenameVehicleCommand(IVehicle vehicle, string name) : base((IHasOrders)vehicle)
        {
            Name = name;
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) => game.RenameVehicle(vehicle, Name);
    }

    public sealed class SetServiceIntervalCommand : FleetCommand
    {
        /// <summary>Days, or percent where <see cref="Percent"/> is set.</summary>
        public int Days;
        public bool Percent;

        public SetServiceIntervalCommand()
        {
        }

        public SetServiceIntervalCommand(IVehicle vehicle, int days, bool percent = false) : base((IHasOrders)vehicle)
        {
            Days = days;
            Percent = percent;
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) => game.SetServiceInterval(vehicle, Days, Percent);
    }

    public sealed class AcceptOfferCommand : Command
    {
        public string Model;

        public AcceptOfferCommand()
        {
        }

        public AcceptOfferCommand(string model)
        {
            Model = model;
        }

        protected internal override CommandResult Run(Simulation game) => game.AcceptOffer(Model);
    }

    public sealed class RefitTruckCommand : FleetCommand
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

    public sealed class RefitTrainCommand : FleetCommand
    {
        /// <summary>The cargo of each car, an empty name for passengers.</summary>
        public List<string> Wagons;

        public RefitTrainCommand()
        {
        }

        public RefitTrainCommand(Train train, IEnumerable<string> wagons) : base(train)
        {
            Wagons = new List<string>(wagons);
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            vehicle is Train train ? game.RefitTrain(train, Wagons) : CommandResult.Fail("Only trains are refitted car by car.");
    }

    public sealed class CreateGroupCommand : Command
    {
        public VehicleKind Kind;
        public string Name;
        /// <summary>The group to make it inside, or 0.</summary>
        public int Parent;

        public CreateGroupCommand()
        {
        }

        public CreateGroupCommand(VehicleKind kind, string name = null, int parent = 0)
        {
            Parent = parent;
            Kind = kind;
            Name = name;
        }

        protected internal override CommandResult Run(Simulation game) =>
            Enum.IsDefined(typeof(VehicleKind), Kind) && (Name == null || Name.Length <= 30)
                ? game.CreateGroup(Kind, Name, Parent) : CommandResult.Fail("That group cannot be made.");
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

    /// <summary>Moves a group inside another, or with 0 to the top.</summary>
    public sealed class SetGroupParentCommand : Command
    {
        public int Group;
        public int Parent;

        public SetGroupParentCommand()
        {
        }

        public SetGroupParentCommand(int group, int parent)
        {
            Group = group;
            Parent = parent;
        }

        protected internal override CommandResult Run(Simulation game) => game.SetGroupParent(Group, Parent);
    }

    public sealed class SetGroupFlagCommand : Command
    {
        public int Group;
        public GroupFlag Flag;
        public bool On;

        public SetGroupFlagCommand()
        {
        }

        public SetGroupFlagCommand(int group, GroupFlag flag, bool on)
        {
            Group = group;
            Flag = flag;
            On = on;
        }

        protected internal override CommandResult Run(Simulation game) => game.SetGroupFlag(Group, Flag, On);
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
        /// <summary>What to call it; empty picks a name.</summary>
        public string Name = "";
        /// <summary>One more than the <see cref="RoadLayout"/> of its streets; 0 follows the game's setting.</summary>
        public int Layout;

        public FoundTownCommand()
        {
        }

        public FoundTownCommand(TileCoord tile, bool large, string name = "", int layout = 0)
        {
            Name = name;
            Layout = layout;
            Tile = tile;
            Large = large;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.FoundTown(Tile, Large, Name, Layout);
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

    /// <summary>Makes the vehicle share the orders of the one numbered Source.</summary>
    public sealed class ShareOrdersCommand : FleetCommand
    {
        public int Source;

        public ShareOrdersCommand()
        {
        }

        public ShareOrdersCommand(IHasOrders vehicle, IHasOrders source) : base(vehicle)
        {
            Source = IdOf(source);
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            VehicleCommand.OnVehicle(game, Source, source => game.ShareOrders((IHasOrders)vehicle, source));
    }

    /// <summary>Copies the orders of the vehicle numbered Source.</summary>
    public sealed class CopyOrdersCommand : FleetCommand
    {
        public int Source;

        public CopyOrdersCommand()
        {
        }

        public CopyOrdersCommand(IHasOrders vehicle, IHasOrders source) : base(vehicle)
        {
            Source = IdOf(source);
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            VehicleCommand.OnVehicle(game, Source, source => game.CopyOrders((IHasOrders)vehicle, source));
    }

    public sealed class StopSharingCommand : FleetCommand
    {

        public StopSharingCommand()
        {
        }

        public StopSharingCommand(IHasOrders vehicle) : base(vehicle)
        {
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            game.StopSharing((IHasOrders)vehicle);
    }

    public sealed class AddConditionalOrderCommand : FleetCommand
    {

        public AddConditionalOrderCommand()
        {
        }

        public AddConditionalOrderCommand(IHasOrders vehicle) : base(vehicle)
        {
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            game.AddConditionalOrder((IHasOrders)vehicle);
    }

    public sealed class SetOrderConditionCommand : FleetCommand
    {
        public int Index;
        public ConditionVariable Variable;
        public Comparator Compare;
        public int Value;
        public int JumpTo;

        public SetOrderConditionCommand()
        {
        }

        public SetOrderConditionCommand(IHasOrders vehicle, int index, ConditionVariable variable, Comparator compare, int value, int jumpTo) : base(vehicle)
        {
            Index = index;
            Variable = variable;
            Compare = compare;
            Value = value;
            JumpTo = jumpTo;
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            game.SetOrderCondition((IHasOrders)vehicle, Index, Variable, Compare, Value, JumpTo);
    }

    public sealed class SetTimetableCommand : FleetCommand
    {
        public int Index;
        public int WaitDays;
        public int TravelDays;

        public SetTimetableCommand()
        {
        }

        public SetTimetableCommand(IHasOrders vehicle, int index, int waitDays, int travelDays) : base(vehicle)
        {
            Index = index;
            WaitDays = waitDays;
            TravelDays = travelDays;
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            game.SetTimetable((IHasOrders)vehicle, Index, WaitDays, TravelDays);
    }

    public sealed class AutofillTimetableCommand : FleetCommand
    {
        public bool On;

        public AutofillTimetableCommand()
        {
        }

        public AutofillTimetableCommand(IHasOrders vehicle, bool on) : base(vehicle)
        {
            On = on;
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            game.AutofillTimetable((IHasOrders)vehicle, On);
    }

    public sealed class ResetLatenessCommand : FleetCommand
    {

        public ResetLatenessCommand()
        {
        }

        public ResetLatenessCommand(IHasOrders vehicle) : base(vehicle)
        {
        }

        private protected override CommandResult Run(Simulation game, IVehicle vehicle) =>
            game.ResetLateness((IHasOrders)vehicle);
    }
}
