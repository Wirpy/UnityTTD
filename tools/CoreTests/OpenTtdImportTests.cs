using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>openttd-13.sav is a new 128 by 64 temperate map saved by an OpenTTD 13.4 server.</summary>
    public class OpenTtdImportTests
    {
        private static byte[] Saved => File.ReadAllBytes(Path.Combine(TestContext.CurrentContext.TestDirectory, "saves", "openttd-13.sav"));

        private static Content Content => System.Text.Json.JsonSerializer.Deserialize<Content>(
            File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "content.json")),
            new System.Text.Json.JsonSerializerOptions { IncludeFields = true });

        [Test]
        public void AnOpenTtdMapBecomesAScenarioThatPlays()
        {
            var map = Simulation.FromOpenTtd(Saved, new GameSettings { startMoney = 500000 }, Content);
            Assert.IsTrue(map.Editing);
            Assert.AreEqual(128, map.Map.Width);
            Assert.AreEqual(1960, map.Settings.startYear);
            TestContext.WriteLine($"Towns: {string.Join(", ", map.Towns.Select(t => $"{t.Name} {t.Centre.X},{t.Centre.Y} {t.Houses}"))}");
            TestContext.WriteLine($"Industries: {string.Join(", ", map.Cargo.Industries.Select(i => i.Type.id))}");
            Assert.GreaterOrEqual(map.Towns.Count, 2);
            Assert.IsTrue(map.Towns.All(t => t.Houses > 0));
            Assert.IsTrue(map.Cargo.Industries.Count > 3);

            var loaded = SaveGame.Read(SaveGame.Write(map));
            loaded.StartPlaying();
            for (int i = 0; i < 3000; i++) loaded.Step();
            Assert.AreEqual(map.Towns.Count, loaded.Towns.Count);

            var picture = new System.Text.StringBuilder();
            for (int y = map.Map.Height - 1; y >= 0; y -= 2)
            {
                for (int x = 0; x < map.Map.Width; x += 2)
                {
                    var tile = new TileCoord(x, y);
                    picture.Append(x >= 64 ? "" : map.Map[tile] == TileType.Water ? "~" : map.Map[tile] == TileType.House ? "H" : map.Map[tile] == TileType.Road ? "+"
                        : map.Map[tile] == TileType.Industry ? "I" : map.Map[tile] == TileType.Trees ? "t" : ".");
                }
                picture.AppendLine();
            }
            TestContext.WriteLine(picture.ToString());
        }

        [Test]
        public void ADamagedOrForeignFileIsRefused()
        {
            var cut = Saved.Take(2000).ToArray();
            Assert.Throws<SaveException>(() => Simulation.FromOpenTtd(cut, new GameSettings(), Content));
            Assert.Throws<SaveException>(() => Simulation.FromOpenTtd(new byte[100], new GameSettings(), Content));
            var random = new Random(1);
            for (int i = 0; i < 200; i++)
            {
                var spoilt = Saved;
                spoilt[random.Next(8, spoilt.Length)] ^= (byte)(1 + random.Next(255));
                try
                {
                    Simulation.FromOpenTtd(spoilt, new GameSettings(), Content);
                }
                catch (SaveException)
                {
                }
            }
        }
    }
}
