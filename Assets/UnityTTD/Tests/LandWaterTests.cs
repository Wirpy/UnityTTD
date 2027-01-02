using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Raising, lowering and levelling take water away.</summary>
    public class LandWaterTests
    {
        private static Simulation Flat() => new Simulation(new GameSettings { hillHeight = 0, startMoney = 10000000 });

        /// <summary>The south-west tile of a 7 by 7 square of open grass.</summary>
        private static TileCoord Open(Simulation game)
        {
            for (int y = 2; y < game.Map.Height - 9; y++)
            {
                for (int x = 2; x < game.Map.Width - 9; x++)
                {
                    bool open = true;
                    for (int dy = 0; dy < 7; dy++)
                    {
                        for (int dx = 0; dx < 7; dx++) open &= game.Map[new TileCoord(x + dx, y + dy)] == TileType.Grass;
                    }
                    if (open) return new TileCoord(x, y);
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        private static void Lift(Simulation game, TileCoord from, int size)
        {
            for (int y = from.Y; y <= from.Y + size; y++)
            {
                for (int x = from.X; x <= from.X + size; x++) game.Map.SetCornerHeight(x, y, 2);
            }
        }

        private static void Ok(CommandResult result) => Assert.IsTrue(result.Ok, result.Error);

        [Test]
        public void RaisingOrLoweringACornerTakesAwayALakeAboveSeaLevel()
        {
            foreach (int change in new[] { 1, -1 })
            {
                var game = Flat();
                var at = Open(game).Offset(2, 2);
                Lift(game, at.Offset(-1, -1), 3);
                game.Map[at] = TileType.Water;
                Ok(game.ChangeHeight(at.X, at.Y, change));
                Assert.AreEqual(TileType.Grass, game.Map[at]);
            }
        }

        [Test]
        public void LevellingFillsWaterThatLiesAtThatHeight()
        {
            var game = Flat();
            var at = Open(game);
            var last = at.Offset(2, 2);
            foreach (var tile in Simulation.Area(at, last)) game.Map[tile] = TileType.Water;
            var company = game.Company;
            var before = company.Money;
            Ok(game.LevelLand(at, last, 0));
            foreach (var tile in Simulation.Area(at, last)) Assert.AreEqual(TileType.Grass, game.Map[tile]);
            Assert.Less(company.Money, before);
        }

        [Test]
        public void ACanalGoesWithoutBeingDemolishedFirst()
        {
            var game = Flat();
            var at = Open(game).Offset(2, 2);
            Ok(game.BuildCanal(at));
            Ok(game.LevelLand(at, at, 0));
            Assert.AreEqual(TileType.Grass, game.Map[at]);
            Assert.IsFalse(game.Map.IsCanal(at));
        }

        [Test]
        public void ABuoyKeepsItsWater()
        {
            var game = Flat();
            var at = Open(game).Offset(2, 2);
            game.Map[at] = TileType.Water;
            Ok(game.BuildBuoy(at));
            Assert.IsFalse(game.ChangeHeight(at.X, at.Y, 1).Ok);
            Assert.IsFalse(game.LevelLand(at, at, 0).Ok);
            Assert.AreEqual(TileType.Water, game.Map[at]);
        }

        [Test]
        public void BogPoolsGoToo()
        {
            var game = Flat();
            var at = Open(game).Offset(2, 2);
            game.Map.SetCover(at, GroundCover.Bog);
            Ok(game.LevelLand(at, at, 0));
            Assert.AreEqual(GroundCover.None, game.Map.CoverAt(at));
            game.Map.SetCover(at, GroundCover.Bog);
            Ok(game.ChangeHeight(at.X, at.Y, 1));
            Assert.AreEqual(GroundCover.None, game.Map.CoverAt(at));
        }
    }
}
