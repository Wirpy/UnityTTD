using System;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Disasters' targets, water and tunnel prices, industry spacing, ship docks, headquarters and town bridges.</summary>
    public class RuleTests
    {
        private static Content Chain() => new Content
        {
            cargo = new[] { new CargoType { id = "coal", name = "Coal", basePayment = 5000, fastPeriods = 7, slowPeriods = 255 } },
            industries = new[]
            {
                new IndustryType { id = "mine", name = "Coal mine", produces = "coal", unitsPerBatch = 10, count = 3, shapes = new[] { "XX/XX" }, farFrom = new[] { "plant" } },
                new IndustryType { id = "plant", name = "Power station", accepts = new[] { "coal" }, count = 3, shapes = new[] { "XX/XX" }, farFrom = new[] { "mine" } },
            },
        };

        private static Simulation Flat(GameSettings settings = null)
        {
            var simulation = new Simulation(settings ?? new GameSettings { startMoney = 10000000, vehicleBreakdowns = 0 });
            for (int y = 0; y < 20; y++)
            {
                for (int x = 0; x < 48; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (simulation.Map[tile] == TileType.Trees) simulation.Map[tile] = TileType.Grass;
                }
            }
            return simulation;
        }

        [Test]
        public void RelatedIndustriesStandWellApart()
        {
            for (int seed = 1; seed <= 5; seed++)
            {
                var simulation = new Simulation(new GameSettings { seed = seed, mapSize = 128 }, Chain());
                var industries = simulation.Cargo.Industries;
                Assert.Greater(industries.Count, 1);
                foreach (var a in industries)
                {
                    foreach (var b in industries)
                    {
                        if (a.Type == b.Type) continue;
                        Assert.Greater(Math.Max(Math.Abs(a.Tile.X - b.Tile.X), Math.Abs(a.Tile.Y - b.Tile.Y)), MapGenerator.ConflictReach);
                    }
                }
            }
        }

        [Test]
        public void WaterWorksCostWhatTheyDoInOpenTtd()
        {
            var settings = new GameSettings();
            Assert.AreEqual(3750, settings.canalCost);
            Assert.AreEqual(5625, settings.lockCost);
            Assert.AreEqual(7500, settings.aqueductTileCost);
            Assert.AreEqual(262, settings.dockCost);
            Assert.AreEqual(262, settings.buoyCost);
        }

        [Test]
        public void EachTileOfALongTunnelCostsMore()
        {
            var simulation = Flat();
            int Boring(int tiles) => simulation.TunnelPrice(tiles + 2, true) - simulation.TunnelPrice(2, true);
            Assert.Greater(Boring(20), 2 * Boring(10));
            Assert.Greater(Boring(64), 2 * Boring(32));
        }

        [Test]
        public void AStationServedByShipForgivesALongerWait()
        {
            int byRoad = 175, byShip = 175;
            for (int i = 0; i < 100; i++)
            {
                byRoad = StationRating.Next(byRoad, 12, 0, 5);
                byShip = StationRating.Next(byShip, 12, 0, 5, byShip: true);
            }
            Assert.AreEqual(90, byRoad);
            Assert.AreEqual(170, byShip);
        }

        [Test]
        public void ATownMindsItsBridgesFarMoreThanItsStreets()
        {
            var simulation = Flat();
            var from = new TileCoord(20, 4);
            var to = new TileCoord(26, 4);
            Assert.IsTrue(simulation.BuildBridge(from, to, true).Ok);
            var town = simulation.Towns[0];
            // Make it the town's bridge, as one the town built itself would be.
            var townRoads = (System.Collections.Generic.IDictionary<TileCoord, Town>)typeof(Simulation)
                .GetField("townRoads", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(simulation);
            townRoads[from] = townRoads[to] = town;
            town.ChangeRating(0, 1000, 1000);
            town.ChangeRating(0, -900, Town.LowestRating);
            Assert.IsFalse(simulation.RemoveRoad(from).Ok, "A rating of 100 is too low.");
            town.ChangeRating(0, 300, 1000);
            var removed = simulation.RemoveRoad(from);
            Assert.IsTrue(removed.Ok, removed.Error);
            Assert.AreEqual(150, town.Rating);
        }

        [Test]
        public void TheHeadquartersSendsPassengers()
        {
            var simulation = Flat();
            for (int x = 20; x < 28; x++) Assert.IsTrue(simulation.BuildRoad(new TileCoord(x, 4)).Ok);
            Assert.IsTrue(simulation.BuildHeadquarters(new TileCoord(22, 5)).Ok);
            var built = simulation.BuildStop(new TileCoord(23, 4));
            Assert.IsTrue(built.Ok, built.Error);
            var stop = simulation.StopAt(new TileCoord(23, 4));
            stop.Visit(0, 0);
            for (int i = 0; i < 4000; i++) simulation.Step();
            Assert.Greater(stop.Waiting, 0);
        }
    }
}
