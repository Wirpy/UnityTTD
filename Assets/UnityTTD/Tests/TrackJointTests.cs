using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Pieces of track that share a side of a tile meet there.</summary>
    public class TrackJointTests
    {
        private static Simulation Flat() =>
            new Simulation(new GameSettings { mapSize = 128, hillHeight = 0, townCount = 1, startMoney = 100000000 });

        private static TileCoord Open(Simulation game)
        {
            var map = game.Map;
            for (int y = 12; y + 20 < map.Height; y++)
            {
                for (int x = 12; x + 20 < map.Width; x++)
                {
                    bool open = true;
                    for (int dy = -10; dy <= 16 && open; dy++)
                    {
                        for (int dx = -10; dx <= 16 && open; dx++)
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

        /// <summary>Where every piece ends on one side of a tile, and which way it lies there.</summary>
        private static List<(float x, float y, float u, float v)> Ends(Simulation game, TileCoord tile, Side side)
        {
            var found = new List<(float, float, float, float)>();
            foreach (var (at, from) in new[] { (tile, side), (Track.Next(tile, side), Track.Opposite(side)) })
            {
                foreach (var exit in Track.Exits(game.Map.TrackAt(at), from))
                {
                    var leg = new RailLeg(at, from, exit);
                    if (game.TrackEndsApart(leg, from)) continue;
                    game.TrackPoint(leg, 0f, out float x, out float y, out float u, out float v);
                    float length = (float)Math.Sqrt(u * u + v * v);
                    found.Add((x, y, u / length, v / length));
                }
            }
            return found;
        }

        [Test]
        public void PiecesSharingASideMeetAtOnePointHoweverCurvesCross()
        {
            var random = new Random(7);
            for (int round = 0; round < 40; round++)
            {
                var game = Flat();
                var at = Open(game);
                for (int i = 0; i < 12; i++)
                {
                    var start = at.Offset(random.Next(-2, 8), random.Next(-2, 8));
                    var heading = (Side)random.Next(4);
                    if (i % 3 == 2) game.BuildRail(start, (TrackPieces)(1 << random.Next(6)));
                    else game.BuildCurve(start, heading, random.Next(2) == 0, TrackCurve.Sizes[random.Next(TrackCurve.Sizes.Length)]);
                }
                for (int dy = -10; dy <= 15; dy++)
                {
                    for (int dx = -10; dx <= 15; dx++)
                    {
                        var tile = at.Offset(dx, dy);
                        foreach (var side in new[] { Side.East, Side.North })
                        {
                            var ends = Ends(game, tile, side);
                            for (int i = 1; i < ends.Count; i++)
                            {
                                Assert.AreEqual(ends[0].x, ends[i].x, 0.001f, $"round {round} {tile} {side}");
                                Assert.AreEqual(ends[0].y, ends[i].y, 0.001f, $"round {round} {tile} {side}");
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void AWideCurveByItselfStaysOnItsArc()
        {
            foreach (int size in TrackCurve.Sizes)
            {
                var game = Flat();
                var at = Open(game);
                Assert.IsTrue(game.BuildCurve(at, Side.East, true, size).Ok);
                var curve = game.Curves[0];
                foreach (var leg in curve.Legs)
                {
                    for (int s = 0; s <= 8; s++)
                    {
                        game.TrackPoint(leg, s / 8f, out float x, out float y, out _, out _);
                        float nearest = float.MaxValue;
                        for (int i = 0; i <= 2000; i++)
                        {
                            curve.Point(i / 2000f, out float u, out float v, out _, out _);
                            nearest = Math.Min(nearest, (float)Math.Sqrt((x - u) * (x - u) + (y - v) * (y - v)));
                        }
                        Assert.Less(nearest, 0.05f, $"size {size} {leg.Tile}");
                    }
                }
            }
        }
    }
}
