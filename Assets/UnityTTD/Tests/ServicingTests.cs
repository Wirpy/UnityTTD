using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class ServicingTests
    {
        private static Simulation Game(int breakdowns) => new Simulation(
            new GameSettings { startYear = 1950, startMoney = 10000000, vehicleBreakdowns = breakdowns, serviceIntervalDays = 150, daySeconds = 1f },
            SaveTests.Busy().Cargo.Content);

        [Test]
        public void IntervalsCanBeSetInDaysOrPercentForOneVehicleOrAll()
        {
            var game = Game(0);
            var bus = game.Buses[0];
            Assert.AreEqual((150, false), game.ServiceIntervalOf(bus));

            Assert.IsFalse(game.Execute(new SetServiceIntervalCommand(bus, 95, true)).Ok);
            Assert.IsTrue(game.Execute(new SetServiceIntervalCommand(bus, 20, true)).Ok);
            var loaded = SaveGame.Read(SaveGame.Write(game));
            Assert.AreEqual((20, true), loaded.ServiceIntervalOf(loaded.Buses[0]));

            Assert.IsTrue(game.Execute(new SetServiceIntervalCommand(bus, 0)).Ok);
            Assert.IsTrue(game.Execute(new SetRuleCommand(GameRule.ServiceInPercent, 1)).Ok);
            Assert.AreEqual((50, true), game.ServiceIntervalOf(bus));
            Assert.IsTrue(game.Execute(new SetRuleCommand(GameRule.ServiceInPercent, 0)).Ok);
            Assert.AreEqual((150, false), game.ServiceIntervalOf(bus));
            Assert.AreEqual(360, game.Settings.shipServiceDays);
        }

        [Test]
        public void BreakdownsAreCountedFromTheLastService()
        {
            var game = Game(2);
            var bus = game.Buses[0];
            Assert.IsTrue(game.Execute(new SetServiceIntervalCommand(bus, 800)).Ok);
            for (int i = 0; i < 100000 && game.FactsOf(bus).BreakdownsSinceService == 0; i++) game.Step();
            Assert.Greater(game.FactsOf(bus).BreakdownsSinceService, 0);
            var loaded = SaveGame.Read(SaveGame.Write(game));
            Assert.AreEqual(game.FactsOf(bus).BreakdownsSinceService, loaded.FactsOf(loaded.Buses[0]).BreakdownsSinceService);
        }

        [Test]
        public void TractiveEffortComesFromTheWeightOnTheEngines()
        {
            var engine = EngineType.Defaults()[0];
            Assert.AreEqual(76, engine.tractiveEffort);
            Assert.AreEqual(137f, engine.weight * engine.tractiveEffort * 9.8f / 256f, 0.5f);
        }
    }
}
