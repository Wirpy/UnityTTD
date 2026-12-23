using System.IO;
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
                var simulation = new Simulation(new GameSettings { seed = seed }, content);
                Assert.AreEqual(4, simulation.Cargo.Industries.Count, $"seed {seed}");
            }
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
                foreach (var industry in content.industries) wanted += industry.count;
                Assert.AreEqual(wanted, new Simulation(settings, content).Cargo.Industries.Count, $"seed {seed}");
            }
        }
    }
}
