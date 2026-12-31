using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>The company tools with ships, aircraft and trams.</summary>
    public class CraftFleetTests
    {
        private static void Ok(CommandResult result) => Assert.IsTrue(result.Ok, result.Error);

        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        private static (Simulation, Ship, Dock, Dock) Ferry()
        {
            var simulation = TransportTests.Rich();
            var (a, b, depot) = TransportTests.Canal(simulation);
            var ship = TransportTests.Sail(simulation, depot, null, a.Tile, b.Tile);
            return (simulation, ship, a, b);
        }

        [Test]
        public void ShipsAreListedNumberedGroupedAndCloned()
        {
            var (simulation, ship, _, _) = Ferry();
            Assert.Contains(ship, simulation.Vehicles.ToList());
            Assert.AreEqual(1, ship.Number);
            Assert.IsFalse(simulation.Vehicles.Any(v => v != ship && Simulation.IdOf(v) == ship.Id), "ids are unique across vehicles");
            Ok(simulation.Execute(new CreateGroupCommand(VehicleKind.Ship)));
            Ok(simulation.Execute(new SetGroupCommand(ship, simulation.Groups[0].Id)));

            Ok(simulation.Execute(new CloneVehicleCommand(ship, true)));
            var copy = simulation.Ships[1];
            Assert.AreEqual(2, copy.Number);
            Assert.AreEqual(ship.GroupId, copy.GroupId);
            Assert.AreEqual(2, simulation.Sharing(ship).Count());

            // Removing an order through either keeps both in step.
            copy.Orders.SkipTo(1);
            Ok(simulation.Execute(new RemoveCraftOrderCommand(ship.Id, 0)));
            Assert.AreEqual(1, copy.Orders.All.Count);
            Assert.AreEqual(0, copy.Orders.Index);

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(2, loaded.Sharing(loaded.Ships[0]).Count());
            Assert.AreEqual(2, loaded.Ships[1].Number);
            Assert.AreEqual(ship.GroupId, loaded.Ships[1].GroupId);
        }

        [Test]
        public void AShipMakesProfitAndDeliveriesAreCounted()
        {
            var (simulation, ship, a, _) = Ferry();
            ship.Orders.All[0].FullLoad = false;
            Run(simulation, 30f);
            a.Generate(80, 100);
            int before = simulation.Company.QuarterDelivered;
            double money = ship.ProfitThisYear + ship.ProfitLastYear;
            Run(simulation, 90f);
            Assert.Greater(simulation.Company.QuarterDelivered + simulation.Company.History.Sum(q => q.Delivered), before);
            Assert.Greater(ship.ProfitThisYear + ship.ProfitLastYear, money);
        }

        [Test]
        public void AShipIsCalledInReplacedAndCarriesOn()
        {
            var (simulation, ship, _, _) = Ferry();
            var ships = simulation.Settings.ships;
            Run(simulation, 5f);
            var next = ships.First(t => t.name == "Bakewell 300 Hovercraft");
            next.year = simulation.Calendar.Date.Year;
            Ok(simulation.SetReplacement(ship.Type.name, next.name));
            Run(simulation, 62f * 4);
            Assert.AreEqual(next.name, ship.Type.name);
            Assert.IsTrue(ship.Started);
        }

        [Test]
        public void SellingAShipOutOnTheWaterSendsItHomeFirst()
        {
            var (simulation, ship, _, _) = Ferry();
            Run(simulation, 10f);
            Assert.IsFalse(simulation.SellVehicle(ship).Ok);
            Run(simulation, 60f);
            Assert.AreEqual(CraftState.InDepot, ship.State);
            Assert.IsFalse(ship.Started);
            Ok(simulation.SellVehicle(ship));
            Assert.AreEqual(0, simulation.Ships.Count);
        }

        [Test]
        public void AircraftShareOrdersKeepATimetableAndAreReplaced()
        {
            var simulation = TransportTests.Rich(1955);
            var (a, b) = TransportTests.TwoAirports(simulation);
            var plane = TransportTests.Fly(simulation, 0, a.Tile, b.Tile);
            Ok(simulation.Execute(new CloneVehicleCommand(plane, true)));
            var copy = simulation.Aircraft[1];
            Assert.AreEqual(2, copy.Number);
            Ok(simulation.Execute(new StopSharingCommand(copy)));
            Ok(simulation.Execute(new AutofillTimetableCommand(plane, true)));
            Run(simulation, 300f);
            Assert.IsFalse(plane.Orders.Autofilling);
            Assert.IsTrue(plane.Orders.All.All(o => o.TravelDays > 0 && o.WaitDays > 0));

            Ok(simulation.Execute(new AddConditionalOrderCommand(plane)));
            Ok(simulation.Execute(new SetOrderConditionCommand(plane, 2, ConditionVariable.Reliability, Comparator.Equal, 100, 0)));
            Assert.IsFalse(simulation.Execute(new SetOrderDepotCommand(plane.Id, 0, DepotChoice.Stop)).Ok, "not a depot order");

            var planes = simulation.Settings.planes;
            Ok(simulation.SetReplacement(planes[0].name, planes[1].name));
            Run(simulation, 62f * 4);
            Assert.AreEqual(planes[1].name, plane.Type.name);
            Assert.IsTrue(plane.Started);
        }

        [Test]
        public void AShipTransfersItsLoadForAnotherToFinish()
        {
            var simulation = TransportTests.Rich();
            var (a, b, depot) = TransportTests.Canal(simulation);
            var corner = new TileCoord(a.Tile.X, a.Tile.Y);
            Ok(simulation.BuildDock(corner.Offset(6, 0)));
            var c = simulation.Docks[2];

            var feeder = TransportTests.Sail(simulation, depot, null, a.Tile, b.Tile);
            feeder.Orders.All[0].FullLoad = false;
            Ok(simulation.Execute(new SetOrderUnloadCommand(feeder.Id, 1, UnloadChoice.Transfer)));
            Run(simulation, 30f);
            a.Generate(20, 100);
            double before = simulation.Company.ThisYear[FinanceCategory.TransportIncome];
            Run(simulation, 60f);
            Assert.Greater(b.Waiting, 0, "they wait at the transfer dock");
            Assert.AreEqual(before, simulation.Company.ThisYear[FinanceCategory.TransportIncome], "a transfer pays nothing yet");

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(b.Waiting, loaded.Docks[1].Waiting);

            var onward = TransportTests.Sail(simulation, depot, null, b.Tile, c.Tile);
            onward.Orders.All[0].FullLoad = false;
            Run(simulation, 120f);
            Assert.Greater(simulation.Company.ThisYear[FinanceCategory.TransportIncome], before);
        }

        [Test]
        public void TramsCloneShareAndSell()
        {
            var simulation = TransportTests.Rich();
            var corner = TransportTests.Open(simulation, 10, 3);
            for (int x = 0; x < 10; x++) Ok(simulation.BuildTram(corner.Offset(x, 1)));
            Ok(simulation.BuildStop(corner.Offset(1, 1)));
            Ok(simulation.BuildStop(corner.Offset(8, 1)));
            Ok(simulation.BuildTramDepot(corner.Offset(4, 0)));
            Ok(simulation.BuyTram(simulation.StopAt(corner.Offset(1, 1)), simulation.StopAt(corner.Offset(8, 1))));
            var tram = simulation.Trams[0];
            Ok(simulation.CloneVehicle(tram, share: true));
            // Road vehicles are numbered in one series, after the bus the game starts with.
            Assert.AreEqual(2, tram.Number);
            Assert.AreEqual(3, simulation.Trams[1].Number);
            Assert.AreEqual(2, simulation.Sharing(tram).Count());
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(2, loaded.Sharing(loaded.Trams[0]).Count());
            Ok(simulation.SellVehicle(tram));
            Run(simulation, 60f);
            Assert.AreEqual(1, simulation.Trams.Count);
        }
    }
}
