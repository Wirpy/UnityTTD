using System.Collections.Generic;

namespace UnityTTD.Core
{
    public sealed class RemoveStopCommand : Command
    {
        public TileCoord Tile;

        public RemoveStopCommand()
        {
        }

        public RemoveStopCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.RemoveStop(Tile);
    }

    public sealed class RemoveStationTileCommand : Command
    {
        public TileCoord Tile;

        public RemoveStationTileCommand()
        {
        }

        public RemoveStationTileCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.RemoveStationTile(Tile);
    }

    public sealed class RenameStationCommand : Command
    {
        public TileCoord Tile;
        public string Name;

        public RenameStationCommand()
        {
        }

        public RenameStationCommand(TileCoord tile, string name)
        {
            Tile = tile;
            Name = name;
        }

        protected internal override CommandResult Run(Simulation game) => game.RenameStation(Tile, Name);
    }

    public sealed class JoinStationsCommand : Command
    {
        public TileCoord First;
        public TileCoord Second;

        public JoinStationsCommand()
        {
        }

        public JoinStationsCommand(TileCoord first, TileCoord second)
        {
            First = first;
            Second = second;
        }

        protected internal override CommandResult Run(Simulation game) => game.JoinStations(First, Second);
    }

    public sealed class BuildSignalLineCommand : Command
    {
        public List<TileCoord> Tiles;
        public SignalType Type;

        public BuildSignalLineCommand()
        {
        }

        public BuildSignalLineCommand(List<TileCoord> tiles, SignalType type = SignalType.Path)
        {
            Tiles = tiles;
            Type = type;
        }

        protected internal override CommandResult Run(Simulation game) => game.TilesOk(Tiles) ? game.BuildSignalLine(Tiles, Type) : CommandResult.Fail("Drag from tile to tile.");
    }

    public sealed class BuildAqueductCommand : Command
    {
        public TileCoord From;
        public TileCoord To;

        public BuildAqueductCommand()
        {
        }

        public BuildAqueductCommand(TileCoord from, TileCoord to)
        {
            From = from;
            To = to;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildAqueduct(From, To);
    }
}
