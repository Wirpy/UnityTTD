using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Oil rig helicopters, closed airports, depot refits and the finer points of autoreplace.</summary>
    public class FleetExtrasTests
    {
        private static void Ok(CommandResult result) => Assert.IsTrue(result.Ok, result.Error);

        private static int Planes(Simulation simulation, string name) => System.Array.FindIndex(simulation.Settings.planes, p => p.name == name);

        private static (Simulation, TileCoord) Rig()
        {
            var content = CargoTests.TestContent();
            content.industries = content.industries
                .Concat(new[] { new IndustryType { id = "oil_rig", name = "Oil rig", produces = "coal", unitsPerBatch = 12 } }).ToArray();
            var simulation = new Simulation(new GameSettings { startMoney = 2000000, startYear = 1982, vehicleBreakdowns = 0, mapSize = 96 }, content);
            var rig = CargoTests.Named(simulation, "oil_rig").Tile;
            foreach (var next in simulation.Map.Neighbours(rig)) simulation.Map[next] = TileType.Water;
            simulation.Step();
            return (simulation, rig);
        }

        [Test]
        public void AHelicopterCarriesACrewBetweenARigAndAHeliport()
        {
            var (simulation, rig) = Rig();
            var type = AirportType.Get("helistation");
            var corner = TransportTests.Open(simulation, type.Width, type.Depth);
            Ok(simulation.BuildAirport(corner, type));
            Ok(simulation.BuyAircraft(corner, simulation.Settings.planes[Planes(simulation, "Tricario Helicopter")]));
            var helicopter = simulation.Aircraft[0];
            Ok(simulation.AddAircraftOrder(helicopter, corner.Offset(2, 0)));
            Ok(simulation.Execute(new AddCraftOrderCommand(helicopter.Id, rig)));
            Ok(simulation.StartStopAircraft(helicopter));
            var dock = simulation.RigAt(rig);
            Assert.IsNotNull(dock);
            Assert.AreSame(dock, simulation.LandingPlaceAt(helicopter.Orders.All[1].Tile));

            bool landed = false, crew = false;
            for (int i = 0; i < 20000 && !(crew && helicopter.State == CraftState.Moving); i++)
            {
                simulation.Step();
                bool onRig = helicopter.Phase == FlightPhase.AtGate && System.Math.Abs(helicopter.X - (rig.X + 0.5f)) < 1.5f
                    && System.Math.Abs(helicopter.Y - (rig.Y + 0.5f)) < 1.5f;
                landed |= onRig;
                crew |= landed && helicopter.Load > 0;
                if (i == 6000) SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));
            }
            Assert.IsTrue(landed, "It never landed on the rig.");
            Assert.IsTrue(crew, "Nobody came ashore.");
        }

        [Test]
        public void ARigIsNotWarnedOfAsAnInvalidStop()
        {
            var (simulation, rig) = Rig();
            var type = AirportType.Get("helistation");
            var corner = TransportTests.Open(simulation, type.Width, type.Depth);
            Ok(simulation.BuildAirport(corner, type));
            Ok(simulation.BuyAircraft(corner, simulation.Settings.planes[Planes(simulation, "Tricario Helicopter")]));
            var helicopter = simulation.Aircraft[0];
            Ok(simulation.AddAircraftOrder(helicopter, corner.Offset(2, 0)));
            Ok(simulation.Execute(new AddCraftOrderCommand(helicopter.Id, rig)));
            Ok(simulation.StartStopAircraft(helicopter));

            // Orders are looked over every 20 days.
            for (int i = 0; i < (int)(62f / Simulation.StepSeconds); i++) simulation.Step();
            Assert.IsFalse(simulation.News.Any(item => item.Text.Contains("invalid stop")));
        }

        [Test]
        public void OnlyHelicoptersMayBeSentToARig()
        {
            var (simulation, rig) = Rig();
            var (a, _) = TransportTests.TwoAirports(simulation, "city");
            Ok(simulation.BuyAircraft(a.Corner, simulation.Settings.planes[Planes(simulation, "Bakewell Luckett LB80")]));
            Assert.IsFalse(simulation.AddAircraftOrder(simulation.Aircraft[0], rig).Ok);
        }

        [Test]
        public void AClosedAirportIsCircledUntilItOpens()
        {
            var simulation = TransportTests.Rich(1955);
            var (a, b) = TransportTests.TwoAirports(simulation);
            var plane = TransportTests.Fly(simulation, 0, a.Corner.Offset(1, 1), b.Corner.Offset(1, 1));
            Ok(simulation.Execute(new SetAirportClosedCommand(b.Corner, true)));
            bool held = false;
            for (int i = 0; i < 6000; i++)
            {
                simulation.Step();
                held |= plane.Phase == FlightPhase.Holding;
                Assert.AreNotEqual(FlightPhase.Landing, plane.Phase);
            }
            Assert.IsTrue(held);
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.IsTrue(loaded.Airports[1].Closed);

            Ok(simulation.Execute(new SetAirportClosedCommand(b.Corner, false)));
            bool landed = false;
            for (int i = 0; i < 3000 && !landed; i++)
            {
                simulation.Step();
                landed = plane.Phase == FlightPhase.AtGate;
            }
            Assert.IsTrue(landed);
        }

        [Test]
        public void AClosedAirportIsNotChosenForTheHangar()
        {
            var simulation = TransportTests.Rich(1955);
            var (a, b) = TransportTests.TwoAirports(simulation);
            var plane = TransportTests.Fly(simulation, 0, b.Corner.Offset(1, 1), a.Corner.Offset(1, 1));
            for (int i = 0; i < 100; i++) simulation.Step();
            Ok(simulation.SetAirportClosed(a.Corner, true));
            Ok(simulation.SetAirportClosed(b.Corner, true));
            Assert.IsFalse(simulation.SendAircraftToHangar(plane).Ok);
        }

        [Test]
        public void AnAircraftIsRefittedInItsHangar()
        {
            var simulation = TransportTests.Rich(1955);
            var (a, _) = TransportTests.TwoAirports(simulation);
            Ok(simulation.BuyAircraft(a.Corner, simulation.Settings.planes[0]));
            var plane = simulation.Aircraft[0];
            CollectionAssert.DoesNotContain(simulation.RefitOptions(plane), "");
            Assert.IsFalse(simulation.RefitCraftInDepot(plane, "").Ok, "It carries passengers already.");
            double money = simulation.Company.Money;
            Ok(simulation.Execute(new RefitCraftCommand(plane.Id, "coal")));
            Assert.AreEqual("coal", plane.CargoId);
            Assert.AreEqual(plane.Type.cargo, plane.Capacity);
            Assert.AreEqual(0, plane.MailCapacity);
            Assert.AreEqual(money, simulation.Company.Money);
            Ok(simulation.Execute(new RefitCraftCommand(plane.Id, "")));
            Assert.IsNull(plane.CargoId);

            Ok(simulation.AddAircraftOrder(plane, simulation.Airports[1].Corner.Offset(1, 1)));
            Ok(simulation.StartStopAircraft(plane));
            for (int i = 0; i < 200; i++) simulation.Step();
            Assert.IsFalse(simulation.RefitCraftInDepot(plane, "coal").Ok, "It is out.");
        }

        private static Simulation Railway(out Train train)
        {
            var simulation = new Simulation(new GameSettings { startMoney = 2000000, startYear = 1960, vehicleBreakdowns = 0 }, CargoTests.TestContent());
            var line = TrainTests.Line(simulation, 14);
            Ok(simulation.BuyTrain(line[0].Offset(-1, 0), simulation.Settings.engines[0], new[] { "coal", "coal", "coal" }));
            train = simulation.Trains[0];
            Ok(simulation.AddOrder(train, line[13]));
            Ok(simulation.AddOrder(train, line[0]));
            return simulation;
        }

        private static EngineType DoubleHeaded(Simulation simulation) =>
            simulation.Settings.engines.First(e => e.dualHeaded && e.railType == RailType.Rail && simulation.CanBuy(e));

        private static void ReplaceAndRun(Simulation simulation, Train train, EngineType to)
        {
            Ok(simulation.SetReplacement(train.Engine.name, to.name, train.GroupId));
            Ok(simulation.StartStopTrain(train));
            for (int i = 0; i < 20000 && train.Engine != to; i++) simulation.Step();
        }

        [Test]
        public void ALongerEngineAddsToTheTrainUnlessItsLengthIsKept()
        {
            var simulation = Railway(out var train);
            var to = DoubleHeaded(simulation);
            ReplaceAndRun(simulation, train, to);
            Assert.AreEqual(to, train.Engine);
            Assert.AreEqual(3, train.Carriages);
        }

        [Test]
        public void WagonsAreDroppedToKeepTheLength()
        {
            var simulation = Railway(out var train);
            Ok(simulation.Execute(new SetRuleCommand(GameRule.ReplaceKeepLength, 1)));
            float before = train.Length;
            var to = DoubleHeaded(simulation);
            ReplaceAndRun(simulation, train, to);
            Assert.AreEqual(to, train.Engine);
            Assert.AreEqual(2, train.Carriages);
            Assert.LessOrEqual(train.Length, before);
        }

        [Test]
        public void GroupsNestAndAProtectedOneKeepsItsEngines()
        {
            var simulation = Railway(out var train);
            Ok(simulation.Execute(new CreateGroupCommand(VehicleKind.Train, "Outer")));
            Ok(simulation.Execute(new CreateGroupCommand(VehicleKind.Train, "Inner", 1)));
            Ok(simulation.Execute(new SetGroupCommand(train, 2)));
            Assert.IsTrue(simulation.InGroup(train, 1));
            Assert.IsFalse(simulation.Execute(new SetGroupParentCommand(1, 2)).Ok, "A loop.");

            var to = DoubleHeaded(simulation);
            Ok(simulation.SetReplacement(train.Engine.name, to.name, 1));
            Ok(simulation.Execute(new SetGroupFlagCommand(2, GroupFlag.Protected, true)));
            var old = train.Engine;
            Ok(simulation.StartStopTrain(train));
            for (int i = 0; i < 3000; i++) simulation.Step();
            Assert.IsNull(train.HeadingToDepot);
            Assert.AreEqual(old, train.Engine);

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(1, loaded.Group(2).ParentId);
            Assert.IsTrue(loaded.Group(2).Protected);

            Ok(simulation.Execute(new SetGroupFlagCommand(2, GroupFlag.Protected, false)));
            for (int i = 0; i < 20000 && train.Engine != to; i++) simulation.Step();
            Assert.AreEqual(to, train.Engine, "The group around it has a rule.");

            Ok(simulation.Execute(new DeleteGroupCommand(1)));
            Assert.AreEqual(0, simulation.Groups.Count);
            Assert.AreEqual(0, train.GroupId);
        }

        [Test]
        public void EachCompanyChoosesWhenItsVehiclesAreRenewed()
        {
            var simulation = TransportTests.Rich();
            Ok(simulation.Execute(new FoundCompanyCommand("Rival")));
            var command = new SetRuleCommand(GameRule.RenewMonthsBefore, -40) { Company = 1 };
            Ok(simulation.Execute(command));
            Assert.AreEqual(-12, simulation.Companies[1].RenewMonthsBefore);
            Assert.AreEqual(6, simulation.Companies[0].RenewMonthsBefore);
            Ok(simulation.Execute(new SetRuleCommand(GameRule.RenewMoney, 50000)));
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(-12, loaded.Companies[1].RenewMonthsBefore);
            Assert.AreEqual(50000, loaded.Companies[0].RenewMoney);
        }
    }
}
