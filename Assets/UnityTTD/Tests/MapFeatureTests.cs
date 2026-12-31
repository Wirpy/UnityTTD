using System;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Mountain ranges, large lakes and forests on new maps.</summary>
    public class MapFeatureTests
    {
        private static Simulation Make(int seed, int side = 128, int ranges = 0, int lakes = 0, int forests = 0, Action<GameSettings> also = null)
        {
            var settings = new GameSettings
            {
                seed = seed, mapSize = side, hillHeight = 4, townNumber = 2, rivers = 1,
                mountainRanges = ranges, largeLakes = lakes, forests = forests,
            };
            also?.Invoke(settings);
            return new Simulation(settings, CargoTests.TestContent());
        }

        private static int Count(GameMap map, Predicate<TileCoord> test)
        {
            int count = 0;
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    if (test(new TileCoord(x, y))) count++;
                }
            }
            return count;
        }

        [Test]
        public void EveryMixOfThemMakesALegalMapWithTowns([Values(64, 128)] int side, [Values(0, 2, 3, 4)] int sea, [Values(0, 40)] int percent)
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                var simulation = Make(seed, side, 1 + seed % 3, seed % 4, 3 - seed % 4, s =>
                {
                    s.seaCoasts = sea;
                    s.seaPercent = percent;
                });
                var map = simulation.Map;
                string at = $"seed {seed}";
                Assert.That(simulation.Towns.Count, Is.GreaterThanOrEqualTo(2), at);
                for (int y = 0; y <= map.Height; y++)
                {
                    for (int x = 0; x <= map.Width; x++)
                    {
                        int height = map.CornerHeight(x, y);
                        if (x < map.Width) Assert.That(Math.Abs(height - map.CornerHeight(x + 1, y)), Is.LessThanOrEqualTo(1), at);
                        if (y < map.Height) Assert.That(Math.Abs(height - map.CornerHeight(x, y + 1)), Is.LessThanOrEqualTo(1), at);
                    }
                }
                Assert.AreEqual(0, Count(map, t => (map[t] == TileType.House || map[t] == TileType.Road || map[t] == TileType.Industry) && !map.IsFlat(t)), at);
            }
        }

        [Test]
        public void RangesRiseFarAboveTheHillsAndHigherOnALargerMap()
        {
            int Highest(int side, int ranges)
            {
                int highest = 0;
                for (int seed = 1; seed <= 3; seed++) highest = Math.Max(highest, Make(seed, side, ranges).Map.HighestPoint);
                return highest;
            }
            int none = Highest(256, 0), small = Highest(128, 3), large = Highest(256, 3);
            Assert.That(small, Is.GreaterThan(none));
            Assert.That(large, Is.GreaterThan(small));
        }

        [Test]
        public void MoreLakesMeanMoreWaterAndMoreForestsMoreTrees()
        {
            int Of(TileType type, int lakes, int forests)
            {
                var map = Make(3, 256, 0, lakes, forests).Map;
                return Count(map, t => map[t] == type);
            }
            Assert.That(Of(TileType.Water, 1, 0), Is.GreaterThan(Of(TileType.Water, 0, 0)));
            Assert.That(Of(TileType.Water, 3, 0), Is.GreaterThan(Of(TileType.Water, 1, 0)));
            Assert.That(Of(TileType.Trees, 0, 3), Is.GreaterThan(Of(TileType.Trees, 0, 1)));
        }

        [Test]
        public void ForestsStandTogether()
        {
            // How many of the trees have trees on all four sides.
            double Dense(int forests)
            {
                var map = Make(5, 256, 0, 0, forests).Map;
                bool Wood(TileCoord t) => map[t] == TileType.Trees;
                int trees = Count(map, Wood);
                return Count(map, t =>
                {
                    if (!Wood(t)) return false;
                    foreach (var next in map.Neighbours(t))
                    {
                        if (!Wood(next)) return false;
                    }
                    return true;
                }) / (double)trees;
            }
            Assert.That(Dense(0), Is.LessThan(0.02));
            Assert.That(Dense(2), Is.GreaterThan(0.2));
        }

        [Test]
        public void ArcticRangesAreWhiteOnTopAndGreenBelow()
        {
            var simulation = Make(2, 256, 3, 0, 1, s => s.climate = "arctic");
            int snow = Count(simulation.Map, t => simulation.ZoneAt(t) == Zone.Snow);
            Assert.That(snow, Is.InRange(1, simulation.Map.Area / 2));
        }

        [Test]
        public void TheSameNumberMakesTheSameMap()
        {
            Assert.AreEqual(StateHash.Of(Make(9, 128, 2, 2, 2)), StateHash.Of(Make(9, 128, 2, 2, 2)));
        }

        [Test]
        public void TheNewGameScreenPassesThemOn()
        {
            var choices = NewGameChoices.From(new GameSettings());
            Assert.AreEqual((0, 0, 0), (choices.Ranges, choices.Lakes, choices.Forests));
            (choices.Ranges, choices.Lakes, choices.Forests) = (1, 2, 3);
            var settings = new GameSettings();
            choices.Apply(settings, CargoTests.TestContent());
            Assert.AreEqual((1, 2, 3), (settings.mountainRanges, settings.largeLakes, settings.forests));
            var again = NewGameChoices.From(settings);
            Assert.AreEqual((1, 2, 3), (again.Ranges, again.Lakes, again.Forests));
        }
    }
}
