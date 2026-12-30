using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>The copy that building prices are tried on.</summary>
    public class GameCopyTests
    {
        private static Content Content => System.Text.Json.JsonSerializer.Deserialize<Content>(
            File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "content.json")),
            new System.Text.Json.JsonSerializerOptions { IncludeFields = true });

        private static Simulation Game()
        {
            var game = new Simulation(new GameSettings { seed = 4, mapSize = 128, hillHeight = 4, seaCoasts = 2, rivers = 2, rivals = 3 }, Content);
            // Long enough for the other companies to build.
            for (int i = 0; i < 20000; i++) game.Step();
            return game;
        }

        [Test]
        public void ACopyIsTheSameGameAndGoesOnTheSame()
        {
            var game = Game();
            var copy = game.Copy();
            CollectionAssert.AreEqual(SaveGame.Write(game), SaveGame.Write(copy));
            for (int i = 0; i < 5000; i++)
            {
                game.Step();
                copy.Step();
            }
            Assert.AreEqual(StateHash.Of(game), StateHash.Of(copy));
        }

        [Test]
        public void BuildingOnACopyLeavesTheGameAlone()
        {
            var game = Game();
            var before = SaveGame.Write(game);
            var copy = game.Copy();
            copy.Companies[0].Earn(1e9, FinanceCategory.Other);
            var map = copy.Map;
            for (int y = 2; y < map.Height - 2; y += 3)
            {
                for (int x = 2; x < map.Width - 2; x += 3)
                {
                    var tile = new TileCoord(x, y);
                    copy.Execute(new BuildRoadCommand(tile));
                    copy.Execute(new BuildRailCommand(tile.Offset(1, 0), TrackPieces.WestEast));
                    copy.Execute(new RemoveRoadCommand(tile));
                }
            }
            for (int i = 0; i < 2000; i++) copy.Step();
            CollectionAssert.AreEqual(before, SaveGame.Write(game));
        }

        [Test]
        public void AnOldCopyCanBeWrittenOver()
        {
            var game = Game();
            var other = new Simulation(new GameSettings { seed = 9, mapSize = 128, hillHeight = 4 }, Content);
            var copy = game.Snapshot(other.Copy().Map)();
            CollectionAssert.AreEqual(SaveGame.Write(game), SaveGame.Write(copy));
        }

        /// <summary>A field added to the map must be copied too, or be listed here as not needing it.</summary>
        [Test]
        public void EveryPartOfTheMapIsCopied()
        {
            var skipped = new[] { "changedTiles", "changedHouses", "roadRoutes", "StopPenalty" };
            var game = Game();
            var copy = game.Copy();
            foreach (var field in typeof(GameMap).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (skipped.Contains(field.Name)) continue;
                var mine = field.GetValue(game.Map);
                var theirs = field.GetValue(copy.Map);
                if (mine is IEnumerable list)
                {
                    Assert.AreNotSame(mine, theirs, field.Name);
                    Assert.AreEqual(list.Cast<object>().Count(), ((IEnumerable)theirs).Cast<object>().Count(), field.Name);
                }
                else Assert.AreEqual(mine, theirs, field.Name);
            }
        }
    }
}
