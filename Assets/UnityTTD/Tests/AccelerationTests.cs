using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Vehicles gather speed from a standstill.</summary>
    public class AccelerationTests
    {
        /// <summary>Steps a train needs, from leaving the depot, to be this many tiles on.</summary>
        private static int Steps(int wagons, out float first, out float later)
        {
            var simulation = new Simulation(new GameSettings { startMoney = 2000000, vehicleBreakdowns = 0 }, CargoTests.TestContent());
            var line = TrainTests.Line(simulation, 30);
            var cars = new string[wagons];
            for (int i = 0; i < wagons; i++) cars[i] = "coal";
            Assert.IsTrue(simulation.BuyTrain(line[0].Offset(-1, 0), simulation.Settings.engines[1], cars).Ok);
            var train = simulation.Trains[0];
            Assert.IsTrue(simulation.AddOrder(train, line[29]).Ok);
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);

            first = later = 0f;
            for (int step = 1; step < 4000; step++)
            {
                simulation.Step();
                if (step == 10) first = train.Pace;
                if (step == 60) later = train.Pace;
                if (train.GetCar(0, out var leg, out _) && leg.Tile.Equals(line[15])) return step;
            }
            Assert.Fail("The train never got there.");
            return 0;
        }

        [Test]
        public void ATrainGathersSpeedAndALongOneMoreSlowly()
        {
            int light = Steps(1, out float first, out float later);
            int heavy = Steps(8, out float heavyFirst, out float heavyLater);
            Assert.Greater(first, 0f);
            Assert.Less(first, 0.5f, "Not at full speed at once.");
            Assert.Greater(later, first);
            Assert.Less(heavyLater, later);
            Assert.Greater(heavy, light);
        }

        [Test]
        public void ABusGathersSpeedFromAStandstill()
        {
            var simulation = new Simulation(new GameSettings { vehicleBreakdowns = 0 });
            var bus = simulation.Buses[0];
            float Step()
            {
                float before = bus.Position;
                simulation.Step();
                return bus.Position - before;
            }

            // The first bus of a new game starts where it loads; wait until it sets off.
            float first = 0f;
            for (int i = 0; i < 2000 && first <= 0f; i++) first = Step();
            float later = 0f;
            for (int i = 0; i < 40; i++) later = Step();
            Assert.Greater(first, 0f);
            Assert.Greater(later, first * 5f);
        }
    }
}
