using System;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class TownNumberTests
    {
        private static Simulation New(int seed, int mapSize, int townNumber, int sea = 0) =>
            new Simulation(new GameSettings { seed = seed, mapSize = mapSize, townNumber = townNumber, seaCoasts = sea, hillHeight = 4, rivers = 1 });

        [Test]
        public void TownsGrowInNumberWithTheMapAndTheSetting()
        {
            double Average(int size, int number) => Enumerable.Range(1, 10).Average(seed => New(seed, size, number).Towns.Count);

            Assert.That(Average(64, 2), Is.GreaterThanOrEqualTo(4));
            Assert.That(Average(128, 2), Is.GreaterThan(Average(64, 2)));
            Assert.That(Average(64, 3), Is.GreaterThan(Average(64, 0)));
        }

        [Test]
        public void EveryTownHasItsOwnNameAndRoomAndTheIndustriesStillFit()
        {
            foreach (int size in NewGameChoices.MapSizes)
            {
                for (int seed = 1; seed <= 5; seed++)
                {
                    var simulation = New(seed, size, 3, sea: 3);
                    var towns = simulation.Towns;
                    Assert.AreEqual(towns.Count, towns.Select(t => t.Name).Distinct().Count(), $"{size}, seed {seed}");
                    foreach (var town in towns)
                    {
                        Assert.That(town.Houses, Is.GreaterThan(0), town.Name);
                        foreach (var other in towns.Where(o => o != town))
                        {
                            Assert.That(town.Centre.ManhattanDistance(other.Centre), Is.GreaterThanOrEqualTo(16), $"{size}, seed {seed}");
                        }
                    }
                    var missing = simulation.Cargo.Content.industries.Where(i => i.count > 0 && i.AvailableIn(1950) && i.place != "sea"
                        && !simulation.Cargo.Industries.Any(built => built.Type == i));
                    Assert.IsEmpty(missing.Select(i => i.id), $"{size}, seed {seed}");
                }
            }
        }

        [Test]
        public void TownsOnAHeightmapStandOnLevelDryLand()
        {
            const int size = 96;
            var grey = new byte[size * size];
            var random = new Random(1);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++) grey[y * size + x] = (byte)(20 + x + y + random.Next(8));
            }
            var simulation = new Simulation(new GameSettings { mapSize = size, hillHeight = 8, townNumber = 3 }, null, new Heightmap(size, size, grey));

            Assert.That(simulation.Towns.Count, Is.GreaterThan(2));
            foreach (var town in simulation.Towns)
            {
                Assert.AreEqual(TileType.Road, simulation.Map[town.Centre], town.Name);
                for (int y = -3; y <= 3; y++)
                {
                    for (int x = -3; x <= 3; x++) Assert.IsTrue(simulation.Map.IsFlat(town.Centre.Offset(x, y)), town.Name);
                }
            }
        }

        [Test]
        public void AMapWithManyTownsSavesLoadsAndRunsWithRivals()
        {
            var settings = new GameSettings { mapSize = 96, townNumber = 3, rivals = 3 };
            var simulation = new Simulation(settings);
            for (int i = 0; i < 20000; i++) simulation.Step();
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            SaveTests.AssertSame(simulation, loaded);
        }

        [Test]
        public void TheNewGameScreenSetsTheNumberOfTowns()
        {
            var choices = NewGameChoices.From(new GameSettings { townNumber = 3 });
            Assert.AreEqual(3, choices.Towns);
            var settings = new GameSettings();
            choices.Apply(settings, new Content());
            Assert.AreEqual(3, settings.townNumber);
        }
    }
}
