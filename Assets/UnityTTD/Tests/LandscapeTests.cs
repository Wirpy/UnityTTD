using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class LandscapeTests
    {
        private static GameSettings Dressed(int seed = 1) => new GameSettings
        {
            seed = seed, mapSize = 64, hillHeight = 4, seaCoasts = 1,
            roughAndRocks = true, farmFields = true, landmarks = true, treeGrowth = true,
        };

        private static Content Farming() => new Content
        {
            cargo = CargoTests.TestContent().cargo,
            industries = new[] { new IndustryType { id = "farm", name = "Farm", count = 2, shapes = new[] { "XX/XX" } } },
        };

        private static IEnumerable<TileCoord> Tiles(Simulation s)
        {
            for (int y = 0; y < s.Map.Height; y++)
            {
                for (int x = 0; x < s.Map.Width; x++) yield return new TileCoord(x, y);
            }
        }

        private static void RunMonths(Simulation s, int months)
        {
            for (int i = 0; i < (int)(months * 31 * s.Settings.daySeconds / Simulation.StepSeconds); i++) s.Step();
        }

        [Test]
        public void ANewMapHasRocksFieldsLighthousesAndTransmitters()
        {
            var s = new Simulation(Dressed(), Farming());
            foreach (var cover in new[] { GroundCover.Rough, GroundCover.Rocks })
            {
                Assert.IsTrue(Tiles(s).Any(t => s.Map.CoverAt(t) == cover), $"no {cover}");
            }
            Assert.IsTrue(Tiles(s).Any(s.Map.IsField), "no fields");
            Assert.IsTrue(Tiles(s).Any(t => s.Map[t] == TileType.Lighthouse), "no lighthouse");
            Assert.IsTrue(Tiles(s).Any(t => s.Map[t] == TileType.Transmitter), "no transmitter");
            foreach (var t in Tiles(s).Where(t => s.Map.CoverAt(t) != GroundCover.None)) Assert.AreEqual(TileType.Grass, s.Map[t]);
        }

        [Test]
        public void TreesSpreadWithoutOverrunningTheMapAndPlantedOnesStartYoung()
        {
            var s = new Simulation(Dressed(), Farming());
            var spot = Tiles(s).First(t => s.Map[t] == TileType.Grass && s.Map.CoverAt(t) == GroundCover.None && !s.Map.UnderBridge(t));
            Assert.IsTrue(s.PlantTrees(spot, spot).Ok);
            Assert.Greater(s.Map.TreeMonthsToGrow(spot), 0);

            var before = Tiles(s).Where(t => s.Map[t] == TileType.Trees).ToList();
            RunMonths(s, 24);
            var after = Tiles(s).Where(t => s.Map[t] == TileType.Trees).ToList();
            Assert.IsTrue(after.Except(before).Any(), "no new trees");
            Assert.LessOrEqual(after.Count, s.Map.Area / 4);
            Assert.AreEqual(0, s.Map.TreeMonthsToGrow(spot));
        }

        [Test]
        public void TheViewHearsOfEveryTreeThatChangesAndOnlyRedrawsGroundThatLooksDifferent()
        {
            var s = new Simulation(Dressed(), Farming());
            s.TakeChangedTiles();
            s.TakeChangedWoods();
            (TileType, GroundCover, int) Look(TileCoord t) => (s.Map[t], s.Map.CoverAt(t), s.Map.TreeMonthsToGrow(t));
            var before = Tiles(s).ToDictionary(t => t, Look);
            RunMonths(s, 24);

            var whole = new HashSet<TileCoord>(s.TakeChangedTiles());
            var woods = new HashSet<TileCoord>(s.TakeChangedWoods());
            Assert.IsNotEmpty(woods);
            foreach (var t in Tiles(s))
            {
                if (!Look(t).Equals(before[t])) Assert.IsTrue(whole.Contains(t) || woods.Contains(t), $"{t.X},{t.Y} changed unseen");
                if (before[t].Item2 == GroundCover.Rough && s.Map[t] == TileType.Trees) Assert.IsTrue(whole.Contains(t), $"{t.X},{t.Y} still looks rough");
            }
            Assert.IsEmpty(s.TakeChangedWoods());
        }

        [Test]
        public void RocksCostMoreToBuildOn()
        {
            var s = new Simulation(Dressed(), Farming());
            var rocks = Tiles(s).First(t => s.Map.CoverAt(t) == GroundCover.Rocks && s.Map.IsFlat(t));
            Assert.IsFalse(s.PlantTrees(rocks, rocks).Ok);
            double before = s.Company.Money;
            Assert.IsTrue(s.BuyLand(rocks, rocks).Ok);
            Assert.AreEqual(s.Settings.buyLandCost + s.Settings.clearRocksCost, before - s.Company.Money, 0.5);
            Assert.AreEqual(GroundCover.None, s.Map.CoverAt(rocks));
        }

        [Test]
        public void TheCountrysideSurvivesASave()
        {
            var s = new Simulation(Dressed(), Farming());
            RunMonths(s, 3);
            var loaded = SaveGame.Read(SaveGame.Write(s));
            foreach (var t in Tiles(s))
            {
                Assert.AreEqual(s.Map.CoverAt(t), loaded.Map.CoverAt(t));
                Assert.AreEqual(s.Map.TreeMonthsToGrow(t), loaded.Map.TreeMonthsToGrow(t));
            }
            RunMonths(s, 6);
            RunMonths(loaded, 6);
            foreach (var t in Tiles(s)) Assert.AreEqual(s.Map[t], loaded.Map[t], t.ToString());
        }

        [Test]
        public void LandCanRiseFarAboveFifteenLevels()
        {
            var s = new Simulation(new GameSettings { startMoney = 100000000, mapSize = 96, hillHeight = 24 });
            Assert.Greater(s.Map.HighestPoint, 15);

        }

        [Test]
        public void SomeTownsAreCitiesWhichStartLarger()
        {
            var cities = Enumerable.Range(0, 20)
                .SelectMany(seed => new Simulation(new GameSettings { seed = seed, mapSize = 64, largerTowns = 4 }).Towns)
                .ToList();
            Assert.IsTrue(cities.Any(t => t.City) && cities.Any(t => !t.City));
            Assert.Greater(cities.Where(t => t.City).Average(t => t.Houses), 1.7 * cities.Where(t => !t.City).Average(t => t.Houses));
        }

        [Test]
        public void GridTownsKeepTheirStreetsAndBuildBetweenThem([Values(2, 3)] int layout)
        {
            var s = new Simulation(new GameSettings { mapSize = 96, townRoadLayout = layout });
            var town = s.Towns[0];
            for (int i = 0; i < 300; i++) s.Grow(town);
            int period = layout + 1;
            var houses = Tiles(s).Where(t => s.Map[t] == TileType.House && town.Centre.ManhattanDistance(t) < 30).ToList();
            Assert.Greater(houses.Count, 30);
            foreach (var house in houses)
            {
                Assert.AreNotEqual(0, (house.X - town.Centre.X) % period, house.ToString());
                Assert.AreNotEqual(0, (house.Y - town.Centre.Y) % period, house.ToString());
            }
        }

        [Test]
        public void TownsBridgeRivers()
        {
            int bridged = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                var s = new Simulation(new GameSettings { seed = seed, mapSize = 64, rivers = 2, hillHeight = 4 });
                foreach (var town in s.Towns)
                {
                    for (int i = 0; i < 600; i++) s.Grow(town);
                }
                foreach (var span in s.Map.Spans)
                {
                    Assert.IsTrue(s.IsTownRoad(span.A) && s.IsTownRoad(span.B), $"seed {seed}");
                    bridged++;
                }
            }
            Assert.Greater(bridged, 0);
        }

        [Test]
        public void TallerBuildingsHouseMorePeople()
        {
            var s = new Simulation(new GameSettings());
            var town = s.Towns[0];
            Assert.Greater(town.Population, town.Houses * 15);
            Assert.Greater(HouseType.Tall[0].Population, HouseType.Small[0].Population);
        }
    }
}
