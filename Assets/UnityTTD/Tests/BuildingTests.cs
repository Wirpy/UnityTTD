using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class BuildingTests
    {
        private static IEnumerable<TileCoord> Tiles(Simulation s)
        {
            for (int y = 0; y < s.Map.Height; y++)
            {
                for (int x = 0; x < s.Map.Width; x++) yield return new TileCoord(x, y);
            }
        }

        private static void Run(Simulation s, float seconds)
        {
            for (float t = 0f; t < seconds; t += Simulation.StepSeconds) s.Step();
        }

        /// <summary>A town grown until it has every kind of large building.</summary>
        private static Simulation BigTown(int year = 1990)
        {
            var s = new Simulation(new GameSettings { mapSize = 96, startYear = year, townGrowthRate = 0 });
            for (int i = 0; i < 6000; i++) s.Grow(s.Towns[0]);
            return s;
        }

        [Test]
        public void ANewHouseGoesUpInStages()
        {
            var s = new Simulation(new GameSettings { townGrowthRate = 0 });
            var town = s.Towns[0];
            int before = town.Houses;
            while (town.Houses == before) s.Grow(town);
            var site = Tiles(s).First(t => s.Map.BuildingAt(t) != null);

            Assert.IsFalse(s.Map.IsFinishedHouse(site));
            var building = s.Map.BuildingAt(site);
            for (int stage = 0; stage < Building.Finished; stage++)
            {
                Assert.AreEqual(stage, building.Stage);
                s.TakeChangedTiles();
                Run(s, s.SecondsPerStage + 0.2f);
                CollectionAssert.Contains(s.TakeChangedTiles(), site);
            }
            Assert.IsTrue(s.Map.IsFinishedHouse(site));
        }

        [Test]
        public void BigTownsGetLargeBuildingsThatStandOnFlatGround()
        {
            var s = BigTown();
            var all = s.Map.Buildings.ToList();
            foreach (BuildingKind kind in new[] { BuildingKind.Church, BuildingKind.Stadium, BuildingKind.Theatre, BuildingKind.Hotel, BuildingKind.Mall })
            {
                Assert.IsTrue(all.Any(b => b.Kind == kind), $"no {kind}");
            }
            Assert.AreEqual(1, all.Count(b => b.Kind == BuildingKind.Church));
            Assert.AreEqual(1, all.Count(b => b.Kind == BuildingKind.Stadium));
            foreach (var building in all)
            {
                for (int y = 0; y < building.Depth; y++)
                {
                    for (int x = 0; x < building.Width; x++)
                    {
                        var tile = building.Tile.Offset(x, y);
                        Assert.AreEqual(TileType.House, s.Map[tile]);
                        Assert.AreSame(building, s.Map.BuildingAt(tile));
                        Assert.IsTrue(s.Map.IsFlat(tile));
                    }
                }
            }
        }

        [Test]
        public void HotelsAndMallsWaitForTheirTime()
        {
            var all = BigTown(1950).Map.Buildings.ToList();
            Assert.IsFalse(all.Any(b => b.Kind == BuildingKind.Hotel || b.Kind == BuildingKind.Mall));
        }

        [Test]
        public void ALargeBuildingComesDownWholeAndSurvivesALoad()
        {
            var s = BigTown();
            var stadium = s.Map.Buildings.First(b => b.Kind == BuildingKind.Stadium);
            var town = s.Towns[0];
            var loaded = SaveGame.Read(SaveGame.Write(s));
            SaveTests.AssertSame(s, loaded);

            int houses = town.Houses;
            s.Settings.townCouncilTolerance = 3;
            var result = s.DemolishHouse(stadium.Tile.Offset(1, 1));
            Assert.IsTrue(result.Ok, result.Error);
            Assert.AreEqual(houses - 1, town.Houses);
            for (int y = 0; y < 2; y++)
            {
                for (int x = 0; x < 2; x++)
                {
                    Assert.AreEqual(TileType.Grass, s.Map[stadium.Tile.Offset(x, y)]);
                    Assert.IsNull(s.Map.BuildingAt(stadium.Tile.Offset(x, y)));
                }
            }
        }

        [Test]
        public void GrowingTownsReplaceOldHouses()
        {
            var s = new Simulation(new GameSettings { townGrowthRate = 0, mapSize = 64 });
            var town = s.Towns[0];
            var was = Tiles(s).Where(t => s.Map[t] == TileType.House).ToList();
            for (int i = 0; i < 10; i++) s.Rebuild(town);

            Assert.IsTrue(s.Map.Buildings.Any(b => b.Rebuilt > 0));
            Assert.That(town.Houses, Is.InRange(was.Count - 10 - 24, was.Count));
        }
    }
}
