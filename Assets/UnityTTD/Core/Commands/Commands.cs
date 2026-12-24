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

        protected internal override CommandResult Run(Simulation game) => game.RemoveRoad(Tile);
    }

    public sealed class BuildStopCommand : Command
    {
        public TileCoord Tile;

        public BuildStopCommand()
        {
        }

        public BuildStopCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildStop(Tile);
    }

    public sealed class BuildTruckStopCommand : Command
    {
        public TileCoord Tile;

        public BuildTruckStopCommand()
        {
        }

        public BuildTruckStopCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildTruckStop(Tile);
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

        public BuildRailCommand()
        {
        }

        public BuildRailCommand(TileCoord tile, TrackPieces piece)
        {
            Tile = tile;
            Piece = piece;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildRail(Tile, Piece);
    }

    public sealed class BuildRailLineCommand : Command
    {
        public List<TileCoord> Tiles;

        public BuildRailLineCommand()
        {
        }

        public BuildRailLineCommand(List<TileCoord> tiles)
        {
            Tiles = tiles;
        }

        protected internal override CommandResult Run(Simulation game) => game.TilesOk(Tiles) ? game.BuildRailLine(Tiles) : CommandResult.Fail("Drag from tile to tile.");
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

        public BuildCurveCommand()
        {
        }

        public BuildCurveCommand(TileCoord start, Side heading, bool left, int size)
        {
            Start = start;
            Heading = heading;
            Left = left;
            Size = size;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildCurve(Start, Heading, Left, Size);
    }

    public sealed class BuildCurveByDragCommand : Command
    {
        public List<TileCoord> Tiles;

        public BuildCurveByDragCommand()
        {
        }

        public BuildCurveByDragCommand(List<TileCoord> tiles)
        {
            Tiles = tiles;
        }

        protected internal override CommandResult Run(Simulation game) => game.TilesOk(Tiles) ? game.BuildCurveByDrag(Tiles) : CommandResult.Fail("Drag from tile to tile.");
    }

    public sealed class BuildRailStationCommand : Command
    {
        public TileCoord From;
        public TileCoord To;

        public BuildRailStationCommand()
        {
        }

        public BuildRailStationCommand(TileCoord from, TileCoord to)
        {
            From = from;
            To = to;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildRailStation(From, To);
    }

    public sealed class BuildRailDepotCommand : Command
    {
        public TileCoord Tile;

        public BuildRailDepotCommand()
        {
        }

        public BuildRailDepotCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildDepot(Tile);
    }

    public sealed class BuildSignalCommand : Command
    {
        public TileCoord Tile;

        public BuildSignalCommand()
        {
        }

        public BuildSignalCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildSignal(Tile);
    }

    public sealed class BuildBridgeCommand : Command
    {
        public TileCoord From;
        public TileCoord To;
        public bool Road;

        public BuildBridgeCommand()
        {
        }

        public BuildBridgeCommand(TileCoord from, TileCoord to, bool road)
        {
            From = from;
            To = to;
            Road = road;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildBridge(From, To, Road);
    }

    public sealed class BuildTunnelCommand : Command
    {
        public TileCoord From;
        public bool Road;

        public BuildTunnelCommand()
        {
        }

        public BuildTunnelCommand(TileCoord from, bool road)
        {
            From = from;
            Road = road;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildTunnel(From, Road);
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

        protected internal override CommandResult Run(Simulation game) => game.DemolishHouse(Tile);
    }

    public sealed class BuyBusCommand : Command
    {
        public TileCoord From;
        public TileCoord To;

        public BuyBusCommand()
        {
        }

        public BuyBusCommand(TileCoord from, TileCoord to)
        {
            From = from;
            To = to;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuyBus(game.StopAt(From), game.StopAt(To));
    }

    public sealed class BuyTruckCommand : Command
    {
        public TileCoord From;
        public TileCoord To;
        public bool FullLoad;
        /// <summary>Which cargo to carry. Left out, the first one the two stops can trade.</summary>
        public string Cargo;

        public BuyTruckCommand()
        {
        }

        public BuyTruckCommand(TileCoord from, TileCoord to, bool fullLoad, string cargo = null)
        {
            Cargo = cargo;
            From = from;
            To = to;
            FullLoad = fullLoad;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuyTruck(game.TruckStopAt(From), game.TruckStopAt(To), FullLoad,
            string.IsNullOrEmpty(Cargo) ? null : Cargo);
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
        /// <summary>The cargo of each car, empty for passengers. Left out, all carry passengers.</summary>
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
            return Wagons == null || Wagons.Count == 0 ? game.BuyTrain(Depot, engine, Carriages) : game.BuyTrain(Depot, engine, Wagons);
        }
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

    public sealed class AddOrderCommand : Command
    {
        public int Train;
        public TileCoord Tile;

        public AddOrderCommand()
        {
        }

        public AddOrderCommand(int train, TileCoord tile)
        {
            Train = train;
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => TrainCommand.OnTrain(game, Train, t => game.AddOrder(t, Tile));
    }

    public sealed class RemoveOrderCommand : Command
    {
        public int Train;
        public int Index;

        public RemoveOrderCommand()
        {
        }

        public RemoveOrderCommand(int train, int index)
        {
            Train = train;
            Index = index;
        }

        protected internal override CommandResult Run(Simulation game) => TrainCommand.OnTrain(game, Train, t => game.RemoveOrder(t, Index));
    }

    public sealed class SetFullLoadCommand : Command
    {
        public int Train;
        public int Index;
        public bool FullLoad;

        public SetFullLoadCommand()
        {
        }

        public SetFullLoadCommand(int train, int index, bool fullLoad)
        {
            Train = train;
            Index = index;
            FullLoad = fullLoad;
        }

        protected internal override CommandResult Run(Simulation game) => TrainCommand.OnTrain(game, Train, t => game.SetFullLoad(t, Index, FullLoad));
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
