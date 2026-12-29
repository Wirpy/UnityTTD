using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class StuckAndOvertakingTests
    {
        private static void Ok(CommandResult result) => Assert.IsTrue(result.Ok, result.Error);

        /// <summary>A second train held at a signal behind one that loads for ever.</summary>
        private static Train Held(out Simulation simulation, out List<TileCoord> line, bool reverse, SignalType kind = SignalType.Path)
        {
            simulation = new Simulation(new GameSettings { startMoney = 1000000, vehicleBreakdowns = 0, reverseAtSignals = reverse });
            line = TrainTests.Line(simulation, 20);
            var depot = line[0].Offset(-1, 0);
            Ok(simulation.BuildSignal(line[6], kind));
            Ok(simulation.BuildSignal(line[12], kind));
            var first = TrainTests.Start(simulation, depot, line[19], line[0]);
            first.Orders.All[0].FullLoad = true;
            var second = TrainTests.Start(simulation, depot, line[19], line[0]);
            TrainTests.RunUntilAt(simulation, first, line[19]);
            for (int i = 0; i < 400 && second.State != TrainState.Waiting; i++) simulation.Step();
            Assert.AreEqual(TrainState.Waiting, second.State);
            return second;
        }

        /// <summary>Runs until the train is no longer waiting where it is, and returns the days that took.</summary>
        private static float DaysUntilItMoves(Simulation simulation, Train train, float limitDays)
        {
            var where = TrainTests.Front(train);
            for (int i = 0; i * Simulation.StepSeconds < limitDays * simulation.Settings.daySeconds; i++)
            {
                simulation.Step();
                TrainTests.AssertApart(simulation);
                if (!TrainTests.Front(train).Equals(where)) return i * Simulation.StepSeconds / simulation.Settings.daySeconds;
            }
            return float.MaxValue;
        }

        [Test]
        public void AStuckTrainTurnsBackAfterAWhile()
        {
            var second = Held(out var simulation, out var line, true);
            float days = DaysUntilItMoves(simulation, second, 60f);
            Assert.That(days, Is.InRange(20f, 32f));
            Assert.Less(TrainTests.Front(second).X, line[11].X, "Its other end leads now.");
        }

        [Test]
        public void WithTheSettingOffItWaitsForEver()
        {
            var second = Held(out var simulation, out _, false);
            Assert.AreEqual(float.MaxValue, DaysUntilItMoves(simulation, second, 120f));
        }

        [Test]
        public void AOneWayBlockSignalIsGivenLessTime()
        {
            var second = Held(out var simulation, out _, true, SignalType.Block);
            Assert.IsTrue(simulation.Signals.ContainsKey(TrainTests.Front(second).Offset(1, 0)));
            float days = DaysUntilItMoves(simulation, second, 60f);
            Assert.That(days, Is.InRange(5f, 17f), "A one-way block signal waits 15 days.");
        }

        [Test]
        public void ATrainThatBackedOffComesAgain()
        {
            var second = Held(out var simulation, out var line, true);
            DaysUntilItMoves(simulation, second, 60f);
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            SaveTests.AssertSame(simulation, loaded);
            // It can go no further back than the one-way signal, so it turns again there.
            TrainTests.RunUntilAt(simulation, second, line[11]);
            for (int i = 0; i < 100 && second.State != TrainState.Waiting; i++) simulation.Step();
            Assert.AreEqual(TrainState.Waiting, second.State);
        }

        [Test]
        public void TrainsFacingEachOtherAcrossATwoWaySignalDoNotWait()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 1000000, vehicleBreakdowns = 0 });
            var line = TrainTests.Line(simulation, 20);
            var east = line[19].Offset(1, 0);
            Ok(simulation.BuildDepot(east));
            // Three clicks: one way, the other way, then both.
            for (int i = 0; i < 3; i++) Ok(simulation.BuildSignal(line[10], SignalType.Block));
            Assert.IsFalse(simulation.Signals[line[10]].OneWay);
            var first = TrainTests.Start(simulation, line[0].Offset(-1, 0), line[19]);
            var second = TrainTests.Start(simulation, east, line[0]);
            float waited = 0f;
            bool turned = false;
            for (int i = 0; i < 1200 && !turned; i++)
            {
                simulation.Step();
                TrainTests.AssertApart(simulation);
                if (first.State == TrainState.Waiting && second.State == TrainState.Waiting) waited += Simulation.StepSeconds;
                turned = waited > 0f && (first.State == TrainState.Running || second.State == TrainState.Running);
            }
            Assert.IsTrue(turned);
            Assert.Less(waited, simulation.Settings.daySeconds, "One backs off at once.");
        }

        private static Simulation Road(out List<TileCoord> line, out Bus slow, out Bus fast, bool sideRoads = false)
        {
            var simulation = TransportTests.Rich();
            var corner = TransportTests.Open(simulation, 14, 3);
            line = new List<TileCoord>();
            for (int x = 0; x < 14; x++) line.Add(corner.Offset(x, 1));
            foreach (var tile in line) Ok(simulation.BuildRoad(tile));
            if (sideRoads)
            {
                for (int x = 1; x < 13; x++) Ok(simulation.BuildRoad(corner.Offset(x, 2 * (x % 2))));
            }
            var depot = line[1].Offset(0, -1);
            Ok(simulation.BuildRoadDepot(depot));
            Ok(simulation.BuildStop(line[0]));
            Ok(simulation.BuildStop(line[13]));
            Ok(simulation.BuyBus(simulation.StopAt(line[0]), simulation.StopAt(line[13])));
            slow = simulation.Buses[simulation.Buses.Count - 1];
            // Halfway along it is stopped, in everyone's way.
            for (int i = 0; i < 2000 && Where(slow) < line[7].X; i++) simulation.Step();
            Ok(simulation.StartStopVehicle(slow));
            Ok(simulation.BuyBus(simulation.StopAt(line[0]), simulation.StopAt(line[13])));
            fast = simulation.Buses[simulation.Buses.Count - 1];
            Assert.AreNotSame(slow, fast);
            return simulation;
        }

        private static float Where(RoadVehicle vehicle)
        {
            vehicle.GetSegment(out var from, out var to, out var fraction);
            return from.X + (to.X - from.X) * fraction;
        }

        [Test]
        public void ABusPassesAStandingOne()
        {
            var simulation = Road(out var line, out var slow, out var fast);
            bool passed = false;
            for (int i = 0; i < 2000 && Where(fast) < line[11].X; i++)
            {
                simulation.Step();
                if (!fast.Overtaking || passed) continue;
                passed = true;
                var loaded = SaveGame.Read(SaveGame.Write(simulation));
                SaveTests.AssertSame(simulation, loaded);
            }
            Assert.IsTrue(passed);
            Assert.Greater(Where(fast), Where(slow) + 2f);
            Assert.IsFalse(fast.Overtaking);
        }

        [Test]
        public void ThereIsNoPassingAtJunctions()
        {
            var simulation = Road(out _, out var slow, out var fast, sideRoads: true);
            for (int i = 0; i < 600; i++)
            {
                simulation.Step();
                Assert.IsFalse(fast.Overtaking);
            }
            Assert.Less(Where(fast), Where(slow));
        }
    }
}
