using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class RoadVehicleTypeTests
    {
        private static Simulation Game(int year) => new Simulation(new GameSettings { startYear = year, modelVariation = false }, SaveTests.Busy().Cargo.Content);

        [Test]
        public void EveryTemperateCargoHasThreeTrucksAndThereAreFourBuses()
        {
            var types = RoadVehicleType.Defaults();
            Assert.AreEqual(4, types.Count(t => t.IsBus));
            foreach (var cargo in new[] { "coal", "mail", "oil", "livestock", "goods", "grain", "wood", "iron_ore", "steel", "valuables" })
            {
                CollectionAssert.AreEqual(new[] { 1, 2, 3 }, types.Where(t => t.cargo == cargo).Select(t => t.shape), cargo);
            }
            Assert.AreEqual(types.Length, types.Select(t => t.name).Distinct().Count());
            // The figures the game had before there was a choice.
            Assert.AreEqual(4921, types[0].price);
            Assert.AreEqual(426, types[0].runningCostPerYear);
            Assert.AreEqual(1f, types[0].tilesPerSecond);
        }

        [Test]
        public void NewerBusesComeAndOlderOnesGo()
        {
            CollectionAssert.IsEmpty(Game(1920).RoadTypesOnSale());
            Assert.AreEqual("MPS Regal Bus", Game(1950).NewestRoadType().name);
            CollectionAssert.AreEqual(new[] { "MPS Regal Bus", "Hereford Leopard Bus" }, Game(1965).RoadTypesOnSale().Select(t => t.name));
            CollectionAssert.AreEqual(new[] { "Foster Bus", "Foster MkII Superbus" }, Game(2030).RoadTypesOnSale().Select(t => t.name));
            Assert.AreEqual("Uhl Coal Truck", Game(1980).NewestRoadType("coal").name);
        }

        [Test]
        public void ABoughtBusIsTheOneAskedForAndSurvivesALoad()
        {
            var game = Game(1965);
            var from = game.Buses[0].Orders.All[0].Tile;
            var to = game.Buses[0].Orders.All[1].Tile;
            Assert.IsFalse(game.Execute(new BuyBusCommand(from, to, "Foster Bus")).Ok, "Not on sale until 1986.");
            Assert.IsFalse(game.Execute(new BuyBusCommand(from, to, "No such bus")).Ok);
            Assert.IsTrue(game.Execute(new BuyBusCommand(from, to, "MPS Regal Bus")).Ok);
            Assert.IsTrue(game.Execute(new BuyBusCommand(from, to)).Ok);
            Assert.AreEqual("MPS Regal Bus", game.Buses[1].Type.name);
            Assert.AreEqual("Hereford Leopard Bus", game.Buses[2].Type.name);
            var loaded = SaveGame.Read(SaveGame.Write(game));
            CollectionAssert.AreEqual(game.Buses.Select(b => b.Type.name), loaded.Buses.Select(b => b.Type.name));
        }

        [Test]
        public void ARuleReplacesABusWhenItCallsAtADepot()
        {
            var game = Game(1965);
            var bus = game.Buses[0];
            Assert.IsFalse(game.SetReplacement("MPS Regal Bus", "Uhl Coal Truck").Ok);
            Assert.IsTrue(game.SetReplacement("MPS Regal Bus", "Hereford Leopard Bus").Ok);
            for (int i = 0; i < 20000 && bus.Type.name == "MPS Regal Bus"; i++) game.Step();
            Assert.AreEqual("Hereford Leopard Bus", bus.Type.name);
        }
    }
}
