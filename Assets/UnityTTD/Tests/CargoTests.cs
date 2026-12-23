using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class CargoTests
    {
        private static Content TestContent() => new Content
        {
            cargo = new[]
            {
                new CargoType { id = "coal", name = "Coal", pricePerUnitPerTile = 0.6f },
                new CargoType { id = "goods", name = "Goods", pricePerUnitPerTile = 1f },
            },
            industries = new[]
            {
                new IndustryType { id = "mine", name = "Mine", produces = "coal", unitsPerSecond = 1f, maxStock = 100 },
                new IndustryType { id = "plant", name = "Plant", accepts = new[] { "coal" } },
                new IndustryType { id = "factory", name = "Factory", produces = "goods", accepts = new[] { "coal" }, unitsPerSecond = 1f, maxStock = 100 },
            },
        };

        private static Simulation NewGame(int seed = 1) =>
            new Simulation(new GameSettings { seed = seed, startMoney = 100000 }, TestContent());

        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        private static Industry Named(Simulation simulation, string id)
        {
            foreach (var industry in simulation.Cargo.Industries)
            {
                if (industry.Type.id == id) return industry;
            }
            Assert.Fail($"No {id} on the map.");
            return null;
        }

        /// <summary>Builds road from beside one industry to beside another, with a truck stop at each end.</summary>
        private static (TruckStop, TruckStop) Connect(Simulation simulation, Industry a, Industry b)
        {
            var map = simulation.Map;
            TileCoord Beside(Industry industry)
            {
                foreach (var n in map.Neighbours(industry.Tile))
                {
                    if (map[n] != TileType.Water && map[n] != TileType.Industry) return n;
                }
                Assert.Fail("Industry is walled in.");
                return default;
            }

            var from = Beside(a);
            var to = Beside(b);
            var path = PathFinder.Find(map, from, to,
                t => map[t] != TileType.Water && map[t] != TileType.House && map[t] != TileType.Industry);
            Assert.IsNotNull(path, "No way to build between the industries.");
            foreach (var tile in path)
            {
                if (map[tile] != TileType.Road) Assert.IsTrue(simulation.BuildRoad(tile).Ok);
            }
            Assert.IsTrue(simulation.BuildTruckStop(from).Ok);
            Assert.IsTrue(simulation.BuildTruckStop(to).Ok);
            return (simulation.TruckStopAt(from), simulation.TruckStopAt(to));
        }

        [Test]
        public void EverySeedPlacesEveryIndustryAndTheyCanBeConnected()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var simulation = NewGame(seed);
                Assert.AreEqual(3, simulation.Cargo.Industries.Count, $"seed {seed}");
                Connect(simulation, Named(simulation, "mine"), Named(simulation, "plant"));
            }
        }

        [Test]
        public void TruckCarriesCoalToThePowerStationAndGetsPaid()
        {
            var simulation = NewGame();
            var (from, to) = Connect(simulation, Named(simulation, "mine"), Named(simulation, "plant"));
            Assert.IsTrue(simulation.BuyTruck(from, to).Ok);
            Assert.AreEqual("coal", simulation.Trucks[0].CargoId);

            double earned = simulation.Company.TotalEarned;
            var withoutTruck = NewGame();
            Run(simulation, 120f);
            Run(withoutTruck, 120f);

            Assert.Greater(Named(simulation, "plant").Received, 0);
            Assert.AreEqual(0, Named(simulation, "plant").Received % simulation.Settings.truckCapacity, "Trucks leave full.");
            Assert.Greater(simulation.Company.TotalEarned - earned, withoutTruck.Company.TotalEarned);
        }

        [Test]
        public void AFactoryTurnsDeliveriesIntoGoods()
        {
            var simulation = NewGame();
            var factory = Named(simulation, "factory");
            Run(simulation, 10f);
            Assert.AreEqual(0, factory.Stock, "Nothing delivered yet.");

            Assert.AreEqual(5, simulation.Cargo.Deliver(factory.Tile, 0, "coal", 5));
            Run(simulation, 30f);
            Assert.That(factory.Stock, Is.InRange(4, 5));
        }

        [Test]
        public void StockIsCappedAndCanOnlyBeTakenOnce()
        {
            var simulation = NewGame();
            var mine = Named(simulation, "mine");
            Run(simulation, 200f);
            Assert.AreEqual(100, mine.Stock);
            Assert.AreEqual(100, simulation.Cargo.Take(mine.Tile, 3, "coal", 500));
            Assert.AreEqual(0, simulation.Cargo.Take(mine.Tile, 3, "coal", 500));
        }

        [Test]
        public void RefusedTruckActionsSayWhyAndCostNothing()
        {
            var simulation = NewGame();
            var (from, to) = Connect(simulation, Named(simulation, "mine"), Named(simulation, "plant"));
            double money = simulation.Company.Money;

            Assert.IsFalse(simulation.BuyTruck(to, from).Ok, "The plant produces nothing.");
            Assert.IsFalse(simulation.BuyTruck(from, from).Ok);
            Assert.IsFalse(simulation.BuildStop(from.Tile).Ok);
            Assert.IsFalse(simulation.RemoveRoad(from.Tile).Ok);
            Assert.IsFalse(simulation.BuildTruckStop(simulation.Towns[0].Centre).Ok, "No industry in reach.");
            Assert.AreEqual(money, simulation.Company.Money);
        }

        [Test]
        public void MistakesInTheContentFileAreExplained()
        {
            Assert.IsEmpty(TestContent().Problems());
            var broken = TestContent();
            broken.industries[0].produces = "gold";
            broken.cargo[0].pricePerUnitPerTile = 0f;
            Assert.AreEqual(2, broken.Problems().Count, string.Join(" ", broken.Problems()));
        }
    }
}
