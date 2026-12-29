using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class BuildToolTests
    {
        private static Simulation Flat(int year = 1950) =>
            new Simulation(new GameSettings { hillHeight = 0, startMoney = 10000000, startYear = year, vehicleBreakdowns = 0 });

        private static void Run(Simulation game, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) game.Step();
        }

        /// <summary>The south-west corner of an empty block of this size.</summary>
        private static TileCoord OpenBlock(Simulation game, int width, int height)
        {
            for (int y = 0; y + height <= game.Map.Height; y++)
            {
                for (int x = 0; x + width <= game.Map.Width; x++)
                {
                    bool open = true;
                    for (int dy = 0; dy < height; dy++)
                    {
                        for (int dx = 0; dx < width; dx++) open &= game.Map[new TileCoord(x + dx, y + dy)] == TileType.Grass;
                    }
                    if (open) return new TileCoord(x, y);
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        private static List<TileCoord> Row(TileCoord start, int length)
        {
            var row = new List<TileCoord>();
            for (int i = 0; i < length; i++) row.Add(start.Offset(i, 0));
            return row;
        }

        [Test]
        public void ATrainTurnedRoundOnTheLineHeadsBackTheOtherWay()
        {
            var game = Flat();
            var line = TrainTests.Line(game, 16);
            var train = TrainTests.Start(game, line[0].Offset(-1, 0), line[15], line[0]);
            Assert.IsFalse(game.TurnTrain(train).Ok, "Still in the depot.");
            Run(game, 6f);
            Assert.AreEqual(TrainState.Running, train.State);
            Assert.IsTrue(train.GetCar(0, out var before, out _));

            var turned = game.Execute(new TurnTrainCommand(train.Id));

            Assert.IsTrue(turned.Ok, turned.Error);
            Assert.IsTrue(train.GetCar(0, out var after, out _));
            Assert.Less(after.Tile.X, before.Tile.X, "The other end leads.");
            Assert.AreEqual(Side.West, after.Out);
            SaveTests.AssertSame(game, SaveGame.Read(SaveGame.Write(game)));
        }

        [Test]
        public void AVehicleCanBeFlippedInTheDepotAndStaysSoAfterALoad()
        {
            var game = Flat();
            var line = TrainTests.Line(game);
            Assert.IsTrue(game.BuyTrain(line[0].Offset(-1, 0), game.Settings.engines[0], 2).Ok);
            var train = game.Trains[0];

            Assert.IsTrue(game.Execute(new FlipVehicleCommand(train.Id, 0)).Ok);
            Assert.IsTrue(game.Execute(new FlipVehicleCommand(train.Id, 2)).Ok);
            Assert.IsFalse(game.FlipVehicle(train, 3).Ok);

            Assert.IsTrue(train.LeadFlipped);
            Assert.IsTrue(train.Wagons[1].Flipped);
            var loaded = SaveGame.Read(SaveGame.Write(game));
            SaveTests.AssertSame(game, loaded);
            // It goes with the vehicle when it is moved.
            Assert.IsTrue(game.MoveVehicle(train, 2, 1).Ok);
            Assert.IsTrue(train.Wagons[0].Flipped);
        }

        [Test]
        public void OnePieceOfTrackComesUpAndTheRestStays()
        {
            var game = Flat();
            var tile = OpenBlock(game, 3, 3).Offset(1, 1);
            Assert.IsTrue(game.BuildRail(tile, TrackPieces.WestEast).Ok);
            Assert.IsTrue(game.BuildRail(tile, TrackPieces.NorthEast).Ok);
            double money = game.Company.Money;

            Assert.IsFalse(game.RemoveRailPiece(tile, TrackPieces.SouthNorth).Ok);
            Assert.IsTrue(game.Execute(new RemoveRailPieceCommand(tile, TrackPieces.NorthEast)).Ok);

            Assert.AreEqual(TrackPieces.WestEast, game.Map.TrackAt(tile));
            Assert.Greater(game.Company.Money, money);
            Assert.IsTrue(game.RemoveRailPiece(tile, TrackPieces.WestEast).Ok);
            Assert.AreEqual(TileType.Grass, game.Map[tile]);
        }

        [Test]
        public void ThePieceNearestTheClickIsTheOnePicked()
        {
            var both = TrackPieces.WestEast | TrackPieces.NorthEast;
            Assert.AreEqual(TrackPieces.WestEast, Track.Nearest(both, 0.3f, 0.45f));
            Assert.AreEqual(TrackPieces.NorthEast, Track.Nearest(both, 0.8f, 0.8f));
            Assert.AreEqual(TrackPieces.None, Track.Nearest(TrackPieces.None, 0.5f, 0.5f));
        }

        [Test]
        public void AWaypointSpansTracksSideBySideAndTakesATrainOnAnyOfThem()
        {
            var game = Flat();
            var corner = OpenBlock(game, 8, 3);
            for (int y = 0; y < 3; y++) Assert.IsTrue(game.BuildRailLine(Row(corner.Offset(0, y), 8)).Ok);
            var first = corner.Offset(4, 0);

            Assert.IsFalse(game.BuildRailWaypoint(first, first.Offset(1, 0)).Ok, "Along the track, not across it.");
            var built = game.Execute(new BuildRailWaypointLineCommand(first, first.Offset(0, 2)));

            Assert.IsTrue(built.Ok, built.Error);
            Assert.AreEqual(3, game.RailWaypointTiles(first.Offset(0, 1)).Count);

            Assert.IsTrue(game.BuildDepot(corner.Offset(-1, 1)).Ok);
            Assert.IsTrue(game.BuyTrain(corner.Offset(-1, 1), game.Settings.engines[0], 1).Ok);
            var train = game.Trains[0];
            // Ordered by the southern track's tile, run on the middle one.
            Assert.IsTrue(game.AddOrder(train, first).Ok);
            Assert.IsTrue(game.AddOrder(train, corner.Offset(-1, 1)).Ok);
            Assert.IsTrue(game.StartStopTrain(train).Ok);
            bool passed = false;
            for (int i = 0; i < 400 && !passed; i++)
            {
                Run(game, 0.1f);
                passed = train.Orders.Current.Kind == OrderKind.Depot;
            }
            Assert.IsTrue(passed, "It went through the waypoint.");

            // The order moves to another track when its own part goes.
            Assert.IsTrue(game.RemoveRail(first).Ok);
            Assert.AreEqual(first.Offset(0, 1), train.Orders.All[0].Tile);
        }

        [Test]
        public void SignalsPutUpEarlyAreSemaphoresAndKeepSo()
        {
            var game = Flat(1930);
            var line = TrainTests.Line(game);
            Assert.IsTrue(game.BuildSignal(line[5]).Ok);
            Assert.IsTrue(game.BuildSignal(line[5]).Ok, "Turned.");
            Assert.IsTrue(game.Signals[line[5]].Semaphore);
            SaveTests.AssertSame(game, SaveGame.Read(SaveGame.Write(game)));

            var later = Flat(1950);
            var other = TrainTests.Line(later);
            Assert.IsTrue(later.BuildSignal(other[5]).Ok);
            Assert.IsFalse(later.Signals[other[5]].Semaphore);
        }

        [Test]
        public void ADriveThroughStopAndACrossingGoOnAnotherCompanysRoadUnlessTheGameSaysNot()
        {
            foreach (bool allowed in new[] { true, false })
            {
                var game = Flat();
                var corner = OpenBlock(game, 5, 3);
                Assert.IsTrue(game.FoundCompany("Rival").Ok);
                for (int x = 0; x < 5; x++) Assert.IsTrue(game.Execute(new BuildRoadCommand(corner.Offset(x, 1)) { Company = 1 }).Ok);
                game.Settings.roadStopOnCompetitorRoad = allowed;
                game.Settings.crossingWithCompetitor = allowed;

                var stop = game.BuildStop(corner.Offset(1, 1));
                Assert.AreEqual(allowed, stop.Ok, stop.Error);
                var crossing = game.BuildRail(corner.Offset(3, 1), TrackPieces.SouthNorth);
                Assert.AreEqual(allowed, crossing.Ok, crossing.Error);
                Assert.IsFalse(game.RemoveRoad(corner.Offset(2, 1)).Ok, "The road is still theirs.");
            }
        }

        [Test]
        public void DraggingDemolishClearsWhatIsMineInTheArea()
        {
            var game = Flat();
            var corner = OpenBlock(game, 6, 4);
            for (int x = 0; x < 6; x++) Assert.IsTrue(game.BuildRoad(corner.Offset(x, 0)).Ok);
            Assert.IsTrue(game.BuildStop(corner.Offset(2, 0)).Ok);
            Assert.IsTrue(game.BuildRailLine(Row(corner.Offset(0, 2), 6)).Ok);
            Assert.IsTrue(game.BuildSignal(corner.Offset(3, 2)).Ok);
            Assert.IsTrue(game.PlantTrees(corner.Offset(0, 3), corner.Offset(5, 3)).Ok);

            var done = game.Execute(new DemolishAreaCommand(corner, corner.Offset(5, 3)));

            Assert.IsTrue(done.Ok, done.Error);
            for (int y = 0; y < 4; y++)
            {
                for (int x = 0; x < 6; x++) Assert.AreEqual(TileType.Grass, game.Map[corner.Offset(x, y)], $"{x}, {y}");
            }
            Assert.IsFalse(game.DemolishArea(corner, corner.Offset(5, 3)).Ok, "Nothing left.");
        }

        [Test]
        public void TheNewGameScreenChoosesTheSideOfTheRoad()
        {
            var settings = new GameSettings();
            var choices = NewGameChoices.From(settings);
            Assert.IsFalse(choices.LeftHandTraffic);
            choices.LeftHandTraffic = true;
            choices.Apply(settings, CargoTests.TestContent());
            Assert.IsTrue(settings.leftHandTraffic);
        }
    }
}
