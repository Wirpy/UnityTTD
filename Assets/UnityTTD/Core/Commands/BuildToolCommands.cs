using System.Collections.Generic;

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

    /// <summary>Lays chosen pieces of track one after another, stopping at the first that will not go.</summary>
    public sealed class BuildRailRunCommand : Command
    {
        public List<TileCoord> Tiles;
        public List<TrackPieces> Pieces;
        public RailType Rail;

        public BuildRailRunCommand()
        {
        }

        public BuildRailRunCommand(IReadOnlyList<PlanPiece> run, RailType rail = RailType.Rail)
        {
            Tiles = new List<TileCoord>();
            Pieces = new List<TrackPieces>();
            foreach (var piece in run)
            {
                Tiles.Add(piece.Tile);
                Pieces.Add(piece.Piece);
            }
            Rail = rail;
        }

        protected internal override CommandResult Run(Simulation game)
        {
            if (Tiles == null || Pieces == null || Tiles.Count != Pieces.Count || Tiles.Count == 0 || Tiles.Count > BuildPlan.Longest)
            {
                return CommandResult.Fail("Nothing to build.");
            }
            int built = 0;
            for (int i = 0; i < Tiles.Count; i++)
            {
                if (game.Map.Contains(Tiles[i]) && (game.Map.TrackAt(Tiles[i]) & Pieces[i]) == Pieces[i] && Pieces[i] != TrackPieces.None) continue;
                // As with any dragged line, one may start or end on a depot.
                if ((i == 0 || i == Tiles.Count - 1) && Tiles.Count > 1 && game.IsDepot(Tiles[i])) continue;
                var result = game.BuildRail(Tiles[i], Pieces[i], Rail);
                if (!result.Ok) return result.Where(Tiles[i]);
                built++;
            }
            return built > 0 ? CommandResult.Success : CommandResult.Fail("There is already track there.");
        }

        internal override List<TileCoord> Trouble(Simulation game) => Tiles == null || Pieces == null || Tiles.Count != Pieces.Count
            || Tiles.Count > BuildPlan.Longest ? null : game.TroubleAlong(Tiles, Pieces, Rail);
    }

    /// <summary>
    /// Builds road, or tramway, along a drag. As in OpenTTD, tiles that will not take it are passed
    /// over until the road has got going, and after that the first one ends it, so that no road is
    /// left cut off beyond. The command is only refused if nothing at all could be built.
    /// </summary>
    public sealed class BuildRoadLineCommand : Command
    {
        public List<TileCoord> Tiles;
        public bool Tram;

        public BuildRoadLineCommand()
        {
        }

        /// <summary>
        /// Where the ground left the last run of this short of a whole road, though some of it was
        /// built: a tile that was refused, or a step between two that do not meet.
        /// </summary>
        internal CommandResult Left { get; private set; } = CommandResult.Success;

        public BuildRoadLineCommand(List<TileCoord> tiles, bool tram = false)
        {
            Tiles = tiles;
            Tram = tram;
        }

        protected internal override bool AllowedInEditor => true;

        protected internal override CommandResult Run(Simulation game)
        {
            if (Tiles == null || Tiles.Count == 0 || Tiles.Count > BuildPlan.Longest) return CommandResult.Fail("Nothing to build.");
            var refused = CommandResult.Success;
            var left = CommandResult.Success;
            bool built = false, going = false;
            foreach (var tile in Tiles)
            {
                if (game.Map.Contains(tile) && (Tram ? game.Map.HasTram(tile) : game.Map[tile] == TileType.Road))
                {
                    going = true;
                    continue;
                }
                var result = Tram ? game.BuildTram(tile) : game.BuildRoad(tile);
                if (result.Ok) built = going = true;
                else
                {
                    if (refused.Ok) refused = result;
                    if (left.Ok && Simulation.GroundRefuses(result.Error)) left = result.Where(tile);
                    if (going) break;
                }
            }
            Left = !Tram && left.Ok ? game.StepInRoad(Tiles) : left;
            return built ? CommandResult.Success : refused;
        }
    }
}
