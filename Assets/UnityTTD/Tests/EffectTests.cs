using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class EffectTests
    {
        /// <summary>
        /// Rounded, because the Unity editor's runtime divides at a higher precision than .NET does
        /// and would else come out one step short.
        /// </summary>
        private static int Steps(float seconds) => (int)System.Math.Round(seconds / Simulation.StepSeconds);

        /// <summary>Plays on, looking after every step, and notes every kind of puff seen.</summary>
        private static HashSet<EffectKind> Watch(Simulation simulation, EffectWatcher watcher, float seconds)
        {
            var seen = new HashSet<EffectKind>();
            for (int i = 0; i < Steps(seconds); i++)
            {
                simulation.Step();
                watcher.Update();
                foreach (var puff in watcher.Puffs) seen.Add(puff.Kind);
            }
            return seen;
        }

        private static (Simulation, Train) Running(int engine)
        {
            var simulation = new Simulation(new GameSettings { startMoney = 1000000, startYear = 2000, vehicleBreakdowns = 0, neverExpireVehicles = true });
            var line = TrainTests.Line(simulation);
            var depot = line[0].Offset(-1, 0);
            Assert.IsTrue(simulation.BuyTrain(depot, simulation.Settings.engines[engine], 2).Ok);
            var train = simulation.Trains[0];
            Assert.IsTrue(simulation.AddOrder(train, line[line.Count - 1]).Ok);
            Assert.IsTrue(simulation.AddOrder(train, line[0]).Ok);
            return (simulation, train);
        }

        [TestCase(0, EffectKind.Steam)]
        [TestCase(4, EffectKind.Diesel)]
        public void AnEngineSmokesOnlyWhileItRuns(int engine, EffectKind smoke)
        {
            var (simulation, train) = Running(engine);
            var watcher = new EffectWatcher(simulation);
            Assert.IsEmpty(Watch(simulation, watcher, 3f), "Standing in its depot.");

            Assert.IsTrue(simulation.StartStopTrain(train).Ok);
            CollectionAssert.AreEquivalent(new[] { smoke }, Watch(simulation, watcher, 8f));
        }

        [Test]
        public void NothingMovesWhileTheGameIsPaused()
        {
            var (simulation, train) = Running(0);
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);
            var watcher = new EffectWatcher(simulation);
            Watch(simulation, watcher, 4f);
            var before = watcher.Puffs.Select(p => (p.Age, p.X, p.Y)).ToList();
            Assert.IsNotEmpty(before);
            for (int i = 0; i < 100; i++) watcher.Update();
            CollectionAssert.AreEqual(before, watcher.Puffs.Select(p => (p.Age, p.X, p.Y)).ToList());
        }

        [Test]
        public void LookingChangesNothingInTheGame()
        {
            var (watched, first) = Running(4);
            var (alone, second) = Running(4);
            Assert.IsTrue(watched.StartStopTrain(first).Ok);
            Assert.IsTrue(alone.StartStopTrain(second).Ok);
            Watch(watched, new EffectWatcher(watched), 20f);
            for (int i = 0; i < Steps(20f); i++) alone.Step();
            Assert.AreEqual(StateHash.Of(alone), StateHash.Of(watched));
        }

        [Test]
        public void ADisasterBlowsUpOnceAndTheFireDiesDown()
        {
            var (simulation, train) = Running(0);
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);
            var watcher = new EffectWatcher(simulation);
            Watch(simulation, watcher, 3f);
            simulation.BigUfoLands();
            var seen = Watch(simulation, watcher, 0.5f);
            CollectionAssert.Contains(seen, EffectKind.ExplosionLarge);
            Watch(simulation, watcher, 20f);
            Assert.IsFalse(watcher.Puffs.Any(p => p.Kind == EffectKind.ExplosionLarge || p.Kind == EffectKind.ExplosionSmall));
        }

        [Test]
        public void PuffsLastAsLongAsInOpenTtd()
        {
            // Ticks each kind is on screen.
            var lasts = new Dictionary<EffectKind, int>
            {
                { EffectKind.Steam, 72 }, { EffectKind.Diesel, 41 }, { EffectKind.Spark, 18 },
                { EffectKind.ExplosionLarge, 64 }, { EffectKind.ExplosionSmall, 48 },
            };
            foreach (var pair in lasts)
            {
                var puff = new Puff { Kind = pair.Key };
                puff.Age = (pair.Value - 0.5f) * Puff.TickSeconds;
                Assert.AreEqual(Puff.Frames(pair.Key) - 1, puff.Frame, pair.Key.ToString());
                puff.Age = (pair.Value + 0.5f) * Puff.TickSeconds;
                Assert.AreEqual(-1, puff.Frame, pair.Key.ToString());
            }
        }

        [Test]
        public void OnlyThePowerStationsTurbineHallSmokes()
        {
            Assert.IsTrue(EffectWatcher.Chimney("power_station", 1, out _, out _, out _));
            Assert.IsTrue(EffectWatcher.Chimney("power_station", 5, out _, out _, out _));
            Assert.IsFalse(EffectWatcher.Chimney("power_station", 0, out _, out _, out _));
            Assert.IsFalse(EffectWatcher.Chimney("sawmill", 1, out _, out _, out _));

            var simulation = new Simulation(new GameSettings(), CargoTests.TestContent());
            var watcher = new EffectWatcher(simulation);
            Watch(simulation, watcher, 1f);
            int chimneys = simulation.Cargo.Industries.Where(i => i.Type.id == "power_station").Sum(i => (i.Cells.Count + 2) / 4);
            Assert.AreEqual(chimneys, watcher.Puffs.Count(p => p.Kind == EffectKind.Chimney));
        }
    }
}
