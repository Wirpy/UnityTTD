using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class LandTests
    {
        private static Simulation Flat() => new Simulation(new GameSettings { startMoney = 1000000 });

        /// <summary>The south west corner of an open flat stretch of grass.</summary>
        private static TileCoord Open(Simulation simulation, int width = 10, int height = 10)
        {
            var map = simulation.Map;
            for (int y = 2; y + height + 2 < map.Height; y++)
            {
                for (int x = 2; x + width + 2 < map.Width; x++)
                {
                    bool open;
                    var around = new List<TileCoord>();
                    for (int dy = -1; dy <= height; dy++)
                    {
                        for (int dx = -1; dx <= width; dx++) around.Add(new TileCoord(x + dx, y + dy));
                    }
                    open = around.TrueForAll(t => map[t] == TileType.Grass || map[t] == TileType.Trees);
                    if (!open) continue;
                    foreach (var tile in around) map[tile] = TileType.Grass;
                    return new TileCoord(x, y);
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        /// <summary>Raises one corner of a tile, which leaves it a shape nothing fits without a foundation.</summary>
        private static void RaiseCorner(Simulation simulation, TileCoord tile)
        {
            var result = simulation.ChangeHeight(tile.X + 1, tile.Y + 1, 1);
            Assert.IsTrue(result.Ok, result.Error);
        }

        private static void Ok(CommandResult result) => Assert.IsTrue(result.Ok, result.Error);

        [Test]
        public void LevellingBringsAWholeAreaToOneHeight()
        {
            var simulation = Flat();
            var at = Open(simulation);
            RaiseCorner(simulation, at.Offset(1, 1));
            RaiseCorner(simulation, at.Offset(4, 4));
            double before = simulation.Company.Money;

            Ok(simulation.LevelLand(at, at.Offset(5, 5), 1));

            for (int y = 0; y <= 6; y++)
            {
                for (int x = 0; x <= 6; x++) Assert.AreEqual(1, simulation.Map.CornerHeight(at.X + x, at.Y + y));
            }
            Assert.Less(simulation.Company.Money, before);
            Assert.IsFalse(simulation.LevelLand(at, at.Offset(5, 5), 1).Ok);
        }

        [Test]
        public void LevellingStopsWhereTheMoneyRunsOut()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 2000 });
            var at = Open(simulation);
            Ok(simulation.LevelLand(at, at.Offset(5, 5), 1));
            Assert.That(simulation.Company.Money, Is.InRange(0, 2000));
            Assert.AreEqual(0, simulation.Map.CornerHeight(at.X + 6, at.Y + 6));
        }

        [Test]
        public void RoadOnAnAwkwardSlopeGetsAFoundation()
        {
            var simulation = Flat();
            var at = Open(simulation).Offset(3, 3);
            RaiseCorner(simulation, at);
            double before = simulation.Company.Money;

            Ok(simulation.BuildRoad(at));

            Assert.IsTrue(simulation.Map.HasFoundation(at));
            Assert.IsTrue(simulation.Map.IsFlat(at));
            Assert.AreEqual(1, simulation.Map.TileHeight(at));
            Assert.AreEqual(1f, simulation.Map.SurfaceHeight(at.X + 0.1f, at.Y + 0.1f));
            var settings = simulation.Settings;
            Assert.AreEqual(before - settings.roadCost - settings.clearGrassCost - settings.foundationCost, simulation.Company.Money);
            Ok(simulation.RemoveRoad(at));
            Assert.IsFalse(simulation.Map.HasFoundation(at));
        }

        [Test]
        public void RoadDoesNotBendOffTheLowSideOfASlope()
        {
            var simulation = Flat();
            var at = Open(simulation).Offset(3, 3);
            RaiseCorner(simulation, at);
            var north = at.Offset(0, 1);
            Ok(simulation.BuildRoad(north));
            Ok(simulation.BuildRoad(at));
            Assert.AreEqual(Side.North, simulation.Map.RampAt(at));

            // Turning off the ramp to the low side would tilt or step.
            var west = at.Offset(-1, 0);
            var refused = simulation.BuildRoad(west);

            Assert.IsFalse(refused.Ok);
            Assert.AreEqual(Side.North, simulation.Map.RampAt(at));
            Assert.AreEqual(TileType.Grass, simulation.Map[west]);
        }

        [Test]
        public void TrackAndDepotsUseFoundationsToo()
        {
            var simulation = Flat();
            var at = Open(simulation).Offset(3, 3);
            RaiseCorner(simulation, at);

            Ok(simulation.BuildRail(at, TrackPieces.NorthEast));
            Assert.IsTrue(simulation.Map.HasFoundation(at));
            Ok(simulation.RemoveRail(at));
            Assert.IsFalse(simulation.Map.HasFoundation(at));

            Ok(simulation.BuildDepot(at));
            Assert.IsTrue(simulation.Map.HasFoundation(at));
        }

        [Test]
        public void TreesArePlantedOnOpenGrass()
        {
            var simulation = Flat();
            var at = Open(simulation);
            Ok(simulation.BuildRoad(at.Offset(1, 1)));
            double before = simulation.Company.Money;

            Ok(simulation.PlantTrees(at, at.Offset(2, 2)));

            Assert.AreEqual(TileType.Trees, simulation.Map[at]);
            Assert.AreEqual(TileType.Road, simulation.Map[at.Offset(1, 1)]);
            Assert.AreEqual(before - 8 * simulation.Settings.plantTreesCost, simulation.Company.Money);
        }

        [Test]
        public void BoughtLandKeepsTownsOffAndCanBeBuiltOnOrSold()
        {
            var simulation = Flat();
            var at = Open(simulation);
            Ok(simulation.BuyLand(at, at.Offset(1, 0)));
            Assert.AreEqual(TileType.OwnedLand, simulation.Map[at]);
            Assert.IsFalse(simulation.BuyLand(at, at).Ok);

            Ok(simulation.BuildRoad(at));
            Assert.AreEqual(TileType.Road, simulation.Map[at]);

            double before = simulation.Company.Money;
            Ok(simulation.SellLand(at.Offset(1, 0)));
            Assert.AreEqual(before + simulation.Settings.sellLandRefund, simulation.Company.Money);
            Assert.AreEqual(TileType.Grass, simulation.Map[at.Offset(1, 0)]);
        }

        [Test]
        public void SignsArePlacedRenamedAndTakenDown()
        {
            var simulation = Flat();
            var at = Open(simulation);
            Assert.IsFalse(simulation.PlaceSign(at, "  ").Ok);
            Ok(simulation.PlaceSign(at, "A sign with far more text than will fit on it"));
            var sign = simulation.SignAt(at);
            Assert.AreEqual(Sign.MaxLength, sign.Text.Length);
            Assert.IsFalse(simulation.PlaceSign(at, "Another").Ok);

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(sign.Text, loaded.SignAt(at).Text);

            Ok(simulation.RenameSign(sign.Id, "Home"));
            Assert.AreEqual("Home", simulation.SignAt(at).Text);
            Ok(simulation.RenameSign(sign.Id, ""));
            Assert.IsNull(simulation.SignAt(at));
        }

        [Test]
        public void ACompanyHasOneHeadquartersAndPaysToMoveIt()
        {
            var simulation = Flat();
            var at = Open(simulation);
            Ok(simulation.BuildHeadquarters(at));
            foreach (var tile in Simulation.HeadquartersTiles(at)) Assert.AreEqual(TileType.Headquarters, simulation.Map[tile]);
            Assert.IsFalse(simulation.BuildRoad(at).Ok);

            double before = simulation.Company.Money, value = simulation.CompanyValue(simulation.Company);
            var next = at.Offset(1, 0);
            Ok(simulation.BuildHeadquarters(next));

            Assert.AreEqual(next, simulation.Company.Headquarters);
            Assert.AreEqual(TileType.Grass, simulation.Map[at]);
            Assert.AreEqual(before - (int)(value / 100) - 2 * simulation.Settings.clearGrassCost, simulation.Company.Money);
        }

        [Test]
        public void ColourHeadquartersLandAndFoundationsAreSaved()
        {
            var simulation = Flat();
            var at = Open(simulation);
            RaiseCorner(simulation, at.Offset(7, 7));
            Ok(simulation.BuildRoad(at.Offset(7, 7)));
            Ok(simulation.BuildHeadquarters(at));
            Ok(simulation.BuyLand(at.Offset(3, 0), at.Offset(4, 0)));
            Ok(simulation.SetCompanyColour(CompanyColour.Mauve));

            var loaded = SaveGame.Read(SaveGame.Write(simulation));

            Assert.AreEqual(CompanyColour.Mauve, loaded.Company.Colour);
            Assert.AreEqual(at, loaded.Company.Headquarters);
            Assert.AreEqual(TileType.OwnedLand, loaded.Map[at.Offset(3, 0)]);
            Assert.IsTrue(loaded.Map.HasFoundation(at.Offset(7, 7)));
        }

        [Test]
        public void BridgeTypesDifferInPriceLengthAndYear()
        {
            var simulation = Flat();
            var at = Open(simulation);
            var wooden = BridgeType.Of(BridgeKind.Wooden);
            var cantilever = BridgeType.Of(BridgeKind.StrongCantilever);
            Assert.Less(simulation.BridgePrice(wooden, 7, true), simulation.BridgePrice(cantilever, 7, true));
            // 5 tiles weigh 1 + 1 + 1 + 2 + 2.
            Assert.AreEqual((7 * 206 * 80 >> 8) + 5 * simulation.Settings.roadCost, simulation.BridgePrice(wooden, 5, true));

            Assert.IsFalse(simulation.BuildBridge(at, at.Offset(2, 0), true, BridgeKind.SteelSuspension).Ok, "not built until 1930 and too short");
            Assert.IsFalse(simulation.BuildBridge(at, at.Offset(6, 0), true, BridgeKind.Concrete).Ok, "too long");
            Assert.IsFalse(simulation.BuildBridge(at, at.Offset(6, 0), true, BridgeKind.Tubular).Ok, "from 1995");

            double before = simulation.Company.Money;
            Ok(simulation.BuildBridge(at, at.Offset(6, 0), true, BridgeKind.StrongCantilever));
            Assert.AreEqual(before - simulation.BridgePrice(cantilever, 7, true), simulation.Company.Money);
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(BridgeKind.StrongCantilever, loaded.Map.SpanAt(at).Bridge);
        }

        [Test]
        public void ACompanyCannotTouchAnothersLandSignsOrColour()
        {
            var simulation = Flat();
            var at = Open(simulation);
            Ok(simulation.Execute(new BuyLandCommand(at, at)));
            Ok(simulation.Execute(new PlaceSignCommand(at, "Mine")));
            Ok(simulation.FoundCompany("Rival"));
            Assert.AreNotEqual(simulation.Companies[0].Colour, simulation.Companies[1].Colour);

            CommandResult Rival(Command command)
            {
                command.Company = 1;
                return simulation.Execute(command);
            }
            Assert.IsFalse(Rival(new SellLandCommand(at)).Ok);
            Assert.IsFalse(Rival(new BuildRoadCommand(at)).Ok);
            Assert.IsFalse(Rival(new ChangeHeightCommand(at.X, at.Y, 1)).Ok);
            Assert.IsFalse(Rival(new RenameSignCommand(simulation.SignAt(at).Id, "Theirs")).Ok);
            Assert.IsFalse(Rival(new SetCompanyColourCommand(simulation.Companies[0].Colour)).Ok);
            Assert.IsFalse(Rival(new SetCompanyColourCommand((CompanyColour)99)).Ok);
            Assert.IsFalse(Rival(new BuildBridgeCommand(at.Offset(2, 0), at.Offset(6, 0), true, (BridgeKind)99)).Ok);
            Ok(Rival(new BuildHeadquartersCommand(at.Offset(3, 3))));
            Assert.AreEqual(at.Offset(3, 3), simulation.Companies[1].Headquarters);
            Assert.IsNull(simulation.Companies[0].Headquarters);
        }

        [Test]
        public void TheLandCommandsCanBeSentAndReadBack()
        {
            var sent = new BuildBridgeCommand(new TileCoord(1, 2), new TileCoord(5, 2), true, BridgeKind.Concrete);
            var got = (BuildBridgeCommand)Command.Read(sent.Write());
            Assert.AreEqual(BridgeKind.Concrete, got.Kind);
            var colour = (SetCompanyColourCommand)Command.Read(new SetCompanyColourCommand(CompanyColour.Cream).Write());
            Assert.AreEqual(CompanyColour.Cream, colour.Colour);
            Assert.AreEqual("Hi", ((PlaceSignCommand)Command.Read(new PlaceSignCommand(new TileCoord(1, 1), "Hi").Write())).Text);
        }

        [Test]
        public void ASlowBridgeSlowsATrain()
        {
            var simulation = Flat();
            var at = Open(simulation, 14, 3).Offset(0, 1);
            var line = new List<TileCoord>();
            for (int x = 1; x < 13; x++) line.Add(at.Offset(x, 0));
            Ok(simulation.BuildBridge(line[4], line[7], false, BridgeKind.Wooden));
            Ok(simulation.BuildRailLine(line.GetRange(0, 4)));
            Ok(simulation.BuildRailLine(line.GetRange(8, 4)));
            Ok(simulation.BuildDepot(at));
            Ok(simulation.BuildRailStation(line[10], line[11]));
            Ok(simulation.BuyTrain(at, simulation.Settings.engines[0], 1));
            var train = simulation.Trains[0];
            Ok(simulation.AddOrder(train, line[10]));
            Ok(simulation.StartStopTrain(train));

            bool slowed = false;
            for (int step = 0; step < 2000 && !slowed; step++)
            {
                simulation.Step();
                slowed = simulation.BridgeSpeedLimit(train) < 1f;
            }
            Assert.IsTrue(slowed);
        }
    }
}
