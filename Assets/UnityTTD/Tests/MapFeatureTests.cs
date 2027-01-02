using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Mountain ranges, large lakes and forests on new maps.</summary>
    public class MapFeatureTests
    {
        private static Simulation Make(int seed, int side = 128, int ranges = 0, int lakes = 0, int forests = 0, int fjords = 0, Action<GameSettings> also = null)
        {
            var settings = new GameSettings
            {
                seed = seed, mapSize = side, hillHeight = 4, townNumber = 2, rivers = 1,
                mountainRanges = ranges, largeLakes = lakes, forests = forests, fjords = fjords,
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
                var simulation = Make(seed, side, 1 + seed % 3, seed % 4, 3 - seed % 4, seed % 4, s =>
                {
                    s.valleys = (seed + 1) % 4;
                    s.moors = (seed + 2) % 4;
                    s.heaths = (seed + 1) % 4;
                    s.emptyStart = seed % 2 == 0;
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
        public void RiversHighOnTheRangesRunAllTheWayDown([Values(1, 2, 3)] int rivers)
        {
            int fromHigh = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var map = Make(seed, 256, 2, 2, 1, 0, s => { s.seaCoasts = seed % 3; s.rivers = rivers; }).Map;
                // Springs of other rivers lie no higher than 5 on a map this size.
                int high = Math.Max(6, map.HighestPoint * 2 / 5);
                Assert.That(map.HighestPoint, Is.GreaterThanOrEqualTo(10), $"seed {seed} has no range");
                var seen = new HashSet<TileCoord>();
                for (int y = 0; y < map.Height; y++)
                {
                    for (int x = 0; x < map.Width; x++)
                    {
                        var start = new TileCoord(x, y);
                        if (map[start] != TileType.Water || !seen.Add(start)) continue;
                        int top = 0, bottom = int.MaxValue;
                        var open = new Queue<TileCoord>();
                        open.Enqueue(start);
                        while (open.Count > 0)
                        {
                            var tile = open.Dequeue();
                            top = Math.Max(top, map.TileHeight(tile));
                            bottom = Math.Min(bottom, map.TileHeight(tile));
                            if (!map.IsFlat(tile)) Assert.AreNotEqual(Slope.Other, map.SlopeAt(tile), $"seed {seed} at {tile.X},{tile.Y}");
                            foreach (var next in map.Neighbours(tile))
                            {
                                if (map[next] == TileType.Water && seen.Add(next)) open.Enqueue(next);
                            }
                        }
                        if (top < high) continue;
                        fromHigh++;
                        Assert.AreEqual(0, bottom, $"seed {seed} at {x},{y}: a river from {top} stops halfway down");
                    }
                }
            }
            Assert.That(fromHigh, Is.GreaterThanOrEqualTo(6));
        }

        [Test]
        public void FjordsMakeTheShoreLongerAndLeaveIslands([Values(1, 2, 3, 5)] int sea)
        {
            int plainShore = 0, raggedShore = 0, islands = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                void Coast(GameSettings s)
                {
                    s.seaCoasts = sea;
                    s.waterEdges = 6;
                    s.rivers = 0;
                }
                var plain = Make(seed, 256, also: Coast).Map;
                var ragged = Make(seed, 256, fjords: 2, also: Coast).Map;
                plainShore += Shore(plain);
                raggedShore += Shore(ragged);
                islands += Pieces(ragged, water: false) - 1;
            }
            Assert.That(raggedShore, Is.GreaterThan(plainShore * 3 / 2));
            Assert.That(islands, Is.GreaterThanOrEqualTo(6));
        }

        [Test]
        public void GreatRiversRunFarInlandOverALowPlain()
        {
            int added = 0, low = 0, plainLow = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                void Coast(GameSettings s)
                {
                    s.seaCoasts = 1;
                    s.rivers = 0;
                }
                var plain = Make(seed, 256, 2, also: Coast).Map;
                var valleys = Make(seed, 256, 2, also: s => { Coast(s); s.valleys = 3; }).Map;
                added += Count(valleys, t => valleys[t] == TileType.Water) - Count(plain, t => plain[t] == TileType.Water);
                low += Count(valleys, t => valleys[t] != TileType.Water && valleys.TileHeight(t) <= 1);
                plainLow += Count(plain, t => plain[t] != TileType.Water && plain.TileHeight(t) <= 1);
                Assert.That(Count(valleys, t => valleys[t] == TileType.Water && (!valleys.IsFlat(t) || valleys.TileHeight(t) != 0)), Is.EqualTo(0), $"seed {seed}");
            }
            Assert.That(added, Is.GreaterThan(6 * 150));
            Assert.That(low, Is.GreaterThan(plainLow * 11 / 10));
        }

        [Test]
        public void BogsLieLowAndFlatAndHeathOnTheHills([Values("temperate", "arctic", "tropic", "toyland")] string climate)
        {
            int bogs = 0, heaths = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var simulation = Make(seed, 128, 2, 1, 1, also: s => { s.moors = 2; s.heaths = 2; s.climate = climate; });
                var map = simulation.Map;
                bogs += Count(map, t => map.CoverAt(t) == GroundCover.Bog);
                heaths += Count(map, t => map.CoverAt(t) == GroundCover.Heath);
                Assert.AreEqual(0, Count(map, t => map.CoverAt(t) == GroundCover.Bog && !map.IsFlat(t)));
                Assert.AreEqual(0, Count(map, t => map.CoverAt(t) == GroundCover.Bog && MapGenerator.OnHillside(map, t)), "a bog on a hillside");
                Assert.AreEqual(0, Count(map, t => map.CoverAt(t) == GroundCover.Heath && map.TileHeight(t) < (climate == "arctic" ? 2 : 3)));
                Assert.AreEqual(0, Count(map, t => map.CoverAt(t) >= GroundCover.Bog && (map.IsField(t) || simulation.ZoneAt(t) != Zone.Normal)));
            }
            bool wild = climate == "temperate" || climate == "arctic";
            Assert.AreEqual(wild, bogs > 100, $"{bogs} tiles of bog");
            Assert.AreEqual(wild, heaths > 100, $"{heaths} tiles of heath");
        }

        [Test]
        public void FjordsNeedASea()
        {
            // Both natural landscapes, which alone have fjords.
            GameMap none = Make(4, also: s => s.moors = s.heaths = 1).Map, many = Make(4, fjords: 3, also: s => s.moors = s.heaths = 1).Map;
            Assert.AreEqual(0, Count(none, t => none[t] != many[t] || none.CornerHeight(t.X, t.Y) != many.CornerHeight(t.X, t.Y)));
        }

        private static int Shore(GameMap map) => Count(map, t => map[t] == TileType.Water && map.Neighbours(t).Any(n => map[n] != TileType.Water));

        private static int Pieces(GameMap map, bool water)
        {
            var seen = new HashSet<TileCoord>();
            return Count(map, start =>
            {
                if (map[start] == TileType.Water != water || !seen.Add(start)) return false;
                var open = new Queue<TileCoord>();
                open.Enqueue(start);
                while (open.Count > 0)
                {
                    foreach (var next in map.Neighbours(open.Dequeue()))
                    {
                        if (map[next] == TileType.Water == water && seen.Add(next)) open.Enqueue(next);
                    }
                }
                return true;
            });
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
        public void TopsAreBareRockThatIsNoFieldAndTakesNoTrees()
        {
            var simulation = Make(3, 128, 2, 0, 1, also: s => s.roughAndRocks = true);
            var map = simulation.Map;
            int bare = 0;
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (map.CoverAt(tile) != GroundCover.Crag) continue;
                    bare++;
                    Assert.IsFalse(map.IsField(tile));
                    Assert.IsFalse(simulation.PlantTrees(tile, tile).Ok);
                }
            }
            Assert.That(bare, Is.GreaterThan(20));
        }

        [Test]
        public void ArcticRangesAreWhiteOnTopAndGreenBelow()
        {
            var simulation = Make(2, 256, 3, 0, 1, 0, s => s.climate = "arctic");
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
            Assert.AreEqual(0, choices.Landscape, "Classic unless asked for.");
            var settings = new GameSettings { mountainRanges = 3 };
            choices.Apply(settings, CargoTests.TestContent());
            Assert.AreEqual((0, 0, 0), (settings.mountainRanges, settings.largeLakes, settings.forests));

            choices.Landscape = NewGameChoices.NaturalLandscape;
            choices.Apply(settings, CargoTests.TestContent());
            Assert.AreEqual((2, 2, 2, 2, 2, 2, 2), (settings.mountainRanges, settings.largeLakes, settings.forests, settings.fjords, settings.valleys, settings.moors, settings.heaths));

            (choices.Ranges, choices.Lakes, choices.Forests, choices.Fjords, choices.Valleys, choices.Moors, choices.Heaths) = (1, 2, 3, 1, 3, 2, 1);
            choices.Apply(settings, CargoTests.TestContent());
            Assert.AreEqual((1, 2, 3), (settings.mountainRanges, settings.largeLakes, settings.forests));
            var again = NewGameChoices.From(settings);
            Assert.AreEqual(NewGameChoices.NaturalLandscape, again.Landscape);
            Assert.AreEqual((1, 2, 3, 1, 3, 2, 1), (again.Ranges, again.Lakes, again.Forests, again.Fjords, again.Valleys, again.Moors, again.Heaths));
        }
    }
}
