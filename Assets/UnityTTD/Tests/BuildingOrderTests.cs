using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Sea into land, stations under bridges, bridge changes, forests, rules and takeovers.</summary>
    public class BuildingOrderTests
    {
        private static Simulation Flat(int rivals = 0) =>
            new Simulation(new GameSettings { hillHeight = 0, startMoney = 10000000, startYear = 2000, vehicleBreakdowns = 0, rivals = rivals });

        private static IEnumerable<TileCoord> All(Simulation game) =>
            Simulation.Area(new TileCoord(0, 0), new TileCoord(game.Map.Width - 1, game.Map.Height - 1));

        [Test]
        public void RaisingTheGroundTurnsSeaIntoLand()
        {
            var game = new Simulation(new GameSettings { hillHeight = 0, startMoney = 10000000, seaCoasts = 3 });
            var sea = All(game).First(t => game.Map[t] == TileType.Water && !game.Map.IsCanal(t)
                && game.ChangeHeight(t.X, t.Y, 1).Ok);
            Assert.AreEqual(TileType.Grass, game.Map[sea]);
            Assert.AreEqual(1, game.Map.CornerHeight(sea.X, sea.Y));
        }

        [Test]
        public void ADiagonalAreaLiesAcrossTheTiles()
        {
            var tiles = Simulation.Area(new TileCoord(2, 2), new TileCoord(4, 4), true).ToList();
            CollectionAssert.AreEquivalent(new[] { new TileCoord(2, 2), new TileCoord(3, 3), new TileCoord(4, 4) }, tiles);
            Assert.AreEqual(5, Simulation.Area(new TileCoord(2, 2), new TileCoord(4, 2), true).Count());
        }

        [Test]
        public void ABridgeCanBeChangedForAnotherKind()
        {
            var game = Flat();
            var from = All(game).First(t => game.BuildBridge(t, t.Offset(5, 0), true, BridgeKind.Wooden).Ok);
            var span = game.Map.SpanAt(from);
            Assert.IsTrue(game.BuildBridge(from.Offset(5, 0), from, true, BridgeKind.SteelSuspension).Ok);
            Assert.AreEqual(BridgeKind.SteelSuspension, span.Bridge);
            Assert.AreSame(span, game.Map.SpanAt(from));
            Assert.IsFalse(game.BuildBridge(from, from.Offset(3, 0), true, span.Bridge).Ok);
        }

        [Test]
        public void AForestIsScatteredWithTheKindAskedFor()
        {
            var game = Flat();
            var centre = All(game).First(t => game.ScatterForest(t, 4).Ok);
            var planted = All(game).Where(t => game.Map.SpeciesAt(t) == 4).ToList();
            Assert.Greater(planted.Count, 0);
            Assert.IsTrue(planted.All(t => game.Map[t] == TileType.Trees));
        }

        [Test]
        public void TwoParallelTracksOnATileEachTakeASignal()
        {
            var game = Flat();
            var tile = All(game).First(t => game.Map[t] == TileType.Grass);
            game.Map.SetTrack(tile, TrackPieces.NorthEast | TrackPieces.SouthWest);
            game.Map.SetOwner(tile, 0);
            game.Map[tile] = TileType.Rail;
            Assert.IsTrue(game.BuildSignal(tile, SignalType.Path, Side.North).Ok);
            Assert.IsTrue(game.BuildSignal(tile, SignalType.Path, Side.South, SignalLook.Semaphore).Ok);
            Assert.AreEqual(1, game.SecondSignals.Count);
            Assert.IsTrue(game.SecondSignals[tile].Semaphore);
        }

        [Test]
        public void WithoutWiresElectricEnginesRunOnPlainRail()
        {
            var game = Flat();
            Assert.IsTrue(game.Available(RailType.Electric));
            Assert.IsTrue(game.SetRule(GameRule.NoElectricRail, 1).Ok);
            Assert.IsFalse(game.Available(RailType.Electric));
            Assert.IsTrue(game.SetRule(GameRule.NoElectricRail, 0).Ok);
            Assert.IsTrue(game.Available(RailType.Electric));
        }

        [Test]
        public void AHealthyComputerCompanyCanBeBought()
        {
            var game = Flat(1);
            var rival = game.Companies[1];
            int price = game.TakeoverPrice(rival);
            Assert.IsTrue(game.Execute(new BuyCompanyCommand(1)).Ok, price.ToString());
            Assert.IsTrue(rival.Closed);
        }

        [Test]
        public void ABusWaitsInTheDepotToUnbunchAndCanBeCalledInForService()
        {
            var game = Flat();
            var bus = game.Buses[0];
            for (int i = 0; i < 2000 && !game.SendToService(bus).Ok; i++) game.Step();
            var depot = game.RoadDepots.First();
            bus.Orders.Add(new Order(depot, OrderKind.Depot));
            Assert.IsTrue(game.SetOrderDepot(bus, 2, DepotChoice.Unbunch).Ok);
            Assert.IsFalse(game.SetOrderLoad(bus, 0, LoadChoice.Full).Ok);
            var stops = game.Stops;
            Assert.IsTrue(game.BuyBus(stops[0], stops[1]).Ok);
            var second = game.Buses[1];
            second.Orders.ShareWith(bus.Orders);
            bool waited = false;
            for (int i = 0; i < 40000; i++)
            {
                game.Step();
                waited |= bus.Parked || second.Parked;
            }
            Assert.IsTrue(waited);
            Assert.AreNotEqual(bus.Orders.UnbunchDay, second.Orders.UnbunchDay);
            Assert.Greater(bus.Orders.RoundTripDays, 0);
        }
    }
}
