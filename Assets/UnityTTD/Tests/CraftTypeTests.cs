using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class CraftTypeTests
    {
        [Test]
        public void TheShopsHaveOpenTtdsTemperateShipsAndAircraft()
        {
            Assert.AreEqual(7, CraftType.Ships().Length);
            Assert.AreEqual(35, CraftType.Planes().Length);
            Assert.AreEqual(2, CraftType.Planes().Count(p => p.helicopter));
            var all = CraftType.Ships().Concat(CraftType.Planes()).ToList();
            Assert.AreEqual(all.Count, all.Select(t => t.name).Distinct().Count());
        }

        [Test]
        public void ATankerCarriesOnlyOil()
        {
            var tanker = CraftType.Ships().First(t => t.name == "MPS Oil Tanker");
            Assert.IsTrue(tanker.Carries("oil"));
            Assert.IsFalse(tanker.Carries("coal"));
            Assert.IsFalse(tanker.Carries(null));

            var simulation = TransportTests.Rich();
            var (_, _, depot) = TransportTests.Canal(simulation);
            var type = simulation.Settings.ships.First(t => t.name == tanker.name);
            Assert.IsFalse(simulation.BuyShip(depot, type, "coal").Ok);
            Assert.IsFalse(simulation.BuyShip(depot, type).Ok);
        }

        [Test]
        public void ASavedListOfTheFirstFourBecomesTheWholeList()
        {
            var first = new[]
            {
                new CraftType { name = "Harbour ferry" }, new CraftType { name = "Coaster" },
                new CraftType { name = "Hovercraft" }, new CraftType { name = "Motor freighter" },
            };
            var all = CraftType.Ships();
            Assert.AreSame(all, CraftType.UpToDate(first, all));
            var own = new[] { new CraftType { name = "Raft" } };
            Assert.AreSame(own, CraftType.UpToDate(own, all));
            Assert.AreEqual("MPS Passenger Ferry", CraftType.CurrentName("Harbour ferry"));
        }

        [Test]
        public void AnOlderGameWithAShipLoadsUnderItsNewName()
        {
            var simulation = TransportTests.Rich();
            var (_, _, depot) = TransportTests.Canal(simulation);
            simulation.Settings.ships = new[]
            {
                new CraftType("Harbour ferry", 1926, 18281, 1477, 0.57f, 100, 0, 3669),
                new CraftType("Coaster", 1927, 24375, 2461, 0.43f, 0, 160, 3677),
                new CraftType("Hovercraft", 1967, 28184, 3117, 2f, 100, 0, 3685),
                new CraftType("Motor freighter", 1974, 27422, 1854, 0.71f, 0, 190, 3693),
            };
            Assert.IsTrue(simulation.BuyShip(depot, simulation.Settings.ships[0]).Ok);

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(7, loaded.Settings.ships.Length);
            Assert.AreEqual("MPS Passenger Ferry", loaded.Ships[0].Type.name);
            Assert.AreEqual(3685, loaded.Ships[0].Type.model);
        }
    }
}
