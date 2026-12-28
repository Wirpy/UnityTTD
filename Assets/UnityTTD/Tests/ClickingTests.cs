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

        [Test]
        public void ABusBoughtInADepotWaitsThereForOrders()
        {
            var simulation = new Simulation(new GameSettings());
            var depot = Find(simulation, ClickKind.Depot).Value;
            int before = simulation.Buses.Count;
            double money = simulation.Company.Money;

            Assert.IsTrue(simulation.Execute(new BuyRoadVehicleCommand(depot, VehicleKind.Bus)).Ok);
            var bus = simulation.Buses[before];
            Assert.IsTrue(bus.Parked);
            Assert.Less(simulation.Company.Money, money);
            CollectionAssert.Contains(simulation.VehiclesInDepot(depot), bus);
            Run(simulation, 5f);
            Assert.IsTrue(bus.Parked);

            // Without orders it has nowhere to go.
            Assert.IsFalse(simulation.Execute(new StartStopDepotCommand(depot, true)).Ok);
            Assert.IsTrue(simulation.Execute(new AddOrderCommand(bus.Id, simulation.Buses[0].Orders.All[0].Tile)).Ok);
            Assert.IsTrue(simulation.Execute(new AddOrderCommand(bus.Id, simulation.Buses[0].Orders.All[1].Tile)).Ok);
            Assert.IsTrue(simulation.Execute(new StartStopDepotCommand(depot, true)).Ok);
            Run(simulation, 20f);
            Assert.IsFalse(bus.IsInDepot);
            Assert.Greater(bus.ProfitThisYear + bus.Passengers + bus.Position, 0);
        }

        [Test]
        public void ADepotOnlySellsWhatItKeeps()
        {
            var simulation = new Simulation(new GameSettings(), CargoTests.TestContent());
            var depot = Find(simulation, ClickKind.Depot).Value;
            Assert.IsFalse(simulation.Execute(new BuyRoadVehicleCommand(depot, VehicleKind.Tram)).Ok);
            Assert.IsFalse(simulation.Execute(new BuyRoadVehicleCommand(depot, VehicleKind.Train)).Ok);
            Assert.IsFalse(simulation.Execute(new BuyRoadVehicleCommand(depot, VehicleKind.Truck)).Ok);
            Assert.IsFalse(simulation.Execute(new BuyRoadVehicleCommand(new TileCoord(-1, 0), VehicleKind.Bus)).Ok);
            Assert.IsFalse(simulation.Execute(new BuyRoadVehicleCommand(depot, VehicleKind.Bus, "Nothing")).Ok);
        }

        [Test]
        public void VehiclesAreClonedIntoADepotAndAllSoldAtOnce()
        {
            var simulation = new Simulation(new GameSettings());
            var depot = Find(simulation, ClickKind.Depot).Value;
            var bus = simulation.Buses[0];
            int before = simulation.Buses.Count;
            Assert.IsTrue(simulation.Execute(new CloneVehicleCommand(bus, true, depot)).Ok);
            Assert.IsTrue(simulation.Execute(new CloneVehicleCommand(bus, false, depot)).Ok);
            Assert.AreEqual(before + 2, simulation.Buses.Count);
            Assert.IsTrue(simulation.Buses[before].Orders.SharesWith(bus.Orders));
            Assert.IsTrue(simulation.Buses[before + 1].Parked);
            Assert.Greater(simulation.ValueInDepot(depot, 0), 0);

            double money = simulation.Company.Money;
            Assert.IsTrue(simulation.Execute(new SellDepotCommand(depot)).Ok);
            Run(simulation, 1f);
            Assert.AreEqual(before, simulation.Buses.Count);
            Assert.Greater(simulation.Company.Money, money);
            Assert.IsFalse(simulation.Execute(new SellDepotCommand(depot)).Ok);
        }

        [Test]
        public void SumsAreToldWithTheirPlace()
        {
            var simulation = new Simulation(new GameSettings { vehicleBreakdowns = 0 });
            var depot = Find(simulation, ClickKind.Depot).Value;
            var told = new System.Collections.Generic.List<Payment>();
            simulation.Paid = told.Add;
            double money = simulation.Company.Money;
            Assert.IsTrue(simulation.Execute(new BuyRoadVehicleCommand(depot, VehicleKind.Bus)).Ok);
            Assert.AreEqual(1, told.Count);
            Assert.AreEqual(depot, told[0].Tile);
            Assert.AreEqual(simulation.Company.Money - money, told[0].Sum, 0.001);

            Run(simulation, 120f);
            Assert.IsTrue(told.Exists(p => p.Sum > 0 && p.Company == 0 && simulation.StopAt(p.Tile) != null), "The first bus earns.");
        }
    }
}
