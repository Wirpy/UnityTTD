namespace UnityTTD.Core
{
    // Turning trains and engines round, lifting track and demolishing. See Command for how to add one.

    public sealed class TurnTrainCommand : Command
    {
        public int Train;

        public TurnTrainCommand()
        {
        }

        public TurnTrainCommand(int train)
        {
            Train = train;
        }

        protected internal override CommandResult Run(Simulation game) => TrainCommand.OnTrain(game, Train, game.TurnTrain);
    }

    public sealed class FlipVehicleCommand : Command
    {
        public int Train, Index;

        public FlipVehicleCommand()
        {
        }

        public FlipVehicleCommand(int train, int index)
        {
            Train = train;
            Index = index;
        }

        protected internal override CommandResult Run(Simulation game) => TrainCommand.OnTrain(game, Train, t => game.FlipVehicle(t, Index));
    }

    public sealed class RemoveRailPieceCommand : Command
    {
        public TileCoord Tile;
        public TrackPieces Piece;

        public RemoveRailPieceCommand()
        {
        }

        public RemoveRailPieceCommand(TileCoord tile, TrackPieces piece)
        {
            Tile = tile;
            Piece = piece;
        }

        protected internal override CommandResult Run(Simulation game) => game.RemoveRailPiece(Tile, Piece);
    }

    public sealed class ClearTileCommand : Command
    {
        public TileCoord Tile;

        public ClearTileCommand()
        {
        }

        public ClearTileCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.ClearTile(Tile);
    }

    public sealed class DemolishAreaCommand : Command
    {
        public TileCoord From;
        public TileCoord To;
        public bool Diagonal;

        public DemolishAreaCommand()
        {
        }

        public DemolishAreaCommand(TileCoord from, TileCoord to)
        {
            From = from;
            To = to;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.DemolishArea(From, To, Diagonal);
    }

    public sealed class BuildRailWaypointLineCommand : Command
    {
        public TileCoord From;
        public TileCoord To;

        public BuildRailWaypointLineCommand()
        {
        }

        public BuildRailWaypointLineCommand(TileCoord from, TileCoord to)
        {
            From = from;
            To = to;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildRailWaypoint(From, To);
    }
}
