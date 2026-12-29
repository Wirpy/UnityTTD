using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class WarningTests
    {
        private const float Month = 62f;

        private static Simulation Rich(System.Action<GameSettings> change = null)
        {
            var settings = new GameSettings { startMoney = 50000000, vehicleBreakdowns = 0 };
            change?.Invoke(settings);
            return new Simulation(settings, CargoTests.TestContent());
        }

        private static List<string> Run(Simulation simulation, float seconds)
        {
            var told = new List<string>();
            int seen = simulation.NewsPosted;
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++)
            {
                simulation.Step();
                for (int k = simulation.NewsPosted - seen; k > 0; k--) told.Add(simulation.News[simulation.News.Count - k].Text);
                seen = simulation.NewsPosted;
            }
            return told;
        }

        private static int Count(List<string> told, string words) => told.Count(text => text.Contains(words));

        [Test]
        public void ATrainSentToADepotSaysItIsWaitingThere()
        {
            var simulation = Rich();
            var line = TrainTests.Line(simulation, 14);
            var train = TrainTests.Start(simulation, line[0].Offset(-1, 0), line[13], line[0]);
            Run(simulation, 5f);
            Assert.IsTrue(simulation.SendToDepot(train).Ok);
            var told = Run(simulation, Month);
            Assert.AreEqual(TrainState.InDepot, train.State);
            Assert.AreEqual(1, Count(told, "Train 1 is waiting in the depot."));
        }

        [Test]
        public void AnOldVehicleIsToldOfAYearAheadAtTheEndAndAfter()
        {
            var simulation = Rich(s => { s.roadVehicleLifeYears = 2; s.autorenew = false; });
            var told = Run(simulation, Month * 12 * 3 + Month);
            Assert.AreEqual(1, Count(told, "Bus 1 is getting old."));
            Assert.AreEqual(1, Count(told, "Bus 1 is getting very old."));
            Assert.AreEqual(1, Count(told, "urgently needs replacing"));
        }

        [Test]
        public void OneStopIsTooFewOrdersAndIsToldOnce()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            Assert.IsTrue(simulation.RemoveOrder(bus, 1).Ok);
            var told = Run(simulation, Month * 3);
            Assert.AreEqual(1, Count(told, "Bus 1 has too few orders."));
        }

        [Test]
        public void ALossMakingOldVehicleIsToldOfAtNewYear()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            Assert.IsTrue(simulation.RemoveOrder(bus, 1).Ok);
            var told = Run(simulation, Month * 12 * 4);
            Assert.That(Count(told, "Bus 1 lost money last year."), Is.GreaterThan(0));
        }

        [Test]
        public void ComputerCompaniesAndNewGamesAreToldNothing()
        {
            var told = Run(Rich(), Month * 2);
            Assert.AreEqual(0, Count(told, "Bus 1"));
        }

        [Test]
        public void ATrainCutOffFromItsStationIsLost()
        {
            var simulation = Rich();
            var line = TrainTests.Line(simulation, 14);
            var depot = line[0].Offset(-1, 0);
            Assert.IsTrue(simulation.BuyTrain(depot, simulation.Settings.engines[0], 1).Ok);
            var train = simulation.Trains[0];
            Assert.IsTrue(simulation.AddOrder(train, line[13]).Ok);
            Assert.IsTrue(simulation.AddOrder(train, line[0]).Ok);
            var cut = simulation.RemoveRail(line[8]);
            Assert.IsTrue(cut.Ok, cut.Error ?? "");
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);
            var told = Run(simulation, Month);
            Assert.AreEqual(1, Count(told, "Train 1 is lost."));
        }

        [Test]
        public void AClosingIndustryGoesAMonthLaterAndTheStationSaysWhatItNoLongerTakes()
        {
            var simulation = Rich();
            var mine = CargoTests.Named(simulation, "mine");
            var power = CargoTests.Named(simulation, "plant");
            CargoTests.Connect(simulation, mine, power);
            Run(simulation, Month);
            power.AnnounceClosure();
            var told = Run(simulation, Month * 2);
            Assert.IsFalse(simulation.Cargo.Industries.Contains(power));
            Assert.That(Count(told, "no longer accepts: coal"), Is.EqualTo(1), string.Join("\n", told));
        }

        [Test]
        public void AnExplosionIsHeard()
        {
            var simulation = TransportTests.Rich(1940);
            var type = AirportType.Get("small");
            var map = simulation.Map;
            var tiles = Enumerable.Range(0, map.Width * map.Height).Select(i => new TileCoord(i % map.Width, i / map.Width));
            Assert.IsTrue(tiles.Any(t => simulation.BuildAirport(t, type).Ok));
            var watcher = new SoundWatcher(simulation);
            simulation.ZeppelinCrash();
            var heard = new List<SoundId>();
            watcher.Listen(heard);
            CollectionAssert.Contains(heard, SoundId.Explosion);
        }

        [Test]
        public void APlaylistOfOnesOwnPlaysOnlyWhatIsOnIt()
        {
            var options = new SoundOptions();
            var list = new Playlist(options, new[] { "a", "b", "c", "d" });
            list.Toggle(Playlist.Custom1, 3);
            list.Toggle(Playlist.Custom1, 1);
            options.playlist = Playlist.Custom1;
            CollectionAssert.AreEqual(new[] { 3, 1 }, list.Chosen());
            list.Pick(3);
            list.Next();
            Assert.AreEqual(1, list.Current);
            list.Next();
            Assert.AreEqual(3, list.Current);
            list.Previous();
            Assert.AreEqual(1, list.Current);

            options.playlist = Playlist.Custom2;
            Assert.AreEqual(4, list.Chosen().Count, "an empty list plays everything");

            options.playlist = Playlist.All;
            options.shuffle = true;
            for (int i = 0; i < 50; i++)
            {
                int before = list.Current;
                list.Next();
                Assert.AreNotEqual(before, list.Current);
            }
        }
    }
}
