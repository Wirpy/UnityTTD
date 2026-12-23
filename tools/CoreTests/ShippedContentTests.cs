using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Checks the content files that ship with the game.</summary>
    public class ShippedContentTests
    {
        private static Content Read(string name)
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, name + ".json");
            return JsonSerializer.Deserialize<Content>(File.ReadAllText(path), new JsonSerializerOptions { IncludeFields = true });
        }

        [TestCase("content")]
        [TestCase("content_oiltown")]
        public void ContentFileHasNoMistakesAndEveryIndustryFitsOnTheMap(string name)
        {
            var content = Read(name);
            Assert.IsEmpty(content.Problems());
            int expected = content.industries.Sum(i => i.count);
            for (int seed = 0; seed < 200; seed++)
            {
                var simulation = new Simulation(new GameSettings { seed = seed }, content);
                Assert.AreEqual(expected, simulation.Cargo.Industries.Count, $"seed {seed}");
                Assert.AreEqual(1, simulation.RoadDepots.Count, $"seed {seed}");
            }
        }

        [Test]
        public void EveryOilTownCargoHasSomewhereToGo()
        {
            var content = Read("content_oiltown");
            foreach (var cargo in content.cargo)
            {
                Assert.IsTrue(content.industries.Any(i => i.produces.Any(o => o.cargo == cargo.id)), $"Nothing makes {cargo.id}.");
                Assert.IsTrue(content.industries.Any(i => i.accepts.Any(a => a.cargo == cargo.id)), $"Nothing accepts {cargo.id}.");
            }
        }
    }
}
