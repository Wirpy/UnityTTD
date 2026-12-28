using System.IO;
using System.Text.Json;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class MapOptionTests
    {
        private static Content Shipped() => JsonSerializer.Deserialize<Content>(
            File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "content.json")),
            new JsonSerializerOptions { IncludeFields = true });

        private static int Water(GameMap map)
        {
            int water = 0;
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    if (map[new TileCoord(x, y)] == TileType.Water) water++;
                }
            }
            return water;
        }

        /// <summary>The share of a row or column just inside the edge that is water.</summary>
        private static double WetAlong(GameMap map, int edge)
        {
            int length = edge == 0 || edge == 3 ? map.Width : map.Height, wet = 0;
            for (int i = 0; i < length; i++)
            {
                var tile = edge == 0 ? new TileCoord(i, 0) : edge == 1 ? new TileCoord(0, i)
                    : edge == 2 ? new TileCoord(map.Width - 1, i) : new TileCoord(i, map.Height - 1);
                if (map[tile] == TileType.Water) wet++;
            }
            return wet / (double)length;
        }

        /// <summary>How much the height differs between neighbouring corners, over the whole map.</summary>
        private static int Unevenness(GameMap map)
        {
            int steps = 0;
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++) steps += System.Math.Abs(map.CornerHeight(x + 1, y) - map.CornerHeight(x, y));
            }
            return steps;
        }

        [Test]
        public void TheSeaCoversTheShareAskedFor([Values(7, 27, 60, 90)] int percent, [Values(0, 1, 4)] int coasts)
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                var simulation = new Simulation(new GameSettings
                {
                    seed = seed, mapSize = 128, seaPercent = percent, seaCoasts = coasts, hillHeight = 4, townNumber = 2,
                });
                double share = 100.0 * Water(simulation.Map) / simulation.Map.Area;
                // Very wet maps keep dry what the first two towns stand on.
                Assert.That(share, Is.InRange(percent - 4, percent + 1), $"seed {seed}");
                Assert.AreEqual(1, simulation.Buses.Count);
            }
        }

        [Test]
        public void OnlyTheChosenEdgesHaveSea([Values(1, 2, 4, 8, 5, 15)] int edges, [Values(0, 30)] int percent)
        {
            var map = new Simulation(new GameSettings { mapSize = 128, seaCoasts = 5, waterEdges = edges, seaPercent = percent }).Map;
            for (int edge = 0; edge < 4; edge++)
            {
                if ((edges & 1 << edge) != 0) Assert.That(WetAlong(map, edge), Is.GreaterThan(0.8), $"edge {edge}");
                else Assert.That(WetAlong(map, edge), Is.LessThan(0.6), $"edge {edge}");
            }
        }

        [Test]
        public void TownsAndIndustriesComeInTheExactNumberAskedFor([Values(2, 7, 33)] int towns, [Values(1, 9, 75)] int industries)
        {
            var simulation = new Simulation(new GameSettings { mapSize = 256, townCount = towns, industryCount = industries, seaCoasts = 3, hillHeight = 4 },
                Shipped());
            Assert.AreEqual(towns, simulation.Towns.Count);
            Assert.AreEqual(industries, simulation.Cargo.Industries.Count);
        }

        [Test]
        public void AnImpossibleNumberFillsWhatRoomThereIs()
        {
            var simulation = new Simulation(new GameSettings { mapSize = 64, townCount = 5000, industryCount = 5000 }, Shipped());
            Assert.That(simulation.Towns.Count, Is.InRange(3, 30));
            Assert.That(simulation.Cargo.Industries.Count, Is.InRange(10, 500));
        }

        [Test]
        public void RougherLandIsMoreUnevenAndVarietyFlattensSomeOfIt()
        {
            int smooth = 0, verySmooth = 0, rough = 0, plain = 0, varied = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                GameMap Make(int smoothness, int variety) => new Simulation(new GameSettings
                {
                    seed = seed, mapSize = 256, hillHeight = 8, smoothness = smoothness, variety = variety,
                }).Map;
                verySmooth += Unevenness(Make(0, 0));
                smooth += Unevenness(Make(1, 0));
                rough += Unevenness(Make(3, 0));
                plain += Make(1, 0).HighestPoint;
                varied += Unevenness(Make(1, 5));
            }
            Assert.That(verySmooth, Is.LessThan(smooth));
            Assert.That(rough, Is.GreaterThan(smooth));
            Assert.That(varied, Is.LessThan(smooth));
            Assert.That(plain, Is.GreaterThan(0));
        }

        [Test]
        public void ACustomMountainHeightIsTheLimit([Values(1, 12, 80, 255)] int highest)
        {
            var map = new Simulation(new GameSettings { mapSize = 256, hillHeight = highest }).Map;
            Assert.That(map.HighestPoint, Is.InRange((highest + 1) / 2 > 30 ? 30 : (highest + 1) / 2, highest));
        }

        [Test]
        public void VeryHighCustomMountainsStillHaveSnow()
        {
            var simulation = new Simulation(new GameSettings { mapSize = 128, hillHeight = 255, climate = "arctic" });
            Assert.That(simulation.Map.HighestPoint, Is.GreaterThanOrEqualTo(simulation.SnowLine));
        }

        [Test]
        public void TheNewGameScreenPassesTheChoicesOn()
        {
            var choices = NewGameChoices.From(new GameSettings());
            choices.Towns = NewGameChoices.CustomTowns;
            choices.TownCount = 17;
            choices.Industries = NewGameChoices.CustomIndustries;
            choices.IndustryCount = 23;
            choices.Terrain = NewGameChoices.CustomTerrain;
            choices.MountainHeight = 100;
            choices.Sea = NewGameChoices.ChosenEdges;
            choices.WaterEdges = 9;
            choices.SeaLevel = NewGameChoices.CustomSeaLevel;
            choices.SeaPercent = 55;
            choices.Smoothness = 3;
            choices.Variety = 4;
            var settings = new GameSettings();
            choices.Apply(settings, Shipped());

            var again = NewGameChoices.From(settings);
            Assert.AreEqual((17, 23, 100, 9, 55, 3, 4),
                (again.TownCount, again.IndustryCount, again.MountainHeight, again.WaterEdges, again.SeaPercent, again.Smoothness, again.Variety));
            Assert.AreEqual((NewGameChoices.CustomTowns, NewGameChoices.CustomIndustries, NewGameChoices.CustomTerrain,
                NewGameChoices.ChosenEdges, NewGameChoices.CustomSeaLevel), (again.Towns, again.Industries, again.Terrain, again.Sea, again.SeaLevel));
        }
    }
}
