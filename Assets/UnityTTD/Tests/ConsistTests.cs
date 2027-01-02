using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Putting trains together from engines and wagons in a depot.</summary>
    public class ConsistTests
    {
        private static Simulation New() =>
            new Simulation(new GameSettings { startMoney = 2000000, vehicleBreakdowns = 0 }, CargoTests.TestContent());

        private static Train Buy(Simulation simulation, TileCoord depot, int engine, params string[] wagons)
        {
            Ok(simulation.BuyTrain(depot, simulation.Settings.engines[engine], wagons));
            return simulation.Trains[simulation.Trains.Count - 1];
        }

        private static void Ok(CommandResult result) => Assert.IsTrue(result.Ok, result.Error);

        private static string Shape(Train train) =>
            train.Engine.tilesPerSecond + ":" + string.Join(",", train.Wagons.Select(w => w.IsEngine ? "E" : w.IsCarriage ? "p" : w.CargoId));

        [Test]
        public void EnginesAndWagonsAreAddedInAnyMix()
        {
            var simulation = New();
            var line = TrainTests.Line(simulation);
            var depot = line[0].Offset(-1, 0);
            var train = Buy(simulation, depot, 1);
            Assert.AreEqual(1, train.Cars, "An engine alone.");
            Ok(simulation.Execute(new BuyWagonCommand(depot, "coal", train.Id)));
            var slow = simulation.Settings.engines[0];
            Ok(simulation.Execute(new BuyExtraEngineCommand(train.Id, slow.name)));
            Ok(simulation.Execute(new BuyWagonCommand(depot, "", train.Id)));

            Assert.AreEqual(4, train.Cars);
            Assert.AreEqual(slow.tilesPerSecond, train.TopSpeed, "The slowest engine sets the speed.");
            Assert.AreEqual(slow.power + train.Engine.power, train.PowerOn(RailType.Rail));
            Assert.AreEqual(0, simulation.WagonCapacity(train.Wagons[1]));
            Assert.AreEqual(1, train.PassengerCarriages);
            Assert.AreEqual(simulation.Settings.engines[1].price + slow.price + simulation.Settings.carriagePrice + simulation.Cargo.Content.Cargo("coal").wagonCost, train.Price);
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));

            while (train.Cars < simulation.MaxVehicles) Ok(simulation.BuyWagon(train, "coal"));
            Assert.IsFalse(simulation.BuyWagon(train, "coal").Ok, "Too long.");
        }

        [Test]
        public void VehiclesAreDraggedStraightFromOneTrainIntoAnother()
        {
            var simulation = New();
            var depot = TrainTests.Line(simulation)[0].Offset(-1, 0);
            var first = Buy(simulation, depot, 0, "coal", "goods", "");
            var second = Buy(simulation, depot, 1, "coal");
            CommandResult Move(int from, int index, bool chain, int to, int at) =>
                simulation.Execute(new TransferVehiclesCommand(depot, from, index, chain, to, at));

            Ok(Move(first.Id, 2, false, second.Id, 1));
            CollectionAssert.AreEqual(new[] { "coal", "" }, first.Wagons.Select(w => w.CargoId));
            CollectionAssert.AreEqual(new[] { "goods", "coal" }, second.Wagons.Select(w => w.CargoId));

            // A wagon dropped on the engine goes in behind it.
            Ok(Move(first.Id, 1, true, second.Id, 0));
            Assert.AreEqual(1, first.Cars);
            Assert.IsTrue(second.Wagons[0].CargoId == "coal" && second.Wagons[1].IsCarriage && second.Cars == 5);

            // Off to the depot floor and back on.
            Ok(Move(second.Id, 4, false, 0, 0));
            Assert.AreEqual(1, simulation.LooseWagons(depot).Count);
            Ok(Move(0, 0, false, first.Id, 9));
            Assert.IsEmpty(simulation.LooseWagons(depot));
            Assert.AreEqual(2, first.Cars);
            Assert.IsFalse(Move(0, 0, false, first.Id, 9).Ok, "Nothing is left there.");
            Assert.IsFalse(Move(0, 0, false, 0, 0).Ok);

            // The whole of one train ends it.
            Ok(Move(first.Id, 0, true, second.Id, 9));
            Assert.AreEqual(1, simulation.Trains.Count);
            Assert.AreEqual(6, second.Cars);
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));
        }

        [Test]
        public void VehiclesMoveBetweenTheTrainTheDepotAndOtherTrains()
        {
            var simulation = New();
            var line = TrainTests.Line(simulation);
            var depot = line[0].Offset(-1, 0);
            var train = Buy(simulation, depot, 0, "coal", "goods");

            Ok(simulation.Execute(new MoveVehicleCommand(train.Id, 2, 1)));
            CollectionAssert.AreEqual(new[] { "goods", "coal" }, train.Wagons.Select(w => w.CargoId));
            Assert.IsFalse(simulation.MoveVehicle(train, 0, 2).Ok, "A wagon cannot lead.");

            Ok(simulation.Execute(new DetachVehiclesCommand(train.Id, 1, true)));
            Assert.AreEqual(1, train.Cars);
            Assert.AreEqual(2, simulation.LooseWagons(depot).Count);
            Assert.IsFalse(simulation.RemoveRail(depot).Ok, "Wagons are still in the depot.");
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));
            Ok(simulation.Execute(new AttachLooseCommand(train.Id, 1)));
            Assert.AreEqual("coal", train.Wagons[0].CargoId);
            Ok(simulation.Execute(new AttachLooseCommand(train.Id, 0, true)));
            Assert.AreEqual(0, simulation.LooseWagons(depot).Count);

            var other = Buy(simulation, depot, 1, "");
            Ok(simulation.Execute(new JoinTrainsCommand(train.Id, other.Id)));
            Assert.AreEqual(1, simulation.Trains.Count);
            Assert.AreEqual(5, train.Cars);
            Assert.IsTrue(train.Wagons[2].IsEngine);

            // The second engine leaves as a train of its own, with what is behind it.
            int price = train.Price;
            Ok(simulation.Execute(new DetachVehiclesCommand(train.Id, 3, true)));
            Assert.AreEqual(2, simulation.Trains.Count);
            Assert.AreEqual(2, simulation.Trains[1].Cars);
            Assert.AreEqual(price, train.Price + simulation.Trains[1].Price);
        }

        [Test]
        public void LosingTheLeadingEngineHandsOverToTheNext()
        {
            var simulation = New();
            var line = TrainTests.Line(simulation);
            var depot = line[0].Offset(-1, 0);
            var train = Buy(simulation, depot, 0, "coal");
            Ok(simulation.BuyExtraEngine(train, simulation.Settings.engines[1]));

            double money = simulation.Company.Money;
            Ok(simulation.Execute(new SellVehiclesOfTrainCommand(train.Id, 0)));
            Assert.AreEqual(simulation.Settings.engines[1], train.Engine);
            Assert.AreEqual("coal", train.Wagons[0].CargoId);
            Assert.AreEqual(money + simulation.Settings.engines[0].price, simulation.Company.Money, 1);

            // With no engine left the train is gone and its wagon stays.
            Ok(simulation.Execute(new SellVehiclesOfTrainCommand(train.Id, 0)));
            Assert.AreEqual(0, simulation.Trains.Count);
            Assert.AreEqual(1, simulation.LooseWagons(depot).Count);
            Ok(simulation.Execute(new SellLooseCommand(depot, 0, true)));
            Assert.AreEqual(0, simulation.LooseWagons(depot).Count);
        }

        [Test]
        public void AWholeTrainIsSoldAtOnce()
        {
            var simulation = New();
            var line = TrainTests.Line(simulation);
            var depot = line[0].Offset(-1, 0);
            var train = Buy(simulation, depot, 0, "coal", "coal");
            Ok(simulation.BuyExtraEngine(train, simulation.Settings.engines[1]));

            Ok(simulation.Execute(new SellVehiclesOfTrainCommand(train.Id, 0, true)));
            Assert.AreEqual(0, simulation.Trains.Count);
            Assert.AreEqual(0, simulation.LooseWagons(depot).Count);
        }

        [Test]
        public void TheHeaviestTrainUpAHillGrowsWithThePull()
        {
            // 0.034 of the weight holds a train on a slope, so a kilonewton takes about three tonnes.
            Assert.AreEqual(300f, Simulation.HeaviestUpHill(100f), 1f);
        }

        [Test]
        public void ATrainIsOnlyChangedWhileStoppedInItsDepot()
        {
            var simulation = New();
            var line = TrainTests.Line(simulation);
            var depot = line[0].Offset(-1, 0);
            var train = TrainTests.Start(simulation, depot, line[0], line[line.Count - 1]);
            for (int i = 0; i < 100; i++) simulation.Step();
            Assert.AreNotEqual(TrainState.InDepot, train.State);
            Assert.IsFalse(simulation.BuyWagon(train, "coal").Ok);
            Assert.IsFalse(simulation.DetachVehicles(train, 1).Ok);
            Assert.IsFalse(simulation.SellVehiclesOfTrain(train, 1).Ok);
        }

        [Test]
        public void ATrainWithTwoEnginesRunsAndACopyHasBoth()
        {
            var simulation = New();
            var line = TrainTests.Line(simulation);
            var depot = line[0].Offset(-1, 0);
            var train = Buy(simulation, depot, 0, "");
            Ok(simulation.BuyExtraEngine(train, simulation.Settings.engines[0]));
            Ok(simulation.CloneVehicle(train));
            Assert.AreEqual(Shape(train), Shape(simulation.Trains[1]));
            Assert.AreEqual(train.Price, simulation.Trains[1].Price);

            Ok(simulation.AddOrder(train, line[0]));
            Ok(simulation.AddOrder(train, line[line.Count - 1]));
            Ok(simulation.StartStopTrain(train));
            for (int i = 0; i < 4000; i++) simulation.Step();
            Assert.AreNotEqual(TrainState.InDepot, train.State);
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));
        }
    }
}
