using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class StationAndLandTests
    {
        private static Simulation Flat() => new Simulation(new GameSettings { hillHeight = 0, startMoney = 10000000, startYear = 2010, vehicleBreakdowns = 0 });

        private static void Run(Simulation game, float seconds)
        {
            for (float t = 0; t < seconds; t += Simulation.StepSeconds) game.Step();
        }

        private static void Ok(CommandResult result) => Assert.IsTrue(result.Ok, result.Error);

        /// <summary>A corner of a block of open grass, well clear of everything.</summary>
        private static TileCoord Open(Simulation game, int width, int height)
        {
            for (int y = 2; y < game.Map.Height - height - 2; y++)
            {
                for (int x = 2; x < game.Map.Width - width - 2; x++)
                {
                    bool clear = true;
                    for (int dy = -1; dy <= height && clear; dy++)
                    {
                        for (int dx = -1; dx <= width && clear; dx++)
                        {
                            var tile = new TileCoord(x + dx, y + dy);
                            clear = game.Map[tile] == TileType.Grass || game.Map[tile] == TileType.Trees;
                        }
                    }
                    if (clear) return new TileCoord(x, y);
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        private static void Road(Simulation game, TileCoord from, int length)
        {
            for (int i = 0; i < length; i++) Ok(game.BuildRoad(from.Offset(i, 0)));
        }

        private static List<TileCoord> Row(TileCoord from, int length)
        {
            var tiles = new List<TileCoord>();
            for (int i = 0; i < length; i++) tiles.Add(from.Offset(i, 0));
            return tiles;
        }

        private static void SetHeights(Simulation game, TileCoord from, int width, int height, int level)
        {
            for (int y = 0; y <= height; y++)
            {
                for (int x = 0; x <= width; x++) game.Map.SetCornerHeight(from.X + x, from.Y + y, level);
            }
        }

        [Test]
        public void ABayOpensOnlyOntoItsRoadAndGoesWhenRemoved()
        {
            var game = Flat();
            var at = Open(game, 8, 4);
            Road(game, at.Offset(0, 1), 8);
            var bay = at.Offset(3, 2);
            Ok(game.BuildStop(bay));
            Assert.IsTrue(game.Map.IsBay(bay));
            CollectionAssert.AreEqual(new[] { at.Offset(3, 1) }, new List<TileCoord>(game.Map.RoadLinks(bay)));
            Assert.IsFalse(game.RemoveRoad(at.Offset(3, 1)).Ok, "The road a bay opens onto stays.");
            Ok(game.RemoveStop(bay));
            Assert.AreEqual(TileType.Grass, game.Map[bay]);
            Assert.IsFalse(game.Map.IsBay(bay));
        }

        [Test]
        public void ABusTurnsIntoABayAndComesOutAgain()
        {
            var game = Flat();
            var at = Open(game, 10, 4);
            Road(game, at.Offset(0, 1), 10);
            var first = at.Offset(2, 2);
            var second = at.Offset(7, 0);
            Ok(game.BuildStop(first));
            Ok(game.BuildStop(second));
            Ok(game.BuildRoadDepot(at.Offset(0, 0)));
            Ok(game.BuyBus(game.StopAt(first), game.StopAt(second)));
            var bus = game.Buses[game.Buses.Count - 1];
            bool reachedFirst = false, reachedSecond = false;
            for (int i = 0; i < (int)(60f / Simulation.StepSeconds); i++)
            {
                game.Step();
                if (!bus.AtStop) continue;
                bus.GetSegment(out _, out var to, out _);
                reachedFirst |= to.Equals(first);
                reachedSecond |= to.Equals(second);
            }
            Assert.IsTrue(reachedFirst && reachedSecond);
            Assert.IsFalse(game.RemoveStop(first).Ok, "A bus still calls there.");
        }

        [Test]
        public void RemovingAStopTakesItOutOfOrders()
        {
            var game = Flat();
            var at = Open(game, 10, 3);
            Road(game, at.Offset(0, 1), 10);
            Ok(game.BuildStop(at.Offset(2, 1)));
            Ok(game.BuildStop(at.Offset(7, 1)));
            Ok(game.BuildRoadDepot(at.Offset(0, 0)));
            Ok(game.BuyBus(game.StopAt(at.Offset(2, 1)), game.StopAt(at.Offset(7, 1))));
            var bus = game.Buses[game.Buses.Count - 1];
            Ok(game.RemoveStop(at.Offset(7, 1)));
            Assert.AreEqual(1, bus.Orders.All.Count);
        }

        [Test]
        public void PartOfATrainStationCanBeRemoved()
        {
            var game = Flat();
            var at = Open(game, 6, 2);
            Ok(game.BuildRailStation(at, at.Offset(4, 0)));
            var station = game.RailStationAt(at);
            Ok(game.RemoveStationTile(at));
            Assert.AreSame(station, game.RailStationAt(at.Offset(4, 0)));
            Assert.AreEqual(4, station.PlatformLength(at.Offset(1, 0)));
            Assert.AreEqual(at.Offset(1, 0), station.Tile);
            Assert.AreEqual(at.Offset(1, 0), station.Cargo.Low);
            // Taking the middle out leaves two short platforms of one station.
            Ok(game.RemoveStationTile(at.Offset(2, 0)));
            Assert.AreEqual(1, station.PlatformLength(at.Offset(1, 0)));
            Assert.AreEqual(2, station.PlatformLength(at.Offset(3, 0)));
            foreach (int x in new[] { 1, 3, 4 }) Ok(game.RemoveStationTile(at.Offset(x, 0)));
            Assert.AreEqual(0, game.RailStations.Count);
        }

        [Test]
        public void StationsJoinAtADistanceAndTakeAName()
        {
            var game = Flat();
            var at = Open(game, 10, 4);
            Road(game, at.Offset(0, 0), 10);
            Ok(game.BuildStop(at.Offset(1, 0)));
            Ok(game.BuildStop(at.Offset(6, 0)));
            Ok(game.BuildRailStation(at.Offset(1, 3), at.Offset(4, 3)));
            var near = game.StopAt(at.Offset(1, 0));
            var far = game.StopAt(at.Offset(6, 0));
            var rail = game.RailStationAt(at.Offset(1, 3));

            Ok(game.RenameStation(far.Tile, "Central"));
            Assert.IsFalse(game.RenameStation(near.Tile, "Central").Ok, "Names are not shared.");
            Ok(game.JoinStations(near.Tile, far.Tile));
            Ok(game.JoinStations(rail.Tile, near.Tile));
            Assert.IsTrue(near.SameStationAs(far) && rail.SameStationAs(far));
            Assert.AreEqual("Central", game.StationName(near));
            Assert.AreEqual("Central", game.StationName(rail));
            Assert.IsFalse(game.JoinStations(near.Tile, far.Tile).Ok);

            var loaded = SaveGame.Read(SaveGame.Write(game));
            Assert.AreEqual("Central", loaded.StationName(loaded.RailStationAt(rail.Tile)));
            SaveTests.AssertSame(game, loaded);

            Ok(game.RenameStation(near.Tile, ""));
            StringAssert.DoesNotContain("Central", game.StationName(far));
        }

        [Test]
        public void StationsTooFarApartDoNotJoin()
        {
            var game = Flat();
            var at = Open(game, 16, 2);
            Road(game, at, 16);
            Ok(game.BuildStop(at.Offset(0, 0)));
            Ok(game.BuildStop(at.Offset(14, 0)));
            Assert.IsFalse(game.JoinStations(at, at.Offset(14, 0)).Ok);
        }

        [Test]
        public void DraggingAlongTrackSpacesSignals()
        {
            var game = Flat();
            var at = Open(game, 14, 1);
            var line = Row(at, 13);
            Ok(game.BuildRailLine(line));
            Ok(game.BuildSignalLine(line));
            var placed = new List<int>();
            for (int i = 0; i < line.Count; i++)
            {
                if (game.Signals.ContainsKey(line[i])) placed.Add(i);
            }
            CollectionAssert.AreEqual(new[] { 0, 4, 8, 12 }, placed);
            foreach (int i in placed)
            {
                Assert.AreEqual(Side.East, game.Signals[line[i]].Facing);
                Assert.IsTrue(game.Signals[line[i]].OneWay);
            }
        }

        [Test]
        public void NewAirportsBuildAndTheBigOneHasFourRunways()
        {
            var game = Flat();
            var at = Open(game, 4, 2);
            Ok(game.BuildAirport(at, AirportType.Get("helistation")));
            Assert.IsTrue(game.AirportAt(at).Type.HelicoptersOnly);
            var big = AirportType.Get("intercontinental");
            Assert.AreEqual(4, big.Runways);
            var spot = Open(game, big.Width, big.Depth);
            Ok(game.BuildAirport(spot, big));
            var airport = game.AirportAt(spot);
            CollectionAssert.AreEqual(new[] { 0, 9 }, airport.LandingRows);
            CollectionAssert.AreEqual(new[] { 1, 10 }, airport.TakeoffRows);
            Assert.IsFalse(airport.IsRunway(airport.HangarCell.Y));
        }

        [Test]
        public void HelicoptersFlyBetweenAHelistationAndAHelidepot()
        {
            var game = Flat();
            var from = Open(game, 4, 2);
            Ok(game.BuildAirport(from, AirportType.Get("helistation")));
            var to = Open(game, 2, 2);
            Ok(game.BuildAirport(to, AirportType.Get("helidepot")));
            var type = System.Array.Find(game.Settings.planes, p => p.helicopter && game.CanBuy(p));
            Ok(game.BuyAircraft(from, type));
            var craft = game.Aircraft[0];
            Ok(game.AddAircraftOrder(craft, from.Offset(2, 0)));
            Ok(game.AddAircraftOrder(craft, to.Offset(0, 1)));
            Ok(game.StartStopAircraft(craft));
            var far = game.AirportAt(to);
            far.Gate(0, out var x, out var y);
            bool landed = false;
            for (int i = 0; i < (int)(200f / Simulation.StepSeconds) && !landed; i++)
            {
                game.Step();
                landed = craft.Phase == FlightPhase.AtGate && System.Math.Abs(craft.X - x) < 0.1f && System.Math.Abs(craft.Y - y) < 0.1f;
            }
            Assert.IsTrue(landed);
        }

        [Test]
        public void AShipCrossesAnAqueduct()
        {
            var game = Flat();
            var at = Open(game, 12, 3);
            // A plateau with a valley across the middle of it, one level down.
            SetHeights(game, at, 12, 3, 1);
            for (int y = 0; y <= 3; y++)
            {
                for (int x = 5; x <= 7; x++) game.Map.SetCornerHeight(at.X + x, at.Y + y, 0);
            }
            var west = at.Offset(4, 1);
            var east = at.Offset(7, 1);
            Assert.IsFalse(game.BuildAqueduct(at.Offset(2, 1), east).Ok, "Its ends go on slopes.");
            Ok(game.BuildAqueduct(west, east));
            for (int x = 0; x < 4; x++) Ok(game.BuildCanal(at.Offset(x, 1)));
            for (int x = 8; x < 12; x++) Ok(game.BuildCanal(at.Offset(x, 1)));
            var route = game.FindWaterRoute(at.Offset(0, 1), at.Offset(11, 1));
            Assert.IsNotNull(route);
            CollectionAssert.IsSubsetOf(new[] { west, east }, route);

            var loaded = SaveGame.Read(SaveGame.Write(game));
            SaveTests.AssertSame(game, loaded);
            Assert.IsTrue(loaded.Map.SpanAt(west).Water);

            Ok(game.RemoveWaterWork(west));
            Assert.IsNull(game.FindWaterRoute(at.Offset(0, 1), at.Offset(11, 1)));
            Assert.AreEqual(TileType.Grass, game.Map[east]);
        }

        [Test]
        public void LandCanBeDugAwayBesideABuildingWhichStaysAtItsHeight()
        {
            var game = Flat();
            var at = Open(game, 5, 5);
            SetHeights(game, at, 5, 5, 2);
            var road = at.Offset(2, 2);
            Ok(game.BuildRoad(road));
            Ok(game.ChangeHeight(road.X, road.Y, -1));
            Assert.IsTrue(game.Map.HasFoundation(road));
            Assert.AreEqual(2, game.Map.TileHeight(road));
            Assert.IsFalse(game.ChangeHeight(road.X + 1, road.Y + 1, 1).Ok, "It cannot be lifted.");
            Ok(game.ChangeHeight(road.X, road.Y, 1));
            Assert.IsFalse(game.Map.HasFoundation(road));
        }

        [Test]
        public void TheSeaFloodsLandLoweredBesideIt()
        {
            var game = Flat();
            var at = Open(game, 6, 4);
            SetHeights(game, at, 6, 4, 1);
            // Sea along the western column.
            for (int y = 0; y < 4; y++)
            {
                game.Map.SetCornerHeight(at.X, at.Y + y, 0);
                game.Map.SetCornerHeight(at.X, at.Y + y + 1, 0);
                game.Map.SetCornerHeight(at.X + 1, at.Y + y, 0);
                game.Map.SetCornerHeight(at.X + 1, at.Y + y + 1, 0);
                game.Map[at.Offset(0, y)] = TileType.Water;
            }
            Ok(game.LevelLand(at.Offset(1, 1), at.Offset(2, 1), 0));
            Assert.AreNotEqual(TileType.Water, game.Map[at.Offset(2, 1)], "It takes a while.");
            Run(game, 20f);
            Assert.AreEqual(TileType.Water, game.Map[at.Offset(1, 1)]);
            Assert.AreEqual(TileType.Water, game.Map[at.Offset(2, 1)]);
            SaveTests.AssertSame(game, SaveGame.Read(SaveGame.Write(game)));
        }
    }
}
