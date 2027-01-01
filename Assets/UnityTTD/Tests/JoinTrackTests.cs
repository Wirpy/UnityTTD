using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Autorail meeting the end of a line, and the shape of the line where it does.</summary>
    public class JoinTrackTests
    {
        private static Simulation Game()
        {
            var game = new Simulation(new GameSettings { mapSize = 64, hillHeight = 0, townCount = 0, startMoney = 10000000 });
            // A diagonal heading south-east, which ends by leaving (7, 11) to the south.
            foreach (var piece in BuildPlan.Autorail(new TileCoord(4, 14), new TileCoord(7, 11), 0.5f, 0.5f))
            {
                Assert.IsTrue(game.BuildRail(piece.Tile, piece.Piece).Ok);
            }
            return game;
        }

        private static (TileCoord tile, TrackPieces piece) LooseEnd(Simulation game, out Side side)
        {
            var pieces = BuildPlan.Autorail(new TileCoord(4, 14), new TileCoord(7, 11), 0.5f, 0.5f);
            var last = pieces[pieces.Count - 1];
            Track.Ends(last.Piece, out var a, out var b);
            var next = Track.Next(last.Tile, a);
            side = game.Map.TrackAt(next) == TrackPieces.None ? a : b;
            return (last.Tile, last.Piece);
        }

        [Test]
        public void AStraightDragBesideADiagonalEndStartsWithTheCornerToIt()
        {
            var game = Game();
            var end = LooseEnd(game, out var side);
            var start = Track.Next(end.tile, side);
            var from = Track.Opposite(side);
            // East or south, whichever turns off the way the line came in.
            var to = from == Side.North ? start.Offset(6, 0) : start.Offset(0, -6);
            var run = game.Autorail(start, to, 0.5f, 0.5f);
            Assert.IsTrue(Track.Touches(run[0].Piece, from));
            Assert.IsTrue(Track.Touches(run[0].Piece, from == Side.North ? Side.East : Side.South));
        }

        [Test]
        public void ADragAwayFromAnyTrackIsAsBefore()
        {
            var game = Game();
            TileCoord start = new TileCoord(20, 20), to = new TileCoord(26, 20);
            CollectionAssert.AreEqual(BuildPlan.Autorail(start, to, 0.5f, 0.5f), game.Autorail(start, to, 0.5f, 0.5f));
        }

        [Test]
        public void TheLineNeverHeadsBackWhereADiagonalTurnsStraight()
        {
            var game = Game();
            var end = LooseEnd(game, out var side);
            var start = Track.Next(end.tile, side);
            var run = game.Autorail(start, start.Offset(6, 0), 0.5f, 0.5f);
            foreach (var piece in run) Assert.IsTrue(game.BuildRail(piece.Tile, piece.Piece).Ok);

            // From the corner on, the heading turns towards east and stays within an eighth of a turn.
            var from = Track.Opposite(side);
            var entry = from;
            foreach (var piece in run)
            {
                Track.Ends(piece.Piece, out var a, out var b);
                var exit = a == entry ? b : a;
                for (int i = 0; i <= 10; i++)
                {
                    game.TrackPoint(new RailLeg(piece.Tile, entry, exit), i / 10f, out _, out _, out float x, out float y);
                    Assert.Greater(x, 0f);
                    Assert.LessOrEqual(System.Math.Abs(y), x * 1.25f, $"heading at {piece.Tile} {i}");
                }
                entry = Track.Opposite(exit);
            }
        }
    }
}
