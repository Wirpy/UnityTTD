using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>What one scenario of the self-test came to.</summary>
    public sealed class ScenarioResult
    {
        public string Name;
        /// <summary>What went wrong, or null if it passed.</summary>
        public string Failure;
        /// <summary>The game as the scenario left it, and where in it to look.</summary>
        public Simulation Game;
        public TileCoord Focus;

        public bool Passed => Failure == null;
    }

    /// <summary>
    /// Short things a player does, each in a game of its own on a fixed map, that either work or
    /// do not. The same ones run in the tests and in the self-test of a built game
    /// (docs/SELFTEST.md). They use the commands the tools use; no mouse is moved.
    /// </summary>
    public static class SelfTestScenarios
    {
        private sealed class Failed : Exception
        {
            public Failed(string why) : base(why)
            {
            }
        }

        private static readonly (string Name, Action<ScenarioResult> Run)[] All =
        {
            ("rail-over-hill", RailOverHill),
            ("road-over-hill", RoadOverHill),
            ("diagonals-over-hill", DiagonalsOverHill),
            ("branch-onto-curve", BranchOntoCurve),
            ("train-between-stations", TrainBetweenStations),
            ("bus-between-stops", BusBetweenStops),
            ("save-and-load", SaveAndLoad),
        };

        public static IEnumerable<string> Names
        {
            get
            {
                foreach (var scenario in All) yield return scenario.Name;
            }
        }

        public static ScenarioResult Run(string name)
        {
            var result = new ScenarioResult { Name = name };
            try
            {
                var scenario = Array.Find(All, s => s.Name == name);
                if (scenario.Run == null) throw new Failed("There is no scenario of that name.");
                result.Game = new Simulation(new GameSettings { mapSize = 128, hillHeight = 0, startMoney = 10000000, startYear = 1950, vehicleBreakdowns = 0, seed = 7 });
                scenario.Run(result);
            }
            catch (Failed failed)
            {
                result.Failure = failed.Message;
            }
            catch (Exception error)
            {
                result.Failure = $"{error.GetType().Name}: {error.Message}";
            }
            return result;
        }

        private static void Check(CommandResult done, string what)
        {
            if (!done.Ok) throw new Failed($"{what} was refused: {done.Error}");
        }

        private static void Check(bool true_, string why)
        {
            if (!true_) throw new Failed(why);
        }

        /// <summary>The south-west corner of the first empty block of this size.</summary>
        private static TileCoord OpenBlock(Simulation game, int width, int height)
        {
            for (int y = 2; y + height + 2 <= game.Map.Height; y++)
            {
                for (int x = 2; x + width + 2 <= game.Map.Width; x++)
                {
                    bool open = true;
                    for (int dy = 0; dy < height && open; dy++)
                    {
                        for (int dx = 0; dx < width && open; dx++) open = game.Map[new TileCoord(x + dx, y + dy)] == TileType.Grass;
                    }
                    if (open) return new TileCoord(x, y);
                }
            }
            throw new Failed("The map has no open ground big enough.");
        }

        /// <summary>Raises a plateau one level high across the middle of an open strip.</summary>
        private static TileCoord Hill(Simulation game)
        {
            var corner = OpenBlock(game, 14, 5);
            int ground = game.Map.CornerHeight(corner.X, corner.Y);
            Check(game.LevelLand(corner.Offset(5, 1), corner.Offset(8, 3), ground + 1), "Raising a hill");
            Check(game.Map.CornerHeight(corner.X + 6, corner.Y + 2) == ground + 1, "The hill did not rise.");
            return corner.Offset(1, 2);
        }

        private static void RailOverHill(ScenarioResult result)
        {
            var game = result.Game;
            var start = Hill(game);
            var run = BuildPlan.Autorail(start, start.Offset(11, 0), 0.5f, 0.5f);
            Check(run.Count == 12, $"The drag planned {run.Count} pieces instead of 12.");
            Check(game.Execute(new BuildRailRunCommand(run)), "Dragging rail over the hill");
            foreach (var piece in run)
            {
                Check((game.Map.TrackAt(piece.Tile) & piece.Piece) == piece.Piece, $"No track at {piece.Tile.X},{piece.Tile.Y}.");
            }
            result.Focus = start.Offset(5, 0);
        }

        private static void RoadOverHill(ScenarioResult result)
        {
            var game = result.Game;
            var start = Hill(game);
            var tiles = Row(start, 12);
            Check(game.Execute(new BuildRoadLineCommand(tiles)), "Dragging road over the hill");
            foreach (var tile in tiles) Check(game.Map[tile] == TileType.Road, $"No road at {tile.X},{tile.Y}.");
            result.Focus = start.Offset(5, 0);
        }

        /// <summary>Rail and road dragged cornerwise up one side of a hill and down the other.</summary>
        private static void DiagonalsOverHill(ScenarioResult result)
        {
            var game = result.Game;
            var corner = OpenBlock(game, 10, 10);
            int ground = game.Map.CornerHeight(corner.X, corner.Y);
            Check(game.LevelLand(corner.Offset(3, 3), corner.Offset(6, 6), ground + 1), "Raising a hill");
            var from = corner.Offset(0, 2);
            var run = game.Autorail(from, from.Offset(7, 7), 0.5f, 0.5f);
            Check(game.Execute(new BuildRailRunCommand(run)), "Dragging rail cornerwise over the hill");
            var road = new List<TileCoord>();
            for (int i = 0; i < 8; i++) road.Add(corner.Offset(2 + i, i));
            Check(game.Execute(new BuildRoadLineCommand(road)), "Dragging road cornerwise over the hill");
            foreach (var tile in road) Check(game.Map[tile] == TileType.Road, $"No road at {tile.X},{tile.Y}.");
            result.Focus = corner.Offset(5, 5);
        }

        /// <summary>A straight drag that ends on a curve turns into it both ways.</summary>
        private static void BranchOntoCurve(ScenarioResult result)
        {
            var game = result.Game;
            var at = OpenBlock(game, 8, 10).Offset(1, 5);
            Check(game.BuildCurve(at, Side.East, true, 5), "Building a curve");
            var legs = game.Curves[0].Legs;
            var meet = legs[legs.Count / 2].Tile;
            var run = game.JoinBends(BuildPlan.Autorail(meet.Offset(0, -5), meet, 0.5f, 0.5f));
            Check(game.Execute(new BuildRailRunCommand(run)), "Dragging a branch onto the curve");
            Check(Track.Count(game.Map.TrackAt(meet)) >= 3, "The branch did not turn into the curve both ways.");
            result.Focus = meet;
        }

        private static List<TileCoord> Row(TileCoord start, int length)
        {
            var row = new List<TileCoord>();
            for (int i = 0; i < length; i++) row.Add(start.Offset(i, 0));
            return row;
        }

        /// <summary>A line with a depot and a station at each end, and a train told to call at both.</summary>
        private static (Train Train, TileCoord Far) StartTrain(Simulation game)
        {
            var line = Row(OpenBlock(game, 13, 1).Offset(1, 0), 12);
            Check(game.BuildRailLine(line), "Laying the line");
            Check(game.BuildDepot(line[0].Offset(-1, 0)), "Building the depot");
            Check(game.BuildRailStation(line[0], line[1]), "Building the first station");
            Check(game.BuildRailStation(line[10], line[11]), "Building the second station");
            Check(game.BuyTrain(line[0].Offset(-1, 0), game.Settings.engines[0], 2), "Buying a train");
            var train = game.Trains[game.Trains.Count - 1];
            Check(game.AddOrder(train, line[0]), "The first order");
            Check(game.AddOrder(train, line[11]), "The second order");
            Check(game.StartStopTrain(train), "Starting the train");
            return (train, line[11]);
        }

        /// <summary>Steps the game until something is so, for at most this many seconds of game time.</summary>
        private static bool Until(Simulation game, float seconds, Func<bool> so)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++)
            {
                game.Step();
                if (so()) return true;
            }
            return false;
        }

        private static bool Reaches(Train train, TileCoord tile) =>
            train.GetCar(0, out var leg, out _) && Math.Abs(leg.Tile.X - tile.X) <= 1 && leg.Tile.Y == tile.Y;

        private static void TrainBetweenStations(ScenarioResult result)
        {
            var game = result.Game;
            var (train, far) = StartTrain(game);
            Check(Until(game, 120f, () => Reaches(train, far)), "The train never reached the far station.");
            result.Focus = far.Offset(-5, 0);
        }

        private static void BusBetweenStops(ScenarioResult result)
        {
            var game = result.Game;
            var road = Row(OpenBlock(game, 12, 3).Offset(1, 1), 10);
            Check(game.Execute(new BuildRoadLineCommand(road)), "Laying the road");
            Check(game.BuildStop(road[1]), "The first stop");
            Check(game.BuildStop(road[8]), "The second stop");
            Check(game.BuildRoadDepot(road[0].Offset(0, 1)), "Building the road depot");
            Check(game.BuyBus(game.StopAt(road[1]), game.StopAt(road[8])), "Buying a bus");
            var bus = game.Buses[game.Buses.Count - 1];
            Check(Until(game, 120f, () =>
            {
                bus.GetSegment(out _, out var to, out _);
                return to.Equals(road[8]);
            }), "The bus never reached the second stop.");
            result.Focus = road[5];
        }

        private static void SaveAndLoad(ScenarioResult result)
        {
            var game = result.Game;
            var (_, far) = StartTrain(game);
            Until(game, 20f, () => false);
            var loaded = SaveGame.Read(SaveGame.Write(game));
            Until(game, 60f, () => false);
            Until(loaded, 60f, () => false);
            Check(loaded.Company.Money == game.Company.Money && loaded.Calendar.Date == game.Calendar.Date,
                "The loaded game has other money or another date than the one that was saved.");
            var a = game.Trains[0];
            var b = loaded.Trains[0];
            Check(a.GetCar(0, out var here, out var part) & b.GetCar(0, out var there, out var partThere)
                ? here.Tile.Equals(there.Tile) && part == partThere : a.State == b.State,
                "The train is not where it would have been without saving.");
            result.Game = loaded;
            result.Focus = far.Offset(-5, 0);
        }
    }
}
