using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Checks the content.json that ships with the game.</summary>
    public class ShippedContentTests
    {
        [Test]
        public void ContentFileHasNoMistakesAndEveryIndustryFitsOnTheMap()
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "content.json");
            var content = JsonSerializer.Deserialize<Content>(File.ReadAllText(path), new JsonSerializerOptions { IncludeFields = true });
            Assert.IsEmpty(content.Problems());
            for (int seed = 0; seed < 200; seed++)
            {
                var simulation = new Simulation(new GameSettings { seed = seed, mapSize = 64 }, content);
                // Everything the start year allows: oil rigs only come in 1960.
                int wanted = 0;
                foreach (var industry in content.industries)
                {
                    if (industry.AvailableIn(1950)) wanted += industry.count;
                }
                Assert.AreEqual(wanted, simulation.Cargo.Industries.Count, $"seed {seed}");
            }
        }

        /// <summary>
        /// A new game takes its engines from settings.json, so one left out there cannot be had
        /// until the game has been saved and loaded.
        /// </summary>
        [Test]
        public void SettingsFileListsEveryEngineAsTheCodeHasIt()
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "settings.json");
            var settings = JsonSerializer.Deserialize<GameSettings>(File.ReadAllText(path), new JsonSerializerOptions { IncludeFields = true });
            var options = new JsonSerializerOptions { IncludeFields = true };
            var expected = EngineType.Defaults().Select(e => JsonSerializer.Serialize(e, options)).OrderBy(e => e).ToArray();
            var shipped = settings.engines.Select(e => JsonSerializer.Serialize(e, options)).OrderBy(e => e).ToArray();
            CollectionAssert.AreEqual(expected, shipped);
        }

        [TestCase("arctic")]
        [TestCase("tropic")]
        [TestCase("toyland")]
        public void EveryClimateIsCompleteAndFitsOnASmallMap(string climate)
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, $"content_{climate}.json");
            var content = JsonSerializer.Deserialize<Content>(File.ReadAllText(path), new JsonSerializerOptions { IncludeFields = true });
            Assert.IsEmpty(content.Problems());
            foreach (var cargo in content.cargo)
            {
                Assert.IsTrue(content.industries.Any(i => i.produces == cargo.id), $"Nothing makes {cargo.id}.");
                Assert.IsTrue(cargo.townHousesNeeded > 0 || content.industries.Any(i => i.accepts.Contains(cargo.id)), $"Nothing takes {cargo.id}.");
            }
            for (int seed = 1; seed <= 50; seed++)
            {
                var settings = new GameSettings { seed = seed, climate = climate, hillHeight = 4, seaCoasts = 1, rivers = 1 };
                var simulation = new Simulation(settings, content);
                Assert.AreEqual(content.industries.Length, simulation.Cargo.Industries.Count, $"seed {seed}");
                for (int i = 0; i < 200; i++) simulation.Step();
            }
        }

        [Test]
        public void ADesertTownOnlyGrowsWithFoodAndWater()
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "content_tropic.json");
            var content = JsonSerializer.Deserialize<Content>(File.ReadAllText(path), new JsonSerializerOptions { IncludeFields = true });
            for (int seed = 1; seed <= 200; seed++)
            {
                var simulation = new Simulation(new GameSettings { seed = seed, climate = "tropic", mapSize = 96, daySeconds = 0.1f, townGrowthRate = 2 }, content);
                var town = simulation.Towns.FirstOrDefault(t => simulation.ZoneAt(t.Centre) == Zone.Desert);
                if (town == null) continue;
                int before = town.Houses;
                for (int i = 0; i < 20000; i++) simulation.Step();
                Assert.AreEqual(before, town.Houses, "It grew unsupplied.");
                // A rebuilt house can leave the town one short for a while.
                for (int i = 0; i < 100000 && town.Houses <= before; i++)
                {
                    if (i % 100 == 0)
                    {
                        Assert.AreEqual(1, simulation.Cargo.Deliver(town.Centre, 4, "food", 1));
                        simulation.Cargo.Deliver(town.Centre, 4, "water", 1);
                    }
                    simulation.Step();
                }
                Assert.Greater(town.Houses, before);
                return;
            }
            Assert.Fail("No map had a town in the desert.");
        }

        [Test]
        public void ManyIndustriesFitOnTheBiggestMap()
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "content.json");
            var options = new JsonSerializerOptions { IncludeFields = true };
            for (int seed = 1; seed <= 10; seed++)
            {
                var content = JsonSerializer.Deserialize<Content>(File.ReadAllText(path), options);
                var settings = new GameSettings();
                new NewGameChoices { MapSize = 3, Industries = 3, Seed = seed }.Apply(settings, content);
                int wanted = 0;
                foreach (var industry in content.industries)
                {
                    if (industry.AvailableIn(settings.startYear)) wanted += industry.count;
                }
                Assert.AreEqual(wanted, new Simulation(settings, content).Cargo.Industries.Count, $"seed {seed}");
            }
        }
    }
}
