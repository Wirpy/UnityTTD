using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class ClickingTests
    {
        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        private static TileCoord? Find(Simulation simulation, ClickKind kind)
        {
            for (int y = 0; y < simulation.Map.Height; y++)
            {
                for (int x = 0; x < simulation.Map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (simulation.ClickKindAt(tile) == kind) return tile;
                }
            }
            return null;
        }

        [Test]
        public void ANewMapHasStopsADepotAndIndustriesToOpen()
        {
            var simulation = new Simulation(new GameSettings(), CargoTests.TestContent());
            var stop = Find(simulation, ClickKind.Station);
            var depot = Find(simulation, ClickKind.Depot);
            var industry = Find(simulation, ClickKind.Industry);

            Assert.IsNotNull(simulation.StationAt(stop.Value));
            Assert.AreEqual(DepotKind.Road, simulation.DepotKindAt(depot.Value));
            Assert.IsNotNull(simulation.Cargo.At(industry.Value));
        }

        [Test]
        public void RoadHousesAndOpenGroundOpenNothing()
        {
            var simulation = new Simulation(new GameSettings());
            foreach (var type in new[] { TileType.Grass, TileType.Road, TileType.House })
            {
                bool seen = false;
                for (int y = 0; y < simulation.Map.Height && !seen; y++)
                {
                    for (int x = 0; x < simulation.Map.Width && !seen; x++)
                    {
                        var tile = new TileCoord(x, y);
                        if (simulation.Map[tile] != type || simulation.StopAt(tile) != null) continue;
                        Assert.AreEqual(ClickKind.Nothing, simulation.ClickKindAt(tile), type.ToString());
                        seen = true;
                    }
                }
                Assert.IsTrue(seen, type.ToString());
            }
            Assert.AreEqual(ClickKind.Nothing, simulation.ClickKindAt(new TileCoord(-1, 0)));
        }

        [Test]
        public void ADepotListsOnlyTheVehiclesInsideIt()
        {
            var simulation = new Simulation(new GameSettings());
            var depot = Find(simulation, ClickKind.Depot).Value;
            var bus = simulation.Buses[0];

            // The first bus starts out on the road.
            Run(simulation, 20f);
            Assert.IsEmpty(simulation.VehiclesInDepot(depot));

            // An order to stop in the depot parks it there.
            Assert.IsTrue(simulation.Execute(new AddOrderCommand(bus.Id, depot)).Ok);
            Assert.IsTrue(simulation.Execute(new SetOrderDepotCommand(bus.Id, bus.Orders.All.Count - 1, DepotChoice.Stop)).Ok);
            for (int i = 0; i < 20000 && !bus.Parked; i++) simulation.Step();

            Assert.IsTrue(bus.Parked);
            CollectionAssert.AreEqual(new IVehicle[] { bus }, simulation.VehiclesInDepot(depot));
        }
    }
}
