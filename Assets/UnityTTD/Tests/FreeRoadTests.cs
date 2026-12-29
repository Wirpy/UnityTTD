using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class FreeRoadTests
    {
        private static Simulation Rich() => new Simulation(new GameSettings { startMoney = 10000000, vehicleBreakdowns = 0 });

        /// <summary>The lower left corner of an empty flat block of this size.</summary>
        private static TileCoord OpenBlock(Simulation simulation, int width, int height)
        {
            for (int y = 1; y + height < simulation.Map.Height - 1; y++)
            {
                for (int x = 1; x + width < simulation.Map.Width - 1; x++)
                {
                    bool open = true;
                    for (int dy = -1; dy <= height && open; dy++)
                    {
                        for (int dx = -1; dx <= width && open; dx++)
                        {
                            var tile = new TileCoord(x + dx, y + dy);
                            open = (simulation.Map[tile] == TileType.Grass || simulation.Map[tile] == TileType.Trees) && simulation.Map.IsFlat(tile) && simulation.Map.TileHeight(tile) == 0;
                        }
                    }
                    if (!open) continue;
                    simulation.DemolishArea(new TileCoord(x - 1, y - 1), new TileCoord(x + width, y + height));
                    return new TileCoord(x, y);
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        private static List<TileCoord> Path(TileCoord start, params (int dx, int dy)[] steps)
        {
            var path = new List<TileCoord> { start };
            foreach (var (dx, dy) in steps) path.Add(path[path.Count - 1].Offset(dx, dy));
            return path;
        }

        /// <summary>Road along the bottom, up and over on a bridge that bends, and down to road again.</summary>
        private static void Bridge(Simulation simulation, TileCoord at, out TileCoord west, out TileCoord east)
        {
            west = at;
            var start = at.Offset(1, 0);
            Assert.IsTrue(simulation.BuildRoad(west).Ok);
            var up = simulation.BuildFreeRoad(Path(start, (1, 0), (1, 0), (0, 1), (0, 1), (1, 0)), 1);
            Assert.IsTrue(up.Ok, up.Error);
            var down = simulation.BuildFreeRoad(Path(start.Offset(3, 2), (1, 0), (1, 0), (1, 0)), -1);
            Assert.IsTrue(down.Ok, down.Error);
            east = start.Offset(5, 2);
            Assert.AreEqual(TileType.Road, simulation.Map[east]);
        }

        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        [Test]
        public void ABendingRoadBridgeJoinsTheRoadsAtItsEnds()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 10, 6);
            Bridge(simulation, at, out var west, out var east);

            var route = PathFinder.FindRoad(simulation.Map, west, east);
            Assert.IsNotNull(route);
            Assert.AreEqual(2, route.Count);
            var over = simulation.Map.FreeRoadBetween(west, east, false);
            Assert.AreEqual(over.Legs.Count + 1, over.Length);
            Assert.IsTrue(over.Legs.Count >= 6);
            Assert.AreEqual(TileType.RoadRamp, simulation.Map[at.Offset(1, 0)]);
            Assert.IsNull(PathFinder.FindTram(simulation.Map, west, east));
            // Road goes underneath; a stop does not.
            var middle = at.Offset(3, 1);
            Assert.IsTrue(simulation.Map.UnderBridge(middle));
            Assert.IsTrue(simulation.BuildRoad(middle).Ok);
            Assert.IsFalse(simulation.BuildStop(middle).Ok);
        }

        [Test]
        public void ABusDrivesOverItAndItCannotBeTakenFromUnderIt()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 12, 6);
            Bridge(simulation, at, out var west, out var east);
            var first = west.Offset(-1, 0);
            var last = east.Offset(1, 0);
            Assert.IsTrue(simulation.BuildRoad(first).Ok);
            Assert.AreEqual(TileType.Road, simulation.Map[last]);
            Assert.IsTrue(simulation.BuildStop(first).Ok);
            Assert.IsTrue(simulation.BuildStop(last).Ok);
            Assert.IsTrue(simulation.BuildRoadDepot(west.Offset(0, 1)).Ok);
            var bought = simulation.BuyBus(simulation.Stops[simulation.Stops.Count - 2], simulation.Stops[simulation.Stops.Count - 1]);
            Assert.IsTrue(bought.Ok, bought.Error);
            var bus = simulation.Buses[simulation.Buses.Count - 1];

            bool up = false, arrived = false;
            for (int i = 0; i < 4000 && !arrived; i++)
            {
                simulation.Step();
                up |= bus.OffTheGround;
                if (bus.OffTheGround)
                {
                    bus.GetSegment(out var from, out var to, out _);
                    Assert.AreEqual(1, from.ManhattanDistance(to));
                    var piece = simulation.TopFreeRoad(to) ?? simulation.TopFreeRoad(from);
                    Assert.IsFalse(simulation.RemoveFreeRoad(piece.Tile, piece.Piece, piece.HeightA, piece.HeightB).Ok);
                }
                arrived = up && bus.AtStop;
            }
            Assert.IsTrue(up, "It never went up.");
            Assert.IsTrue(arrived, "It never got across.");

            // A game saved on the way carries on the same.
            for (int i = 0; i < 4000 && !bus.OffTheGround; i++) simulation.Step();
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Run(simulation, 5f);
            Run(loaded, 5f);
            var other = loaded.Buses[loaded.Buses.Count - 1];
            Assert.AreEqual(bus.Position, other.Position);
            Assert.AreEqual(bus.OffTheGround, other.OffTheGround);
        }

        [Test]
        public void ATramNeedsTramwayAllTheWay()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 10, 6);
            Bridge(simulation, at, out var west, out var east);
            Assert.IsTrue(simulation.BuildTram(west).Ok);
            Assert.IsTrue(simulation.BuildTram(east).Ok);
            Assert.IsNull(PathFinder.FindTram(simulation.Map, west, east));
            var laid = simulation.BuildTram(at.Offset(1, 0));
            Assert.IsTrue(laid.Ok, laid.Error);
            Assert.IsNotNull(PathFinder.FindTram(simulation.Map, west, east));
            Assert.IsTrue(simulation.ClearTile(at.Offset(1, 0)).Ok);
            Assert.IsNull(PathFinder.FindTram(simulation.Map, west, east));
            Assert.IsNotNull(PathFinder.FindRoad(simulation.Map, west, east));
        }

        [Test]
        public void ItBranchesAndIsLiftedAway()
        {
            var simulation = Rich();
            var at = OpenBlock(simulation, 10, 6);
            Bridge(simulation, at, out var west, out var east);
            var fork = at.Offset(3, 1);
            var branch = simulation.BuildFreeRoad(Path(fork, (1, 0), (1, 0)), 0);
            Assert.IsTrue(branch.Ok, branch.Error);
            var down = simulation.BuildFreeRoad(Path(fork.Offset(2, 0), (1, 0), (1, 0), (1, 0)), -1);
            Assert.IsTrue(down.Ok, down.Error);
            var side = fork.Offset(5, 0);
            Assert.AreEqual(TileType.Road, simulation.Map[side]);
            Assert.IsNotNull(PathFinder.FindRoad(simulation.Map, west, side));
            Assert.IsNotNull(PathFinder.FindRoad(simulation.Map, west, east));

            var all = new List<FreeRoad>(simulation.Map.FreeRoads);
            foreach (var piece in all) Assert.IsTrue(simulation.RemoveFreeRoad(piece.Tile, piece.Piece, piece.HeightA, piece.HeightB).Ok);
            Assert.IsFalse(simulation.Map.HasFreeRoads);
            Assert.AreEqual(TileType.Grass, simulation.Map[at.Offset(1, 0)]);
            Assert.IsNull(PathFinder.FindRoad(simulation.Map, west, east));
        }
    }
}
