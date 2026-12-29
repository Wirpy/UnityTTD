using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class SpanTests
    {
        private static Simulation NewGame()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 1000000, vehicleBreakdowns = 0 });
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 48; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (simulation.Map[tile] == TileType.Trees) simulation.Map[tile] = TileType.Grass;
                }
            }
            return simulation;
        }

        /// <summary>A flat-topped ridge one level high, sloping up at x = 8 and down at x = 12.</summary>
        private static void Ridge(Simulation simulation)
        {
            for (int y = 0; y <= 8; y++)
            {
                for (int x = 9; x <= 12; x++) simulation.Map.SetCornerHeight(x, y, 1);
            }
        }

        [Test]
        public void BridgesCrossOneAnotherOnlyAtDifferentHeights()
        {
            var simulation = NewGame();
            Assert.IsTrue(simulation.BuildBridge(new TileCoord(20, 4), new TileCoord(26, 4), true).Ok);
            var again = simulation.BuildBridge(new TileCoord(23, 1), new TileCoord(23, 7), false);
            Assert.IsFalse(again.Ok);

            foreach (int y in new[] { 1, 2, 7, 8 })
            {
                for (int x = 23; x <= 24; x++) simulation.Map.SetCornerHeight(x, y, 1);
            }
            var higher = simulation.BuildBridge(new TileCoord(23, 1), new TileCoord(23, 7), false);
            Assert.IsTrue(higher.Ok, higher.Error);
            Assert.AreEqual(2, simulation.Map.LayersAt(new TileCoord(23, 4)).Count);
        }

        [Test]
        public void RoadRunsOverABridgeAndUnderIt()
        {
            var simulation = NewGame();
            for (int y = 2; y <= 6; y++) Assert.IsTrue(simulation.BuildRoad(new TileCoord(23, y)).Ok);
            Assert.IsTrue(simulation.BuildBridge(new TileCoord(20, 4), new TileCoord(26, 4), true).Ok);
            simulation.BuildRoad(new TileCoord(19, 4));
            simulation.BuildRoad(new TileCoord(27, 4));

            var over = PathFinder.FindRoad(simulation.Map, new TileCoord(19, 4), new TileCoord(27, 4));
            Assert.AreEqual(4, over.Count);
            var under = PathFinder.FindRoad(simulation.Map, new TileCoord(23, 2), new TileCoord(23, 6));
            Assert.AreEqual(5, under.Count);
            Assert.IsNull(PathFinder.FindRoad(simulation.Map, new TileCoord(23, 2), new TileCoord(27, 4)));
            Assert.IsFalse(simulation.BuildStop(new TileCoord(23, 4)).Ok);

            Assert.IsTrue(simulation.RemoveRoad(new TileCoord(26, 4)).Ok);
            Assert.AreEqual(0, simulation.Map.LayersAt(new TileCoord(23, 4)).Count);
            Assert.AreEqual(TileType.Grass, simulation.Map[new TileCoord(20, 4)]);
        }

        [Test]
        public void TunnelComesOutAtTheSameHeight()
        {
            var simulation = NewGame();
            Ridge(simulation);
            var result = simulation.BuildTunnel(new TileCoord(8, 4), true);
            Assert.IsTrue(result.Ok, result.Error);
            var span = simulation.Map.SpanAt(new TileCoord(8, 4));
            Assert.AreEqual(new TileCoord(12, 4), span.B);
            // Road can be laid on the hill above it.
            Assert.IsTrue(simulation.BuildRoad(new TileCoord(10, 4)).Ok);
        }

        [Test]
        public void EveryTileOfATunnelHasItsPiece()
        {
            var simulation = NewGame();
            Ridge(simulation);
            Assert.IsTrue(simulation.BuildTunnel(new TileCoord(8, 4), false).Ok);
            var pieces = new List<TunnelPiece>();
            for (int x = 7; x <= 13; x++) simulation.Map.TunnelPiecesAt(new TileCoord(x, 4), pieces);
            simulation.Map.TunnelPiecesAt(new TileCoord(10, 5), pieces);

            Assert.AreEqual(5, pieces.Count);
            for (int i = 0; i < pieces.Count; i++)
            {
                Assert.AreEqual(new TileCoord(8 + i, 4), pieces[i].Tile);
                Assert.AreEqual(Side.West, pieces[i].From);
                Assert.AreEqual(Side.East, pieces[i].To);
                Assert.AreEqual(0f, pieces[i].FromLevel);
                Assert.IsFalse(pieces[i].Road);
            }
        }

        [Test]
        public void ATunnelIsTheSameAfterLoading()
        {
            var simulation = NewGame();
            Ridge(simulation);
            var tile = new TileCoord(8, 4);
            Assert.IsTrue(simulation.BuildTunnel(tile, true).Ok);

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(simulation.Map.SpanAt(tile).Bridge, loaded.Map.SpanAt(tile).Bridge);
        }

        [Test]
        public void ATrainRunsThroughATunnelUnderAnotherLine()
        {
            var simulation = NewGame();
            Ridge(simulation);
            Assert.IsTrue(simulation.BuildTunnel(new TileCoord(8, 4), false).Ok);
            for (int y = 2; y <= 6; y++) Assert.IsTrue(simulation.BuildRail(new TileCoord(10, y), TrackPieces.SouthNorth).Ok);
            for (int x = 3; x <= 7; x++) Assert.IsTrue(simulation.BuildRail(new TileCoord(x, 4), TrackPieces.WestEast).Ok);
            for (int x = 13; x <= 17; x++) Assert.IsTrue(simulation.BuildRail(new TileCoord(x, 4), TrackPieces.WestEast).Ok);
            var west = new TileCoord(2, 4);
            var east = new TileCoord(18, 4);
            Assert.IsTrue(simulation.BuildDepot(west).Ok);
            Assert.IsTrue(simulation.BuildDepot(east).Ok);

            Assert.IsTrue(simulation.BuyTrain(west, simulation.Settings.engines[0], 2).Ok);
            var train = simulation.Trains[0];
            simulation.AddOrder(train, east);
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);

            bool inside = false;
            for (int i = 0; i < 2000 && !(train.State == TrainState.InDepot && train.Depot.Equals(east)); i++)
            {
                simulation.Step();
                if (train.GetCar(0, out var leg, out _) && leg.Span != null) inside = true;
            }
            Assert.IsTrue(inside);
            Assert.AreEqual(east, train.Depot);
        }
    }
}
