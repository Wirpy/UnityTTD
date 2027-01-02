using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    // One class for each thing a player can do. See Command for how to add one.

    public sealed class BuildRoadCommand : Command
    {
        public TileCoord Tile;

        public BuildRoadCommand()
        {
        }

        public BuildRoadCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.BuildRoad(Tile);
    }

    public sealed class RemoveRoadCommand : Command
    {
        public TileCoord Tile;

        public RemoveRoadCommand()
        {
        }

        public RemoveRoadCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.RemoveRoad(Tile);
    }

    public sealed class BuildStopCommand : Command
    {
        public TileCoord Tile;
        /// <summary>For a bay, the side to open onto if there is road there, as a Side; -1 for any.</summary>
        public int Door = -1;

        public BuildStopCommand()
        {
        }

        public BuildStopCommand(TileCoord tile, Side? door = null)
        {
            Tile = tile;
            if (door.HasValue) Door = (int)door.Value;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildStop(Tile, Door < 0 ? (Side?)null : (Side)Door);
    }

    public sealed class BuildTruckStopCommand : Command
    {
        public TileCoord Tile;
        /// <summary>As for a bus stop.</summary>
        public int Door = -1;

        public BuildTruckStopCommand()
        {
        }

        public BuildTruckStopCommand(TileCoord tile, Side? door = null)
        {
            Tile = tile;
            if (door.HasValue) Door = (int)door.Value;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildTruckStop(Tile, Door < 0 ? (Side?)null : (Side)Door);
    }

    public sealed class BuildRoadDepotCommand : Command
    {
        public TileCoord Tile;

        public BuildRoadDepotCommand()
        {
        }

        public BuildRoadDepotCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildRoadDepot(Tile);
    }

    public sealed class BuildRailCommand : Command
    {
        public TileCoord Tile;
        public TrackPieces Piece;
        public RailType Rail;

        public BuildRailCommand()
        {
        }

        public BuildRailCommand(TileCoord tile, TrackPieces piece, RailType rail = RailType.Rail)
        {
            Tile = tile;
            Piece = piece;
            Rail = rail;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildRail(Tile, Piece, Rail);
    }

    public sealed class BuildRailLineCommand : Command
    {
        public List<TileCoord> Tiles;
        public RailType Rail;

        public BuildRailLineCommand()
        {
        }

        public BuildRailLineCommand(List<TileCoord> tiles, RailType rail = RailType.Rail)
        {
            Tiles = tiles;
            Rail = rail;
        }

        protected internal override CommandResult Run(Simulation game) => game.TilesOk(Tiles) ? game.BuildRailLine(Tiles, Rail) : CommandResult.Fail("Drag from tile to tile.");

        internal override List<TileCoord> Trouble(Simulation game)
        {
            if (!game.TilesOk(Tiles)) return null;
            var plan = game.PlanRailLine(Tiles);
            return game.TroubleAlong(plan.ConvertAll(p => p.Tile), plan.ConvertAll(p => p.Piece), Rail);
        }
    }

    public sealed class RemoveRailCommand : Command
    {
        public TileCoord Tile;

        public RemoveRailCommand()
        {
        }

        public RemoveRailCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.RemoveRail(Tile);
    }

    public sealed class BuildCurveCommand : Command
    {
        public TileCoord Start;
        public Side Heading;
        public bool Left;
        public int Size;
        public RailType Rail;

        public BuildCurveCommand()
        {
        }

        public BuildCurveCommand(TileCoord start, Side heading, bool left, int size, RailType rail = RailType.Rail)
        {
            Start = start;
            Heading = heading;
            Left = left;
            Size = size;
            Rail = rail;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildCurve(Start, Heading, Left, Size, Rail);
    }

    public sealed class BuildSBendCommand : Command
    {
        public TileCoord Start;
        public Side Heading;
        public bool Left;
        public int Length;
        public RailType Rail;

        public BuildSBendCommand()
        {
        }

        public BuildSBendCommand(TileCoord start, Side heading, bool left, int length, RailType rail = RailType.Rail)
        {
            Start = start;
            Heading = heading;
            Left = left;
            Length = length;
            Rail = rail;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildSBend(Start, Heading, Left, Length, Rail);
    }

    public sealed class BuildCurveByDragCommand : Command
    {
        public List<TileCoord> Tiles;
        public RailType Rail;

        public BuildCurveByDragCommand()
        {
        }

        /// <summary>Bends it the other way round.</summary>
        public bool Flip;

        public BuildCurveByDragCommand(List<TileCoord> tiles, RailType rail = RailType.Rail, bool flip = false)
        {
            Tiles = tiles;
            Rail = rail;
            Flip = flip;
        }

        protected internal override CommandResult Run(Simulation game) => game.TilesOk(Tiles) ? game.BuildCurveByDrag(Tiles, Rail, Flip) : CommandResult.Fail("Drag from tile to tile.");

        internal override List<TileCoord> Trouble(Simulation game) => game.TilesOk(Tiles) ? game.CurveTrouble(Tiles, Flip, Rail) : null;
    }

    public sealed class BuildFreeTrackCommand : Command
    {
        public List<TileCoord> Tiles;
        public int Climb;
        public RailType Rail;

        public BuildFreeTrackCommand()
        {
        }

        public BuildFreeTrackCommand(List<TileCoord> tiles, int climb, RailType rail = RailType.Rail)
        {
            Tiles = tiles;
            Climb = climb;
            Rail = rail;
        }

        protected internal override CommandResult Run(Simulation game) => game.TilesOk(Tiles) ? game.BuildFreeTrack(Tiles, Climb, Rail) : CommandResult.Fail("Drag from tile to tile.");
    }

    public sealed class RemoveFreeTrackCommand : Command
    {
        public TileCoord Tile;
        public TrackPieces Piece;
        public int HeightA;
        public int HeightB;

        public RemoveFreeTrackCommand()
        {
        }

        public RemoveFreeTrackCommand(TileCoord tile, TrackPieces piece, int heightA, int heightB)
        {
            Tile = tile;
            Piece = piece;
            HeightA = heightA;
            HeightB = heightB;
        }

        protected internal override CommandResult Run(Simulation game) => game.RemoveFreeTrack(Tile, Piece, HeightA, HeightB);
    }

    public sealed class BuildFreeRoadCommand : Command
    {
        public List<TileCoord> Tiles;
        public int Climb;

        public BuildFreeRoadCommand()
        {
        }

        public BuildFreeRoadCommand(List<TileCoord> tiles, int climb)
        {
            Tiles = tiles;
            Climb = climb;
        }

        protected internal override CommandResult Run(Simulation game) => game.TilesOk(Tiles) ? game.BuildFreeRoad(Tiles, Climb) : CommandResult.Fail("Drag from tile to tile.");
    }

    public sealed class RemoveFreeRoadCommand : Command
    {
        public TileCoord Tile;
        public TrackPieces Piece;
        public int HeightA;
        public int HeightB;

        public RemoveFreeRoadCommand()
        {
        }

        public RemoveFreeRoadCommand(TileCoord tile, TrackPieces piece, int heightA, int heightB)
        {
            Tile = tile;
            Piece = piece;
            HeightA = heightA;
            HeightB = heightB;
        }

        protected internal override CommandResult Run(Simulation game) => game.RemoveFreeRoad(Tile, Piece, HeightA, HeightB);
    }

    public sealed class BuildRailStationCommand : Command
    {
        public TileCoord From;
        public TileCoord To;
        public RailType Rail;
        /// <summary>Put the platforms on track in a tunnel, rather than on the ground above it.</summary>
        public bool Tunnel;
        /// <summary>The way the platforms run, or None to take it from the shape of the rectangle.</summary>
        public TrackPieces Axis;

        public BuildRailStationCommand()
        {
        }

        public BuildRailStationCommand(TileCoord from, TileCoord to, RailType rail = RailType.Rail, bool tunnel = false,
            TrackPieces axis = TrackPieces.None)
        {
            From = from;
            To = to;
            Rail = rail;
            Tunnel = tunnel;
            Axis = axis;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildRailStation(From, To, Rail, Tunnel, Axis);
    }

    public sealed class BuildRailDepotCommand : Command
    {
        public TileCoord Tile;
        public RailType Rail;
        /// <summary>The side the depot opens to, as a Side; -1 to let it find the track.</summary>
        public int Door = -1;

        public BuildRailDepotCommand()
        {
        }

        public BuildRailDepotCommand(TileCoord tile, RailType rail = RailType.Rail, Side? door = null)
        {
            Tile = tile;
            Rail = rail;
            if (door.HasValue) Door = (int)door.Value;
        }

        protected internal override CommandResult Run(Simulation game) =>
            game.BuildDepot(Tile, Rail, Door < 0 || Door > 3 ? (Side?)null : (Side)Door);
    }

    public sealed class BuildSignalCommand : Command
    {
        public TileCoord Tile;
        public SignalType Type;

        public BuildSignalCommand()
        {
        }

        /// <summary>A side the track meant goes to, where a tile has two, or -1.</summary>
        public int Toward = -1;
        public SignalLook Look;

        public BuildSignalCommand(TileCoord tile, SignalType type = SignalType.Path, Side? toward = null, SignalLook look = SignalLook.ByYear)
        {
            Tile = tile;
            Type = type;
            Toward = toward.HasValue ? (int)toward.Value : -1;
            Look = look;
        }

        protected internal override CommandResult Run(Simulation game) =>
            game.BuildSignal(Tile, Type, Toward >= 0 && Toward < 4 ? (Side)Toward : (Side?)null, Look);
    }

    public sealed class BuildBridgeCommand : Command
    {
        public TileCoord From;
        public TileCoord To;
        public bool Road;
        public RailType Rail;
        public BridgeKind Kind;

        public BuildBridgeCommand()
        {
        }

        public BuildBridgeCommand(TileCoord from, TileCoord to, bool road, RailType rail = RailType.Rail)
        {
            From = from;
            To = to;
            Road = road;
            Rail = rail;
        }

        public BuildBridgeCommand(TileCoord from, TileCoord to, bool road, BridgeKind kind, RailType rail = RailType.Rail)
            : this(from, to, road, rail)
        {
            Kind = kind;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.BuildBridge(From, To, Road, Rail, Kind);
    }

    public sealed class BuildTunnelCommand : Command
    {
        public TileCoord From;
        public bool Road;
        public RailType Rail;

        public BuildTunnelCommand()
        {
        }

        public BuildTunnelCommand(TileCoord from, bool road, RailType rail = RailType.Rail)
        {
            From = from;
            Road = road;
            Rail = rail;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.BuildTunnel(From, Road, Rail);
    }

    public sealed class ChangeHeightCommand : Command
    {
        public int X;
        public int Y;
        public int Change;

        public ChangeHeightCommand()
        {
        }

        public ChangeHeightCommand(int x, int y, int change)
        {
            X = x;
            Y = y;
            Change = change;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.ChangeHeight(X, Y, Change);
    }

    public sealed class DemolishHouseCommand : Command
    {
        public TileCoord Tile;

        public DemolishHouseCommand()
        {
        }

        public DemolishHouseCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.DemolishHouse(Tile);
    }

    public sealed class BuyBusCommand : Command
    {
        public TileCoord From;
        public TileCoord To;
        /// <summary>The name of the bus to buy. Left out, the newest on sale.</summary>
        public string Model;

        public BuyBusCommand()
        {
        }

        public BuyBusCommand(TileCoord from, TileCoord to, string model = null)
        {
            Model = model;
            From = from;
            To = to;
        }

        protected internal override CommandResult Run(Simulation game) => 
            !string.IsNullOrEmpty(Model) && game.RoadType(Model) == null ? CommandResult.Fail("There is no such bus.")
            : game.BuyBus(game.StopAt(From), game.StopAt(To), string.IsNullOrEmpty(Model) ? null : game.RoadType(Model));
    }

    public sealed class BuyTruckCommand : Command
    {
        public TileCoord From;
        public TileCoord To;
        public bool FullLoad;
        /// <summary>Which cargo to carry. Left out, the first one the two stops can trade.</summary>
        public string Cargo;
        /// <summary>The name of the truck to buy. Left out, the newest on sale.</summary>
        public string Model;

        public BuyTruckCommand()
        {
        }

        public BuyTruckCommand(TileCoord from, TileCoord to, bool fullLoad, string cargo = null, string model = null)
        {
            Model = model;
            Cargo = cargo;
            From = from;
            To = to;
            FullLoad = fullLoad;
        }

        protected internal override CommandResult Run(Simulation game) => 
            !string.IsNullOrEmpty(Model) && game.RoadType(Model) == null ? CommandResult.Fail("There is no such truck.")
            : game.BuyTruck(game.TruckStopAt(From), game.TruckStopAt(To), FullLoad,
                string.IsNullOrEmpty(Cargo) ? null : Cargo, string.IsNullOrEmpty(Model) ? null : game.RoadType(Model));
    }

    public sealed class SellBusCommand : Command
    {
        protected internal override CommandResult Run(Simulation game) => game.SellBus();
    }

    public sealed class SellTruckCommand : Command
    {
        protected internal override CommandResult Run(Simulation game) => game.SellTruck();
    }

    public sealed class BuyTrainCommand : Command
    {
        public TileCoord Depot;
        public string Engine;
        public int Carriages;
        /// <summary>The cargo of each car, an empty name for passengers. Left empty, all are passenger carriages.</summary>
        public List<string> Wagons;

        public BuyTrainCommand()
        {
        }

        public BuyTrainCommand(TileCoord depot, string engine, int carriages)
        {
            Depot = depot;
            Engine = engine;
            Carriages = carriages;
        }

        public BuyTrainCommand(TileCoord depot, string engine, IEnumerable<string> wagons)
        {
            Depot = depot;
            Engine = engine;
            Wagons = new List<string>(wagons);
        }

        protected internal override CommandResult Run(Simulation game)
        {
            var engine = Array.Find(game.Settings.engines, e => e.name == Engine);
            return Wagons != null && Wagons.Count > 0 ? game.BuyTrain(Depot, engine, Wagons) : game.BuyTrain(Depot, engine, Carriages);
        }
    }

    /// <summary>Buys a carriage or wagon, onto a train or, with no train, loose into a depot.</summary>
    public sealed class BuyWagonCommand : Command
    {
        public TileCoord Depot;
        /// <summary>Empty for a passenger carriage.</summary>
        public string Cargo;
        public int Train;

        public BuyWagonCommand()
        {
        }

        public BuyWagonCommand(TileCoord depot, string cargo, int train = 0)
        {
            Depot = depot;
            Cargo = cargo;
            Train = train;
        }

        protected internal override CommandResult Run(Simulation game) => Train == 0
            ? game.BuyLooseWagon(Depot, Cargo)
            : TrainCommand.OnTrain(game, Train, t => game.BuyWagon(t, Cargo));
    }

    /// <summary>Buys a further engine onto the end of a train.</summary>
    public sealed class BuyExtraEngineCommand : Command
    {
        public int Train;
        public string Engine;

        public BuyExtraEngineCommand()
        {
        }

        public BuyExtraEngineCommand(int train, string engine)
        {
            Train = train;
            Engine = engine;
        }

        protected internal override CommandResult Run(Simulation game) => TrainCommand.OnTrain(game, Train,
            t => game.BuyExtraEngine(t, Array.Find(game.Settings.engines, e => e.name == Engine)));
    }

    /// <summary>Moves one vehicle to another place in its train; 0 is the front.</summary>
    public sealed class MoveVehicleCommand : Command
    {
        public int Train, From, To;

        public MoveVehicleCommand()
        {
        }

        public MoveVehicleCommand(int train, int from, int to)
        {
            Train = train;
            From = from;
            To = to;
        }

        protected internal override CommandResult Run(Simulation game) =>
            TrainCommand.OnTrain(game, Train, t => game.MoveVehicle(t, From, To));
    }

    /// <summary>Takes a vehicle off a train, or with Chain it and all behind it.</summary>
    public sealed class DetachVehiclesCommand : Command
    {
        public int Train, Index;
        public bool Chain;

        public DetachVehiclesCommand()
        {
        }

        public DetachVehiclesCommand(int train, int index, bool chain = false)
        {
            Train = train;
            Index = index;
            Chain = chain;
        }

        protected internal override CommandResult Run(Simulation game) =>
            TrainCommand.OnTrain(game, Train, t => game.DetachVehicles(t, Index, Chain));
    }

    /// <summary>Moves vehicles between trains in a depot; 0 stands for the loose ones there.</summary>
    public sealed class TransferVehiclesCommand : Command
    {
        public TileCoord Depot;
        public int From, Index, To, At;
        public bool Chain;

        public TransferVehiclesCommand()
        {
        }

        public TransferVehiclesCommand(TileCoord depot, int from, int index, bool chain, int to, int at)
        {
            Depot = depot;
            From = from;
            Index = index;
            Chain = chain;
            To = to;
            At = at;
        }

        protected internal override CommandResult Run(Simulation game)
        {
            if (From == 0) return Onto(game, null);
            return TrainCommand.OnTrain(game, From, from => Onto(game, from));
        }

        private CommandResult Onto(Simulation game, Train from) => To == 0
            ? game.TransferVehicles(Depot, from, Index, Chain, null, 0)
            : TrainCommand.OnTrain(game, To, to => game.TransferVehicles(Depot, from, Index, Chain, to, At));
    }

    public sealed class SellVehiclesOfTrainCommand : Command
    {
        public int Train, Index;
        public bool Chain;

        public SellVehiclesOfTrainCommand()
        {
        }

        public SellVehiclesOfTrainCommand(int train, int index, bool chain = false)
        {
            Train = train;
            Index = index;
            Chain = chain;
        }

        protected internal override CommandResult Run(Simulation game) =>
            TrainCommand.OnTrain(game, Train, t => game.SellVehiclesOfTrain(t, Index, Chain));
    }

    /// <summary>Puts a loose vehicle on the end of a train, or with All every one in its depot.</summary>
    public sealed class AttachLooseCommand : Command
    {
        public int Train, Index;
        public bool All;

        public AttachLooseCommand()
        {
        }

        public AttachLooseCommand(int train, int index, bool all = false)
        {
            Train = train;
            Index = index;
            All = all;
        }

        protected internal override CommandResult Run(Simulation game) =>
            TrainCommand.OnTrain(game, Train, t => game.AttachLoose(t, Index, All));
    }

    /// <summary>Puts the whole of another train in the same depot on the end of this one.</summary>
    public sealed class JoinTrainsCommand : Command
    {
        public int Train, Other;

        public JoinTrainsCommand()
        {
        }

        public JoinTrainsCommand(int train, int other)
        {
            Train = train;
            Other = other;
        }

        protected internal override CommandResult Run(Simulation game) =>
            TrainCommand.OnTrain(game, Train, t => TrainCommand.OnTrain(game, Other, o => game.JoinTrains(t, o)));
    }

    public sealed class SellLooseCommand : Command
    {
        public TileCoord Depot;
        public int Index;
        public bool All;

        public SellLooseCommand()
        {
        }

        public SellLooseCommand(TileCoord depot, int index, bool all = false)
        {
            Depot = depot;
            Index = index;
            All = all;
        }

        protected internal override CommandResult Run(Simulation game) => game.SellLoose(Depot, Index, All);
    }

    public sealed class SellTrainCommand : Command
    {
        public int Train;

        public SellTrainCommand()
        {
        }

        public SellTrainCommand(int train)
        {
            Train = train;
        }

        protected internal override CommandResult Run(Simulation game) => TrainCommand.OnTrain(game, Train, game.SellTrain);
    }

    /// <summary>Orders are the same for trains, buses and trucks, which are named by their ids.</summary>
    public sealed class AddOrderCommand : Command
    {
        public int Vehicle;
        public TileCoord Tile;

        public AddOrderCommand()
        {
        }

        public AddOrderCommand(int vehicle, TileCoord tile)
        {
            Vehicle = vehicle;
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => v is Train train ? game.AddOrder(train, Tile)
            : v is Ship ship ? game.AddShipOrder(ship, Tile) : v is Aircraft plane ? game.AddAircraftOrder(plane, Tile) : game.AddOrder((RoadVehicle)v, Tile));
    }

    public sealed class RemoveOrderCommand : Command
    {
        public int Vehicle;
        public int Index;

        public RemoveOrderCommand()
        {
        }

        public RemoveOrderCommand(int vehicle, int index)
        {
            Vehicle = vehicle;
            Index = index;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => game.RemoveOrder(v, Index));
    }

    public sealed class SetOrderLoadCommand : Command
    {
        public int Vehicle;
        public int Index;
        public LoadChoice Load;

        public SetOrderLoadCommand()
        {
        }

        public SetOrderLoadCommand(int vehicle, int index, LoadChoice load)
        {
            Vehicle = vehicle;
            Index = index;
            Load = load;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => game.SetOrderLoad(v, Index, Load));
    }

    public sealed class SetOrderUnloadCommand : Command
    {
        public int Vehicle;
        public int Index;
        public UnloadChoice Unload;

        public SetOrderUnloadCommand()
        {
        }

        public SetOrderUnloadCommand(int vehicle, int index, UnloadChoice unload)
        {
            Vehicle = vehicle;
            Index = index;
            Unload = unload;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => game.SetOrderUnload(v, Index, Unload));
    }

    public sealed class SetOrderDepotCommand : Command
    {
        public int Vehicle;
        public int Index;
        public DepotChoice Choice;

        public SetOrderDepotCommand()
        {
        }

        public SetOrderDepotCommand(int vehicle, int index, DepotChoice choice)
        {
            Vehicle = vehicle;
            Index = index;
            Choice = choice;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => game.SetOrderDepot(v, Index, Choice));
    }

    public sealed class SkipToOrderCommand : Command
    {
        public int Vehicle;
        public int Index;

        public SkipToOrderCommand()
        {
        }

        public SkipToOrderCommand(int vehicle, int index)
        {
            Vehicle = vehicle;
            Index = index;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => game.SkipToOrder(v, Index));
    }

    /// <summary>Sends a bus or truck on from the depot an order stopped it in.</summary>
    public sealed class StartVehicleCommand : Command
    {
        public int Vehicle;

        public StartVehicleCommand()
        {
        }

        public StartVehicleCommand(int vehicle)
        {
            Vehicle = vehicle;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, v => v is RoadVehicle road ? game.StartVehicle(road) : CommandResult.Fail("It is not a road vehicle."));
    }

    public sealed class IgnoreSignalCommand : Command
    {
        public int Train;

        public IgnoreSignalCommand()
        {
        }

        public IgnoreSignalCommand(int train)
        {
            Train = train;
        }

        protected internal override CommandResult Run(Simulation game) => TrainCommand.OnTrain(game, Train, game.IgnoreSignal);
    }

    public sealed class BuildRailWaypointCommand : Command
    {
        public TileCoord Tile;

        public BuildRailWaypointCommand()
        {
        }

        public BuildRailWaypointCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildRailWaypoint(Tile);
    }

    public sealed class BuildRoadWaypointCommand : Command
    {
        public TileCoord Tile;

        public BuildRoadWaypointCommand()
        {
        }

        public BuildRoadWaypointCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildRoadWaypoint(Tile);
    }

    public sealed class ToggleOneWayCommand : Command
    {
        public TileCoord Tile;

        public ToggleOneWayCommand()
        {
        }

        public ToggleOneWayCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.ToggleOneWay(Tile);
    }

    public sealed class ConvertRailCommand : Command
    {
        public TileCoord From;
        public TileCoord To;
        public RailType Rail;

        public ConvertRailCommand()
        {
        }

        public ConvertRailCommand(TileCoord from, TileCoord to, RailType rail = RailType.Rail)
        {
            From = from;
            To = to;
            Rail = rail;
        }

        protected internal override CommandResult Run(Simulation game) => game.ConvertRail(From, To, Rail);
    }

    public sealed class StartStopTrainCommand : Command
    {
        public int Train;

        public StartStopTrainCommand()
        {
        }

        public StartStopTrainCommand(int train)
        {
            Train = train;
        }

        protected internal override CommandResult Run(Simulation game) => TrainCommand.OnTrain(game, Train, game.StartStopTrain);
    }

    public sealed class SendToServiceCommand : Command
    {
        public int Vehicle;

        public SendToServiceCommand()
        {
        }

        public SendToServiceCommand(int vehicle)
        {
            Vehicle = vehicle;
        }

        protected internal override CommandResult Run(Simulation game) => VehicleCommand.OnVehicle(game, Vehicle, game.SendToService);
    }

    public sealed class SendToDepotCommand : Command
    {
        public int Train;

        public SendToDepotCommand()
        {
        }

        public SendToDepotCommand(int train)
        {
            Train = train;
        }

        protected internal override CommandResult Run(Simulation game) => TrainCommand.OnTrain(game, Train, game.SendToDepot);
    }

    public sealed class BorrowCommand : Command
    {
        public bool All;

        public BorrowCommand()
        {
        }

        public BorrowCommand(bool all)
        {
            All = all;
        }

        protected internal override CommandResult Run(Simulation game) => game.Borrow(All);
    }

    public sealed class RepayCommand : Command
    {
        public bool All;

        public RepayCommand()
        {
        }

        public RepayCommand(bool all)
        {
            All = all;
        }

        protected internal override CommandResult Run(Simulation game) => game.Repay(All);
    }

    public sealed class FoundCompanyCommand : Command
    {
        public string Name;

        public FoundCompanyCommand()
        {
        }

        public FoundCompanyCommand(string name)
        {
            Name = name;
        }

        protected internal override CommandResult Run(Simulation game) => game.FoundCompany(Name);
    }

    public sealed class RestartCompanyCommand : Command
    {
        protected internal override bool AllowedWhenClosed => true;

        protected internal override CommandResult Run(Simulation game) => game.RestartCompany();
    }

    public sealed class BuyCompanyCommand : Command
    {
        public int Target;

        public BuyCompanyCommand()
        {
        }

        public BuyCompanyCommand(int target)
        {
            Target = target;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuyCompany(Target);
    }

    /// <summary>For commands about one train, bus or truck, named by its id.</summary>
    internal static class VehicleCommand
    {
        public static CommandResult OnVehicle(Simulation game, int id, Func<IHasOrders, CommandResult> act)
        {
            var train = game.TrainWithId(id);
            if (train != null) return TrainCommand.OnTrain(game, id, t => act(t));
            var vehicle = game.RoadVehicleWithId(id) ?? (IVehicle)game.ShipWithId(id) ?? game.AircraftWithId(id);
            if (vehicle == null) return CommandResult.Fail("That vehicle is gone.");
            if (vehicle.Owner != game.Company.Id) return game.NotYours(vehicle.Owner);
            return act((IHasOrders)vehicle);
        }
    }

    /// <summary>For commands about one train, named by its id.</summary>
    internal static class TrainCommand
    {
        public static CommandResult OnTrain(Simulation game, int id, Func<Train, CommandResult> act)
        {
            var train = game.TrainWithId(id);
            if (train == null) return CommandResult.Fail("That train is gone.");
            if (train.Owner != game.Company.Id) return game.NotYours(train.Owner);
            return act(train);
        }
    }
}
