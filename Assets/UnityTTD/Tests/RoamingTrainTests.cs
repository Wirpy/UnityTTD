using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class RoamingTrainTests
    {
        private static Simulation New() => new Simulation(
            new GameSettings { startMoney = 10000000, vehicleBreakdowns = 0, mapSize = 64, hillHeight = 0 }, CargoTests.TestContent());

        private static bool RunUntil(Simulation simulation, System.Func<bool> done)
        {
            for (int i = 0; i < 20000; i++)
            {
                simulation.Step();
                if (done()) return true;
            }
            return false;
        }

        [Test]
        public void ATrainWithNoWayToItsStationStillDrivesOut()
        {
            var simulation = New();
            var line = TrainTests.Line(simulation, 20);
            var depot = line[0].Offset(-1, 0);
            Assert.IsTrue(simulation.BuyTrain(depot, simulation.Settings.engines[0], 1).Ok);
            var train = simulation.Trains[0];
            Assert.IsTrue(simulation.AddOrder(train, line[19]).Ok);
            Assert.IsTrue(simulation.AddOrder(train, line[0]).Ok);
            Assert.IsTrue(simulation.RemoveRail(line[10]).Ok);
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);

            Assert.IsTrue(RunUntil(simulation, () => train.State == TrainState.Running), "It left.");
            // With the line mended it finds its way.
            Assert.IsTrue(RunUntil(simulation, () => train.State != TrainState.Running));
            Assert.IsTrue(simulation.BuildRailLine(new List<TileCoord> { line[9], line[10], line[11] }).Ok);
            var far = simulation.RailStationAt(line[19]);
            Assert.IsTrue(RunUntil(simulation, () => train.State == TrainState.Loading), "It got to a station.");
        }

        [Test]
        public void ATrainMayBeLongerThanSevenTiles()
        {
            var simulation = New();
            var depot = TrainTests.Line(simulation, 20)[0].Offset(-1, 0);
            Assert.IsTrue(simulation.BuyTrain(depot, simulation.Settings.engines[0], 30).Ok);
            Assert.AreEqual(31, simulation.Trains[0].Cars);
        }

        [Test]
        public void ATrainHeldInItsDepotByAnotherSaysSo()
        {
            var simulation = New();
            var line = TrainTests.Line(simulation, 20);
            var depot = line[0].Offset(-1, 0);
            var first = TrainTests.Start(simulation, depot, line[19], line[0]);
            Assert.IsTrue(RunUntil(simulation, () => first.State == TrainState.Running));
            var second = TrainTests.Start(simulation, depot, line[19], line[0]);
            simulation.Step();
            Assert.IsTrue(second.HeldInDepot);
        }
    }
}
