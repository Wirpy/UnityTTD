using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class GroundFixTests
    {
        /// <summary>
        /// A depot on a foundation cannot come down to the ground, so a line that arrives below it
        /// is one of the few still refused, and levelling is offered.
        /// </summary>
        [Test]
        public void ARefusedLineCanBeBuiltAfterTheLevellingOffered()
        {
            var game = new Simulation(new GameSettings { startMoney = 10000000 });
            var map = game.Map;
            TileCoord at = default;
            bool found = false;
            for (int y = 4; y + 4 < map.Height && !found; y++)
            {
                for (int x = 6; x + 4 < map.Width && !found; x++)
                {
                    bool open = true;
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        for (int dx = -5; dx <= 2; dx++)
                        {
                            var t = new TileCoord(x + dx, y + dy);
                            open &= (map[t] == TileType.Grass || map[t] == TileType.Trees) && map.IsFlat(t) && map.TileHeight(t) == 0;
                        }
                    }
                    if (!open) continue;
                    at = new TileCoord(x, y);
                    found = true;
                }
            }
            Assert.IsTrue(found, "No open ground.");
            Assert.IsTrue(game.ChangeHeight(at.X + 1, at.Y + 1, 1).Ok);
            var depot = game.BuildDepot(at, RailType.Rail, Side.West);
            Assert.IsTrue(depot.Ok, depot.Error);
            var tiles = new List<TileCoord>();
            for (int i = 4; i >= 0; i--) tiles.Add(at.Offset(-i, 0));
            var build = new BuildRailLineCommand(tiles);
            var refused = Estimate.Of(game, build, 0);
            Assert.IsFalse(refused.Ok);
            Assert.IsTrue(refused.At.HasValue, refused.Error);

            var before = SaveGame.Write(game);
            var fix = GroundFix.Find(game, build, 0);
            CollectionAssert.AreEqual(before, SaveGame.Write(game));

            Assert.IsTrue(fix.Ok);
            var copy = game.Copy();
            double had = copy.Companies[0].Money;
            foreach (var (tile, height) in fix.Levels) copy.Execute(new LevelLandCommand(tile, tile, height));
            var built = copy.Execute(build);
            Assert.IsTrue(built.Ok, built.Error);
            Assert.AreEqual(fix.Cost, had - copy.Companies[0].Money, 1);
        }
    }
}
