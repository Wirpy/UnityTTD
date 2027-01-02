using System;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>What is drawn where wide curves meet other track.</summary>
    public class CurveDrawingTests
    {
        private static Simulation Flat() =>
            new Simulation(new GameSettings { mapSize = 128, hillHeight = 0, townCount = 1, startMoney = 10000000 });

        private static TileCoord Open(Simulation game)
        {
            var map = game.Map;
            for (int y = 8; y + 16 < map.Height; y++)
            {
                for (int x = 8; x + 16 < map.Width; x++)
                {
                    bool open = true;
                    for (int dy = -6; dy <= 10 && open; dy++)
                    {
                        for (int dx = -6; dx <= 10 && open; dx++)
                        {
                            var type = map[new TileCoord(x + dx, y + dy)];
                            open = type == TileType.Grass || type == TileType.Trees;
                        }
                    }
                    if (open) return new TileCoord(x, y);
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        [Test]
        public void ALineRunningStraightOnIntoACurveShowsThePiecesTheArcLeaves()
        {
            var game = Flat();
            var at = Open(game);
            Assert.IsTrue(game.BuildCurve(at, Side.East, true, 5).Ok);
            // The curve ends going north up the fifth column. A line comes up that column to it.
            Assert.IsFalse(game.CurveTrackShows(at.Offset(4, 3), TrackPieces.SouthNorth));
            Assert.IsTrue(game.BuildRail(at.Offset(4, 1), TrackPieces.SouthNorth).Ok);
            Assert.IsTrue(game.BuildRail(at.Offset(4, 2), TrackPieces.SouthNorth).Ok);
            Assert.IsTrue(game.CurveTrackShows(at.Offset(4, 3), TrackPieces.SouthNorth));
            Assert.IsTrue(game.CurveTrackShows(at.Offset(4, 4), TrackPieces.SouthNorth));
            Assert.IsFalse(game.CurveTrackShows(at.Offset(1, 0), TrackPieces.WestEast));
        }

        [Test]
        public void ACurveByItselfOrCarriedOnByTrackIsDrawnWhole()
        {
            var game = Flat();
            var at = Open(game);
            Assert.IsTrue(game.BuildCurve(at, Side.East, true, 5).Ok);
            Assert.IsTrue(game.BuildRail(at.Offset(4, 5), TrackPieces.SouthNorth).Ok);
            game.CurveSpan(game.Curves[0], out float from, out float to);
            Assert.AreEqual(0f, from);
            Assert.AreEqual(1f, to);
        }

        [Test]
        public void ACurveThatOverrunsAnotherStopsWhereTheyMeet()
        {
            var game = Flat();
            var at = Open(game);
            Assert.IsTrue(game.BuildCurve(at, Side.East, true, 5).Ok);
            Assert.IsTrue(game.BuildCurve(at.Offset(1, 0), Side.East, true, 2).Ok);
            game.CurveSpan(game.Curves[1], out float from, out float to);
            Assert.AreEqual(0f, from);
            Assert.Less(to, 0.9f);
            game.Curves[1].Point(to, out float x, out float y, out _, out _);
            float nearest = float.MaxValue;
            for (int i = 0; i <= 640; i++)
            {
                game.Curves[0].Point(i / 640f, out float u, out float v, out _, out _);
                nearest = Math.Min(nearest, (float)Math.Sqrt((x - u) * (x - u) + (y - v) * (y - v)));
            }
            Assert.Less(nearest, 0.02f);
        }
    }
}
