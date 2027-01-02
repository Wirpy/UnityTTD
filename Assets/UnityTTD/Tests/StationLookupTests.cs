using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>The table of stations by tile says what looking through every station would.</summary>
    public class StationLookupTests
    {
        private static void AssertAgrees(Simulation game)
        {
            for (int y = 0; y < game.Map.Height; y++)
            {
                for (int x = 0; x < game.Map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    Assert.AreSame(game.RailStations.FirstOrDefault(s => s.Covers(tile)), game.RailStationAt(tile), $"{x},{y}");
                }
            }
        }

        [Test]
        public void StationsAreFoundAfterBuildingGrowingRemovingAndLoading()
        {
            var game = new Simulation(new GameSettings { mapSize = 64, hillHeight = 0, startMoney = 10000000, startYear = 1950, seed = 7, emptyStart = true });
            var start = Enumerable.Range(2, 50).Select(y => new TileCoord(2, y))
                .First(t => Enumerable.Range(0, 12).All(x => game.Map[t.Offset(x, 0)] == TileType.Grass));
            var line = Enumerable.Range(0, 12).Select(x => start.Offset(x, 0)).ToList();
            Assert.IsTrue(game.BuildRailLine(line).Ok);
            Assert.IsNull(game.RailStationAt(line[0]));

            Assert.IsTrue(game.BuildRailStation(line[0], line[1]).Ok);
            Assert.IsTrue(game.BuildRailStation(line[10], line[11]).Ok);
            AssertAgrees(game);

            // A longer platform joins the station beside it.
            Assert.IsTrue(game.BuildRailStation(line[2], line[3]).Ok);
            Assert.AreSame(game.RailStationAt(line[0]), game.RailStationAt(line[3]));
            AssertAgrees(game);

            // A station loses one tile, and then another goes altogether.
            Assert.IsTrue(game.RemoveStationTile(line[3]).Ok);
            Assert.IsNull(game.RailStationAt(line[3]));
            AssertAgrees(game);
            Assert.IsTrue(game.RemoveRail(line[10]).Ok);
            Assert.IsNull(game.RailStationAt(line[11]));
            Assert.AreEqual(1, game.RailStations.Count);
            AssertAgrees(game);

            var loaded = SaveGame.Read(SaveGame.Write(game));
            Assert.IsNotNull(loaded.RailStationAt(line[0]));
            AssertAgrees(loaded);
        }
    }
}
