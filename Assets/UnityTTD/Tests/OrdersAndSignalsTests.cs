using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class OrdersAndSignalsTests
    {
        private static Simulation Rich(int year = 1950) =>
            new Simulation(new GameSettings { startMoney = 10000000, startYear = year });

        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        private static TileCoord Depot(List<TileCoord> line) => line[0].Offset(-1, 0);

        [Test]
        public void AnOrderCanTransferWhatABusCarries()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            for (int i = 0; i < bus.Orders.All.Count; i++) Assert.IsTrue(simulation.SetOrderUnload(bus, i, UnloadChoice.Transfer).Ok);
            double start = simulation.Company.TotalEarned;

            Run(simulation, 200f);

            // Transfers are only paid when someone delivers them.
            Assert.AreEqual(start, simulation.Company.TotalEarned);
        }

        [Test]
        public void ADepotOrderCanStopABusUntilItIsStarted()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            var depot = simulation.RoadDepots[0];
            Assert.IsTrue(simulation.AddOrder(bus, depot).Ok);
            Assert.IsTrue(simulation.SetOrderDepot(bus, 2, DepotChoice.Stop).Ok);

            Run(simulation, 300f);

            Assert.IsTrue(bus.Parked);
            Assert.IsTrue(simulation.StartVehicle(bus).Ok);
            Run(simulation, 30f);
            Assert.IsFalse(bus.Parked);
        }

        [Test]
        public void ASignalChangesKindBeforeItTurns()
        {
            var simulation = Rich();
            var line = TrainTests.Line(simulation, 14);

            Assert.IsTrue(simulation.BuildSignal(line[5]).Ok);
            Assert.IsTrue(simulation.BuildSignal(line[5], SignalType.Entry).Ok);

            Assert.AreEqual(SignalType.Entry, simulation.Signals[line[5]].Type);
            Assert.IsFalse(simulation.BuildSignal(line[5], (SignalType)99).Ok);
        }

        [Test]
        public void ABlockSignalHoldsATrainWhileAnotherIsInItsBlock()
        {
            var simulation = Rich();
            var line = TrainTests.Line(simulation, 20);
            Assert.IsTrue(simulation.BuildSignal(line[6], SignalType.Block).Ok);
            var signal = simulation.Signals[line[6]];
            if (signal.Facing != Side.East) Assert.IsTrue(simulation.BuildSignal(line[6], SignalType.Block).Ok);
            // The first train is left standing in the block beyond the signal.
            var parked = TrainTests.Start(simulation, Depot(line), line[18], line[0]);
            for (int i = 0; i < 5000 && !(parked.GetCar(0, out var leg, out _) && leg.Tile.X >= line[12].X); i++) simulation.Step();
            Assert.IsTrue(simulation.StartStopTrain(parked).Ok);
            Run(simulation, 10f);

            var train = TrainTests.Start(simulation, Depot(line), line[18], line[0]);
            Run(simulation, 60f);

            Assert.AreEqual(TrainState.Waiting, train.State);
            Assert.IsTrue(simulation.IgnoreSignal(train).Ok);
        }

        [Test]
        public void ABlockSignalsLampsFollowItsKind()
        {
            var simulation = Rich();
            var line = TrainTests.Line(simulation, 12);
            Assert.IsTrue(simulation.BuildSignal(line[5]).Ok);
            var signal = simulation.Signals[line[5]];
            Assert.IsFalse(simulation.BlockSignalGreen(line[5], signal.Facing), "a path signal has no block lamps");
            Assert.IsTrue(simulation.BuildSignal(line[5], SignalType.Block).Ok);
            signal = simulation.Signals[line[5]];
            Assert.IsTrue(simulation.BlockSignalGreen(line[5], signal.Facing), "an empty block");
            Assert.IsFalse(simulation.BlockSignalGreen(line[4], signal.Facing), "no signal there");
        }

        [Test]
        public void ARailWaypointIsPassedWithoutStopping()
        {
            var simulation = Rich();
            var line = TrainTests.Line(simulation, 16);
            Assert.IsTrue(simulation.BuildRailWaypoint(line[7]).Ok);
            var train = TrainTests.Start(simulation, Depot(line), line[7], line[14]);

            for (int i = 0; i < 2000 && train.Orders.Index == 0; i++) simulation.Step();

            Assert.AreEqual(1, train.Orders.Index);
            Assert.AreEqual(TrainState.Running, train.State);
        }

        [Test]
        public void ElectricTrainsNeedWiresButSteamRunsUnderThem()
        {
            var simulation = Rich(1970);
            simulation.Settings.neverExpireVehicles = true;
            var line = TrainTests.Line(simulation, 14);
            var electric = System.Array.Find(simulation.Settings.engines, e => e.railType == RailType.Electric);
            Assert.IsNotNull(electric);
            Assert.IsFalse(simulation.BuyTrain(Depot(line), electric, 2).Ok);

            Assert.IsTrue(simulation.ConvertRail(Depot(line), line[13], RailType.Electric).Ok);

            Assert.IsTrue(simulation.BuyTrain(Depot(line), electric, 2).Ok);
            Assert.IsTrue(simulation.BuyTrain(Depot(line), simulation.Settings.engines[0], 2).Ok);
            // The electric train in the depot would be stranded without wires.
            Assert.IsFalse(simulation.ConvertRail(Depot(line), line[13], RailType.Rail).Ok);
        }

        [Test]
        public void MaglevCannotBeBuiltBeforeItIsInvented()
        {
            var simulation = Rich();
            Assert.IsFalse(simulation.Available(RailType.Maglev));
            Assert.IsFalse(simulation.BuildRailLine(new List<TileCoord> { new TileCoord(1, 1), new TileCoord(2, 1) }, RailType.Maglev).Ok);
            Assert.IsTrue(Rich(2025).Available(RailType.Maglev));
        }

        [Test]
        public void ARivalCannotChangeAnotherCompanysSignalsOrOrders()
        {
            var simulation = Rich();
            Assert.IsTrue(simulation.Execute(new FoundCompanyCommand("Rival")).Ok);
            var line = TrainTests.Line(simulation, 14);
            var bus = simulation.Buses[0];

            Command[] meddling =
            {
                new BuildSignalCommand(line[5], SignalType.Block),
                new BuildRailWaypointCommand(line[5]),
                new ConvertRailCommand(line[2], line[11], RailType.Rail),
                new SetOrderLoadCommand(bus.Id, 0, LoadChoice.Full),
                new RemoveOrderCommand(bus.Id, 0),
            };
            foreach (var command in meddling)
            {
                command.Company = 1;
                Assert.IsFalse(simulation.Execute(command).Ok, command.GetType().Name);
            }
            Assert.AreEqual(2, bus.Orders.All.Count);
            Assert.AreEqual(0, simulation.Signals.Count);
        }
    }
}
