using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class ModelLifeTests
    {
        private static Simulation Game(int year, bool variation = true) => new Simulation(
            new GameSettings { startYear = year, startMoney = 10000000, modelVariation = variation, vehicleBreakdowns = 0 },
            SaveTests.Busy().Cargo.Content);

        private static EngineType Engine(Simulation game, string part) => game.Settings.engines.First(e => e.name.Contains(part));

        private static void RunTo(Simulation game, int year, int month)
        {
            while (game.Calendar.Date.Year * 12 + game.Calendar.Date.Month < year * 12 + month) game.Step();
        }

        [Test]
        public void OldModelsAreWithdrawnUnlessNeverToExpire()
        {
            var game = Game(2030);
            Assert.IsFalse(game.CanBuy(game.Settings.engines[0]));
            Assert.IsFalse(game.CanBuy(game.Settings.planes[0]));
            game.Settings.neverExpireVehicles = true;
            Assert.IsTrue(game.CanBuy(game.Settings.engines[0]));
            Assert.IsTrue(game.CanBuy(game.Settings.planes[0]));
        }

        [Test]
        public void ANewModelIsOfferedToOneCompanyForAYear()
        {
            var game = Game(1950);
            var bus = game.Buses[0];
            var next = game.Settings.roadVehicles.First(t => t.name == "Hereford Leopard Bus");
            ModelOffer offer = null;
            while (offer == null && game.Calendar.Date.Year < 1968)
            {
                game.Step();
                offer = game.OfferFor(0);
            }
            Assert.IsNotNull(offer);
            Assert.AreEqual(next.name, offer.Model);
            Assert.IsFalse(game.CanBuy(next));
            Assert.IsTrue(game.Execute(new AcceptOfferCommand(next.name)).Ok);
            Assert.IsTrue(game.CanBuy(next));
            Assert.IsFalse(game.CanBuy(next, 1));
            var loaded = SaveGame.Read(SaveGame.Write(game));
            Assert.IsTrue(loaded.CanBuy(loaded.RoadType(next.name)));
            SaveTests.AssertSame(game, loaded);
            Assert.IsNotNull(bus);
        }

        [Test]
        public void AVehicleCanBeNamedAndServicedOnItsOwnSchedule()
        {
            var game = Game(1950);
            var bus = game.Buses[0];
            Assert.IsTrue(game.Execute(new RenameVehicleCommand(bus, " Old Faithful ")).Ok);
            Assert.AreEqual("Old Faithful", bus.Name);
            Assert.IsFalse(game.Execute(new SetServiceIntervalCommand(bus, 5)).Ok);
            Assert.IsTrue(game.Execute(new SetServiceIntervalCommand(bus, 150)).Ok);
            var loaded = SaveGame.Read(SaveGame.Write(game));
            Assert.AreEqual("Old Faithful", loaded.Buses[0].Name);
            Assert.AreEqual(150, loaded.Buses[0].ServiceIntervalDays);
        }

        [Test]
        public void ABusCanBeStoppedTurnedRoundAndSentToADepot()
        {
            var game = Game(1950);
            var bus = game.Buses[0];
            for (int i = 0; i < 40; i++) game.Step();
            Assert.IsTrue(game.Execute(new StartStopRoadVehicleCommand(bus)).Ok);
            float at = bus.Position;
            for (int i = 0; i < 100; i++) game.Step();
            Assert.AreEqual(at, bus.Position);
            Assert.IsTrue(game.Execute(new StartStopRoadVehicleCommand(bus)).Ok);

            for (int i = 0; i < 5000 && (bus.AtStop || bus.Position < 1f); i++) game.Step();
            bus.GetSegment(out var from, out var to, out _);
            Assert.IsTrue(game.Execute(new TurnRoadVehicleCommand(bus)).Ok);
            bus.GetSegment(out var back, out var towards, out _);
            Assert.AreEqual(to, back);
            Assert.AreEqual(from, towards);

            Assert.IsTrue(game.Execute(new SendRoadVehicleToDepotCommand(bus)).Ok);
            for (int i = 0; i < 20000 && !bus.Parked; i++) game.Step();
            Assert.IsTrue(bus.Parked);
            Assert.IsTrue(game.Execute(new StartStopRoadVehicleCommand(bus)).Ok);
            for (int i = 0; i < 20000 && !bus.AtStop; i++) game.Step();
            Assert.IsTrue(bus.AtStop);
        }

        [Test]
        public void AMultipleUnitHasAnEngineAtEachEndAndSeatsOfItsOwn()
        {
            var game = Game(1960, false);
            var unit = Engine(game, "Manley");
            var simulation = TransportTests.Rich(1960);
            var line = TrainTests.Line(simulation, 14);
            Assert.IsTrue(simulation.BuyTrain(line[0].Offset(-1, 0), Engine(simulation, "Manley"), 0).Ok);
            var train = simulation.Trains[0];
            Assert.AreEqual(1, train.Cars);
            Assert.AreEqual(2, train.Units);
            Assert.AreEqual(76, simulation.Seats(train));
            TrainTests.Start(simulation, line[0].Offset(-1, 0), line[13], line[0]);
            for (int i = 0; i < 4000; i++) simulation.Step();
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));
            Assert.IsTrue(unit.dualHeaded);
        }

        [Test]
        public void PassengerAircraftCarryMailToo()
        {
            Assert.IsTrue(CraftType.Planes().Where(p => p.passengers > 0).All(p => p.mail > 0));
            Assert.IsTrue(CraftType.Ships().All(s => s.mail == 0 && s.life > 0));
        }
    }
}
