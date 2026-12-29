using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class TownTests
    {
        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        private static int Count(Simulation s, TileType type)
        {
            int count = 0;
            for (int y = 0; y < s.Map.Height; y++)
            {
                for (int x = 0; x < s.Map.Width; x++)
                {
                    if (s.Map[new TileCoord(x, y)] == type) count++;
                }
            }
            return count;
        }

        private static TileCoord Find(Simulation s, System.Func<TileCoord, bool> wanted)
        {
            for (int y = 0; y < s.Map.Height; y++)
            {
                for (int x = 0; x < s.Map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (wanted(tile)) return tile;
                }
            }
            Assert.Fail("No such tile.");
            return default;
        }

        [Test]
        public void TownsBuildHousesAndStreetsThatStayTidy([Values(0, 4)] int hills)
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var s = new Simulation(new GameSettings { seed = seed, hillHeight = hills, mapSize = 64 });
                var town = s.Towns[0];
                int before = town.Houses;
                for (int i = 0; i < 300; i++) s.Grow(town);

                Assert.Greater(town.Houses, before + 20, $"seed {seed}");
                // A large building covers several tiles and counts once.
                int tiles = Count(s, TileType.House);
                foreach (var building in s.Map.Buildings) tiles -= building.Width * building.Depth - 1;
                Assert.AreEqual(s.Towns[0].Houses + s.Towns[1].Houses, tiles, $"seed {seed}");
                for (int y = 0; y < s.Map.Height - 1; y++)
                {
                    for (int x = 0; x < s.Map.Width - 1; x++)
                    {
                        var at = new TileCoord(x, y);
                        if (s.Map[at] == TileType.House) Assert.IsTrue(s.Map.IsFlat(at), $"seed {seed} house {at}");
                        Assert.IsFalse(s.IsTownRoad(at) && s.IsTownRoad(at.Offset(1, 0)) && s.IsTownRoad(at.Offset(0, 1)) &&
                            s.IsTownRoad(at.Offset(1, 1)), $"seed {seed} solid road at {at}");
                    }
                }
                foreach (var stop in s.Stops) Assert.IsTrue(s.Map.IsStraightRoad(stop.Tile), $"seed {seed}");
            }
        }

        [Test]
        public void ServedTownsKeepGrowing()
        {
            var served = new Simulation(new GameSettings { townRoadLayout = 1 });
            var town = served.Towns[0];
            // About five months between houses with nothing served, in OpenTTD's numbers.
            Assert.AreEqual(304.6f, served.SecondsPerGrowth(town), 0.1f);
            Run(served, 1200f);

            // One busy station: OpenTTD's table waits a little longer, but builds every month rather than one in twelve.
            Assert.AreEqual(398.8f, served.SecondsPerGrowth(town), 0.6f);
            Assert.IsTrue(town.Growing);
            Assert.Greater(town.Houses, served.Settings.housesPerTown);
        }

        [Test]
        public void TownsLevelSlopesWithoutBreakingTheGround()
        {
            var s = new Simulation(new GameSettings { seed = 1, hillHeight = 4 });
            int money = (int)s.Company.Money;
            for (int i = 0; i < 600; i++) s.Grow(s.Towns[0]);

            Assert.AreEqual(money, (int)s.Company.Money);
            for (int y = 0; y < s.Map.Height; y++)
            {
                for (int x = 0; x < s.Map.Width; x++)
                {
                    Assert.LessOrEqual(System.Math.Abs(s.Map.CornerHeight(x, y) - s.Map.CornerHeight(x + 1, y)), 1);
                    Assert.LessOrEqual(System.Math.Abs(s.Map.CornerHeight(x, y) - s.Map.CornerHeight(x, y + 1)), 1);
                }
            }
        }

        [Test]
        public void GrowthCanBeTurnedOff()
        {
            var s = new Simulation(new GameSettings { townGrowthRate = 0 });
            int houses = Count(s, TileType.House);
            Run(s, 600f);
            Assert.AreEqual(houses, Count(s, TileType.House));
        }

        [Test]
        public void DemolishingCostsGoodwillUntilTheCouncilRefuses()
        {
            var s = new Simulation(new GameSettings { townGrowthRate = 0 });
            var town = s.Towns[0];
            int allowed = 0, rating = Town.InitialRating, expected = 0;
            CommandResult result;
            do
            {
                var house = Find(s, t => s.Map[t] == TileType.House && t.ManhattanDistance(town.Centre) < 10);
                // A bigger house upsets the council more.
                int cost = 80 * s.HouseOn(house).RemovalRating / 100;
                if (rating >= 80) { rating -= cost; expected++; }
                result = s.DemolishHouse(house);
                if (result.Ok) allowed++;
            }
            while (result.Ok);

            Assert.AreEqual(expected, allowed);
            Assert.AreEqual(24 - allowed, town.Houses);
            StringAssert.Contains(town.Name, result.Error);

            var anything = new Simulation(new GameSettings { townCouncilTolerance = 3 });
            for (int i = 0; i < 20; i++)
            {
                Assert.IsTrue(anything.DemolishHouse(Find(anything, t => anything.Map[t] == TileType.House)).Ok);
            }
        }

        [Test]
        public void AHatedCompanyGetsNoNewStopsAndCannotTakeUpStreets()
        {
            var s = new Simulation(new GameSettings { townGrowthRate = 0, townCouncilTolerance = 1 });
            var town = s.Towns[0];
            var street = town.Centre.Offset(0, 3);
            Assert.IsTrue(s.IsTownRoad(street));
            town.Rating = -300;

            Assert.IsFalse(s.RemoveRoad(street).Ok);
            Assert.IsFalse(s.BuildStop(town.Centre.Offset(0, 2)).Ok);
        }

        [Test]
        public void TakingUpAStreetLowersTheRating()
        {
            var s = new Simulation(new GameSettings { townGrowthRate = 0 });
            var town = s.Towns[0];
            Assert.IsTrue(s.RemoveRoad(town.Centre.Offset(0, 3)).Ok);
            Assert.AreEqual(Town.InitialRating - 18, town.Rating);
        }
    }
}
