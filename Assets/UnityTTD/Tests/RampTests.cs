using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class RampTests
    {
        private static void Ok(CommandResult result) => Assert.IsTrue(result.Ok, result.Error);

        /// <summary>A flat stretch of grass, with the corner at (x+3, y) of the area raised one level.</summary>
        private static (Simulation, TileCoord) OneCorner()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 1000000 });
            var map = simulation.Map;
            for (int y = 4; y + 8 < map.Height; y++)
            {
                for (int x = 4; x + 14 < map.Width; x++)
                {
                    bool open = true;
                    for (int dy = -2; dy <= 4; dy++)
                    {
                        for (int dx = -2; dx <= 10; dx++)
                        {
                            var t = new TileCoord(x + dx, y + dy);
                            open &= (map[t] == TileType.Grass || map[t] == TileType.Trees)
                                && map.IsFlat(t) && map.TileHeight(t) == map.TileHeight(new TileCoord(x, y));
                        }
                    }
                    if (!open) continue;
                    for (int dy = -2; dy <= 4; dy++)
                    {
                        for (int dx = -2; dx <= 10; dx++) map[new TileCoord(x + dx, y + dy)] = TileType.Grass;
                    }
                    var at = new TileCoord(x, y);
                    // The north east corner of the second tile: that tile has one corner up.
                    Ok(simulation.ChangeHeight(at.X + 2, at.Y + 1, 1));
                    return (simulation, at);
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        [Test]
        public void StraightTrackRampsOnASlopeWithOneCornerUp()
        {
            var (simulation, at) = OneCorner();
            var slope = at.Offset(1, 0);
            int low = simulation.Map.TileHeight(slope);

            Ok(simulation.BuildRail(slope, TrackPieces.WestEast));

            Assert.AreEqual(Side.East, simulation.Map.RampAt(slope));
            Assert.AreEqual(Slope.AlongX, simulation.Map.SlopeAt(slope));
            Assert.AreEqual(low, simulation.Map.SurfaceHeight(slope.X, slope.Y + 0.5f), 0.01f);
            Assert.AreEqual(low + 1, simulation.Map.SurfaceHeight(slope.X + 0.999f, slope.Y + 0.5f), 0.01f);
        }

        [Test]
        public void ARampIsKeptBySavingAndCopying()
        {
            var (simulation, at) = OneCorner();
            var slope = at.Offset(1, 0);
            Ok(simulation.BuildRail(slope, TrackPieces.WestEast));

            var copy = simulation.Snapshot()();

            Assert.AreEqual(Side.East, copy.Map.RampAt(slope));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TrackFromALevelFoundationGoesOnToTheGroundByARamp(bool road)
        {
            var (simulation, at) = OneCorner();
            var slope = at.Offset(1, 0);
            // Founded level, as games saved before ramps have it.
            simulation.Map.SetFoundation(slope, true);
            if (road) Ok(simulation.BuildRoad(slope));
            else Ok(simulation.BuildRail(slope, TrackPieces.WestEast));
            simulation.Map.SetFoundation(slope, true);

            var west = at;
            if (road) Ok(simulation.BuildRoad(west));
            else Ok(simulation.BuildRail(west, TrackPieces.WestEast));

            Assert.AreEqual(Side.East, simulation.Map.RampAt(slope));
            Assert.IsTrue(simulation.Map.Joins(slope, west));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ALineDraggedUpOrDownTheSlopeNeedsNoLevelling(bool down)
        {
            var (simulation, at) = OneCorner();
            var tiles = new System.Collections.Generic.List<TileCoord>();
            for (int i = 0; i < 5; i++) tiles.Add(at.Offset(down ? 4 - i : i, 0));

            Ok(simulation.BuildRailLine(tiles));

            for (int i = 1; i < tiles.Count; i++) Assert.IsTrue(simulation.Map.Joins(tiles[i - 1], tiles[i]));
        }

        [Test]
        public void ADiagonalLineOverASlopeIsNotRefused()
        {
            var (simulation, at) = OneCorner();
            var tiles = new System.Collections.Generic.List<TileCoord> { at };
            for (int i = 1; i < 6; i++) tiles.Add(tiles[i - 1].Offset(i % 2, 1 - i % 2));

            Ok(simulation.BuildRailLine(tiles));

            for (int i = 1; i < tiles.Count; i++) Assert.IsTrue(simulation.Map.Joins(tiles[i - 1], tiles[i]));
        }

        [Test]
        public void ACornerPieceOnASlopeNeedsNoFoundation()
        {
            var (simulation, at) = OneCorner();
            var slope = at.Offset(1, 0);

            Ok(simulation.BuildRail(slope, Track.Joining(Side.West, Side.South)));

            Assert.IsFalse(simulation.Map.HasFoundation(slope));
        }
    }
}
