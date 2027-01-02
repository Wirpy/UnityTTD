using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class GroundFixTests
    {
        /// <summary>Finds hillsides that refuse a bent line of rail, and checks what is offered.</summary>
        [Test]
        public void ARefusedLineCanBeBuiltAfterTheLevellingOffered()
        {
            var game = new Simulation(new GameSettings { seed = 8, mapSize = 64, hillHeight = 6, startMoney = 10000000 }, CargoTests.TestContent());
            int refused = 0, mended = 0;
            for (int y = 2; y < 62 && mended < 3; y++)
            {
                for (int x = 2; x < 56 && mended < 3; x++)
                {
                    var tiles = new List<TileCoord>();
                    // Two straights and the bend between them: diagonals are no longer refused for slopes.
                    for (int i = 0; i < 5; i++) tiles.Add(new TileCoord(x + System.Math.Min(i, 2), y + System.Math.Max(0, i - 2)));
                    var build = new BuildRailLineCommand(tiles);
                    var found = Estimate.Of(game, build, 0);
                    if (found.Ok || !found.At.HasValue) continue;
                    refused++;
                    var before = SaveGame.Write(game);
                    var fix = GroundFix.Find(game, build, 0);
                    CollectionAssert.AreEqual(before, SaveGame.Write(game));
                    if (!fix.Ok) continue;
                    mended++;
                    var copy = game.Copy();
                    double had = copy.Companies[0].Money;
                    foreach (var (tile, height) in fix.Levels) copy.Execute(new LevelLandCommand(tile, tile, height));
                    var built = copy.Execute(build);
                    Assert.IsTrue(built.Ok, built.Error);
                    Assert.AreEqual(fix.Cost, had - copy.Companies[0].Money, 1);
                }
            }
            TestContext.WriteLine($"{refused} refused, {mended} mended");
            Assert.Greater(mended, 0, $"none of {refused} refused lines could be mended");
        }
    }
}
