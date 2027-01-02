using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class RampTests
    {
        private static void Ok(CommandResult result) => Assert.IsTrue(result.Ok, result.Error);

        /// <summary>
        /// A flat stretch of grass with one corner raised a level: the north east corner of the
        /// second tile along, which leaves that tile with one corner up.
        /// </summary>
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
        public void ARampIsKeptByCopying()
        {
            var (simulation, at) = OneCorner();
            var slope = at.Offset(1, 0);
            Ok(simulation.BuildRail(slope, TrackPieces.WestEast));

            var copy = simulation.Snapshot()();

            Assert.AreEqual(Side.East, copy.Map.RampAt(slope));
        }

        [Test]
        public void TrackOnTheFlatSideOfASlopeNeedsNoFoundation()
        {
            var (simulation, at) = OneCorner();
            var slope = at.Offset(1, 0);

            Ok(simulation.BuildRail(slope, Track.Joining(Side.West, Side.South)));

            Assert.IsFalse(simulation.Map.HasFoundation(slope));
        }

        [Test]
        public void ACornerPieceClimbingASlopeLiesOnTheGround()
        {
            var (simulation, at) = OneCorner();
            // From the raised corner's side to a side that lies flat at the bottom. OpenTTD
            // refuses this; here diagonals climb any ground.
            Ok(simulation.BuildRail(at.Offset(1, 0), Track.Joining(Side.North, Side.West)));

            Assert.IsFalse(simulation.Map.HasFoundation(at.Offset(1, 0)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TrackFromAnOldLevelFoundationGoesOnToTheGroundByARamp(bool road)
        {
            var (simulation, at) = OneCorner();
            var slope = at.Offset(1, 0);
            if (road) Ok(simulation.BuildRoad(slope));
            else Ok(simulation.BuildRail(slope, TrackPieces.WestEast));
            // Founded level, as games saved before ramps have it.
            simulation.Map.SetFoundation(slope, true);

            if (road) Ok(simulation.BuildRoad(at));
            else Ok(simulation.BuildRail(at, TrackPieces.WestEast));

            Assert.AreEqual(Side.East, simulation.Map.RampAt(slope));
            Assert.IsTrue(simulation.Map.Joins(slope, at));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void ALineUpOrDownTheSlopeJoinsAllTheWay(bool road, bool down)
        {
            var (simulation, at) = OneCorner();
            var tiles = new List<TileCoord>();
            for (int i = 0; i < 5; i++) tiles.Add(at.Offset(down ? 4 - i : i, 0));

            foreach (var tile in tiles) Ok(road ? simulation.BuildRoad(tile) : simulation.BuildRail(tile, TrackPieces.WestEast));

            for (int i = 1; i < tiles.Count; i++) Assert.IsTrue(simulation.Map.Joins(tiles[i - 1], tiles[i]));
        }

        [Test]
        public void ARoadLineEndsAtATileThatWillNotTakeIt()
        {
            var (simulation, at) = OneCorner();
            var stop = at.Offset(6, 0);
            simulation.Map[stop] = TileType.House;
            var tiles = new List<TileCoord>();
            for (int i = 4; i < 10; i++) tiles.Add(at.Offset(i, 0));

            Ok(simulation.Execute(new BuildRoadLineCommand(tiles) { Company = simulation.Company.Id }));

            Assert.AreEqual(TileType.Road, simulation.Map[at.Offset(5, 0)]);
            Assert.AreEqual(TileType.Grass, simulation.Map[at.Offset(7, 0)]);
        }
    }
}
