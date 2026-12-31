using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class ManagementTests
    {
        private static Simulation Rich(System.Action<GameSettings> change = null)
        {
            var settings = new GameSettings { startMoney = 50000000, vehicleBreakdowns = 0 };
            change?.Invoke(settings);
            return new Simulation(settings, CargoTests.TestContent());
        }

        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        private const float Month = 62f;

        [Test]
        public void ACloneHasTheSameOrdersEngineAndGroup()
        {
            var simulation = Rich();
            var line = TrainTests.Line(simulation, 14);
            var train = TrainTests.Start(simulation, line[0].Offset(-1, 0), line[13], line[0]);
            train.Orders.All[0].FullLoad = true;
            Assert.IsTrue(simulation.CreateGroup(VehicleKind.Train, "Coast line").Ok);
            Assert.IsTrue(simulation.SetGroup(train, 1).Ok);

            Assert.IsTrue(simulation.CloneVehicle(train).Ok);
            var copy = simulation.Trains[1];
            Assert.AreEqual(2, copy.Number);
            Assert.AreEqual(1, copy.GroupId);
            Assert.AreSame(train.Engine, copy.Engine);
            Assert.AreEqual(train.Carriages, copy.Carriages);
            CollectionAssert.AreEqual(train.Orders.All.Select(o => o.Tile), copy.Orders.All.Select(o => o.Tile));
            Assert.IsTrue(copy.Orders.All[0].FullLoad);

            var bus = simulation.Buses[0];
            Assert.IsTrue(simulation.CloneVehicle(bus).Ok);
            Assert.AreEqual(2, simulation.Buses[1].Number);
            Assert.AreEqual(bus.Orders.All[0].Tile, simulation.Buses[1].Orders.All[0].Tile);
        }

        [Test]
        public void RoadVehiclesShareGroupsAndGroupsCanBeDeleted()
        {
            var simulation = Rich();
            // Buses, trucks and trams are all road vehicles and share their groups; trains do not.
            Assert.IsTrue(simulation.CreateGroup(VehicleKind.Truck).Ok);
            Assert.IsTrue(simulation.SetGroup(simulation.Buses[0], 1).Ok);
            Assert.IsTrue(simulation.CreateGroup(VehicleKind.Tram, "Inside", 1).Ok);
            Assert.IsTrue(simulation.SetGroupParent(2, 0).Ok);
            Assert.IsTrue(simulation.DeleteGroup(2).Ok);
            Assert.IsTrue(simulation.CreateGroup(VehicleKind.Train).Ok);
            Assert.IsFalse(simulation.SetGroup(simulation.Buses[0], 2).Ok);
            Assert.IsTrue(simulation.DeleteGroup(2).Ok);
            Assert.IsTrue(simulation.CreateGroup(VehicleKind.Bus).Ok);
            Assert.IsTrue(simulation.SetGroup(simulation.Buses[0], 2).Ok);
            Assert.IsTrue(simulation.RenameGroup(2, " Town service ").Ok);
            Assert.AreEqual("Town service", simulation.Group(2).Name);
            Assert.IsTrue(simulation.DeleteGroup(2).Ok);
            Assert.AreEqual(0, simulation.Buses[0].GroupId);
        }

        [Test]
        public void ARunningTrainIsCalledInReplacedAndCarriesOn()
        {
            var simulation = Rich();
            var line = TrainTests.Line(simulation, 14);
            var train = TrainTests.Start(simulation, line[0].Offset(-1, 0), line[13], line[0]);
            var engines = simulation.Settings.engines;
            Run(simulation, 5f);
            var replaced = simulation.SetReplacement(train.Engine.name, engines[1].name);
            Assert.IsTrue(replaced.Ok, replaced.Error);

            Run(simulation, Month * 4);
            Assert.AreEqual(engines[1].name, train.Engine.name);
            Assert.IsTrue(train.Started);
            Assert.AreNotEqual(TrainState.InDepot, train.State);
        }

        [Test]
        public void AGroupsRuleAppliesOnlyToItsTrains()
        {
            var simulation = Rich();
            var line = TrainTests.Line(simulation, 14);
            var depot = line[0].Offset(-1, 0);
            var engines = simulation.Settings.engines;
            Assert.IsTrue(simulation.BuyTrain(depot, engines[0], 2).Ok);
            Assert.IsTrue(simulation.BuyTrain(depot, engines[0], 2).Ok);
            simulation.CreateGroup(VehicleKind.Train);
            simulation.SetGroup(simulation.Trains[1], 1);
            Assert.IsTrue(simulation.SetReplacement(engines[0].name, engines[1].name, 1).Ok);
            foreach (var train in simulation.Trains)
            {
                simulation.AddOrder(train, line[13]);
                simulation.AddOrder(train, line[0]);
            }
            // Replacement happens as it leaves the depot.
            simulation.StartStopTrain(simulation.Trains[0]);
            Run(simulation, 1f);
            simulation.StartStopTrain(simulation.Trains[1]);
            Run(simulation, 30f);
            Assert.AreEqual(engines[0].name, simulation.Trains[0].Engine.name);
            Assert.AreEqual(engines[1].name, simulation.Trains[1].Engine.name);
        }

        /// <summary>What has been spent on vehicles, as a negative number.</summary>
        private static double Vehicles(Simulation simulation) => simulation.Company.Years.Sum(y => y[FinanceCategory.Vehicles]);

        [Test]
        public void ATruckIsRefittedWhenItCallsAtADepot()
        {
            var content = CargoTests.TestContent();
            content.cargo = content.cargo.Append(new CargoType { id = "wood", name = "Wood", basePayment = 5000, fastPeriods = 15 }).ToArray();
            content.industries[2].accepts = new[] { "coal", "wood" };
            content.industries = content.industries.Append(
                new IndustryType { id = "forest", name = "Forest", produces = "wood", unitsPerBatch = 10 }).ToArray();
            var simulation = new Simulation(new GameSettings { startMoney = 1000000, vehicleBreakdowns = 0 }, content);
            var (from, to) = CargoTests.Connect(simulation, CargoTests.Named(simulation, "mine"), CargoTests.Named(simulation, "factory"));
            Assert.IsTrue(simulation.BuyTruck(from, to).Ok);
            var truck = simulation.Trucks[0];
            // Any cargo will do, even one its stops cannot handle yet, but not what it carries already.
            CollectionAssert.DoesNotContain(simulation.RefitOptions(truck), "coal");
            Assert.IsFalse(simulation.RefitTruck(truck, "coal").Ok);
            Assert.IsFalse(simulation.RefitTruck(truck, "gravel").Ok);

            // A second industry within the first stop's reach gives the truck something else to carry.
            simulation.Cargo.Add(content.industries[3], from.Tile.Offset(2, 2), new[] { new TileCoord(0, 0) });
            Assert.AreEqual("wood", simulation.RefitOptions(truck)[0]);
            Assert.IsTrue(simulation.RefitTruck(truck, "wood").Ok);
            Assert.AreEqual("coal", truck.CargoId);
            double spent = Vehicles(simulation);
            Run(simulation, 120f);
            Assert.AreEqual("wood", truck.CargoId);
            Assert.AreEqual(simulation.TruckRefitPrice, spent - Vehicles(simulation), 0.01);

            // Without the money it is refused, and one already on its way keeps its cargo.
            Assert.IsTrue(simulation.RefitTruck(truck, "coal").Ok);
            simulation.Company.Spend(simulation.Company.Money + 100000, FinanceCategory.Other);
            Run(simulation, 120f);
            Assert.AreEqual("wood", truck.CargoId);
            Assert.IsNull(truck.RefitTo);
            Assert.IsTrue(simulation.News.Any(n => n.Text.Contains("could not be refitted")));
            Assert.IsFalse(simulation.RefitTruck(truck, "coal").Ok);
        }

        [Test]
        public void DeliveriesShowInTheGraphsNewsAndProfit()
        {
            var simulation = Rich();
            Run(simulation, 400f);
            Assert.IsNotEmpty(simulation.History);
            Assert.Greater(simulation.History.Sum(q => q.Delivered), 0);
            Assert.Greater(simulation.History.Sum(q => q.Income), 0);
            Assert.IsTrue(simulation.News.Any(n => n.Kind == NewsKind.Station));
            Assert.AreNotEqual(0, simulation.Buses[0].ProfitThisYear + simulation.Buses[0].ProfitLastYear);
            Assert.AreEqual(1, simulation.History[0].Quarter);
            Assert.AreEqual(1950, simulation.History[0].Year);
        }

        [Test]
        public void SubsidiesAreOfferedWonAndPayMore()
        {
            var simulation = Rich();
            Subsidy offer = null;
            for (int month = 0; month < 120 && offer == null; month++)
            {
                Run(simulation, Month);
                offer = simulation.Subsidies.FirstOrDefault(s => s.Cargo == "passengers");
            }
            Assert.IsNotNull(offer, "No passenger subsidy in ten years.");
            // The starting bus runs both ways between the only two towns, so it wins it.
            Run(simulation, Month * 3);
            Assert.IsTrue(offer.Awarded);
            Assert.IsTrue(simulation.News.Any(n => n.Text.Contains("has won the subsidy")));
        }

        [Test]
        public void TownActionsCostMoneyAndDoSomething()
        {
            var simulation = Rich();
            var town = simulation.Towns[0];
            Run(simulation, 100f);
            var station = simulation.Stations.First(s => s.Town == town);
            double money = simulation.Company.Money;
            int rating = station.Rating;
            Assert.IsTrue(simulation.DoTownAction(town, TownAction.LargeAdvert).Ok);
            Assert.AreEqual(money - Simulation.CostOf(TownAction.LargeAdvert), simulation.Company.Money, 0.01);
            Assert.AreEqual(System.Math.Min(255, rating + 0xA0), station.Rating);

            Assert.IsTrue(simulation.DoTownAction(town, TownAction.Statue).Ok);
            Assert.IsTrue(town.HasStatue(0));
            Assert.IsFalse(simulation.DoTownAction(town, TownAction.Statue).Ok);

            int houses = town.Houses;
            Assert.IsTrue(simulation.DoTownAction(town, TownAction.NewBuildings).Ok);
            Run(simulation, Month * 2);
            Assert.Greater(town.Houses, houses);
        }

        [Test]
        public void ABribeEitherHelpsOrGetsTheCompanyShunned()
        {
            var simulation = Rich();
            var town = simulation.Towns[0];
            bool shunned = false, helped = false;
            for (int i = 0; i < 60 && !shunned; i++)
            {
                int before = town.Rating;
                var result = simulation.DoTownAction(town, TownAction.Bribe);
                if (result.Ok) helped |= town.Rating >= before;
                else shunned = true;
            }
            Assert.IsTrue(helped);
            Assert.IsTrue(shunned);
            Assert.LessOrEqual(town.Rating, -50);
            Assert.IsFalse(simulation.DoTownAction(town, TownAction.SmallAdvert).Ok);
        }

        [Test]
        public void ATownCanBeFoundedAwayFromTheOthers()
        {
            var simulation = Rich(s => { s.mapSize = 64; s.foundingTowns = true; });
            Assert.IsFalse(simulation.FoundTown(simulation.Towns[0].Centre.Offset(5, 5)).Ok);
            var founded = false;
            for (int y = 6; y < 58 && !founded; y++)
            {
                for (int x = 6; x < 58 && !founded; x++) founded = simulation.FoundTown(new TileCoord(x, y)).Ok;
            }
            Assert.IsTrue(founded);
            Assert.AreEqual(3, simulation.Towns.Count);
            Assert.Greater(simulation.Towns[2].Houses, 3);
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(3, loaded.Towns.Count);
        }

        [Test]
        public void IndustriesAreBuiltOrProspectedForAPrice()
        {
            var simulation = Rich(s => s.mapSize = 64);
            var types = simulation.Cargo.Content.industries;
            int count = simulation.Cargo.Industries.Count;
            double money = simulation.Company.Money;
            Assert.IsTrue(Simulation.IsProspected(types[0]));
            simulation.Settings.prospecting = true;
            Assert.IsTrue(simulation.FundIndustry(types[0]).Ok);
            Assert.AreEqual(count + 1, simulation.Cargo.Industries.Count);
            Assert.AreEqual(money - Simulation.FundingCost(types[0]), simulation.Company.Money, 0.01);

            Assert.IsFalse(simulation.FundIndustry(types[1], simulation.Towns[0].Centre).Ok);
            var built = false;
            for (int y = 2; y < 60 && !built; y++)
            {
                for (int x = 2; x < 60 && !built; x++) built = simulation.FundIndustry(types[1], new TileCoord(x, y)).Ok;
            }
            Assert.IsTrue(built);
        }

        [Test]
        public void AutosavesTakeTurns()
        {
            var autosave = new Autosave();
            Assert.IsFalse(autosave.Due(59f, 1));
            Assert.IsTrue(autosave.Due(2f, 1));
            Assert.IsFalse(autosave.Due(1000f, 0));
            var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "uttd-auto-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var slots = new SaveSlots(folder);
                var simulation = new Simulation(new GameSettings());
                var written = new List<string>();
                for (int i = 0; i < 4; i++)
                {
                    written.Add(Autosave.NextName(slots));
                    slots.Save(written[i], simulation);
                    System.Threading.Thread.Sleep(20);
                }
                CollectionAssert.AreEqual(new[] { "Autosave 1", "Autosave 2", "Autosave 3", "Autosave 1" }, written);
            }
            finally
            {
                if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            }
        }

        [Test]
        public void EverythingNewSurvivesALoadAndCarriesOnTheSame()
        {
            var simulation = Rich(s => s.autorenew = true);
            var line = TrainTests.Line(simulation, 14);
            var train = TrainTests.Start(simulation, line[0].Offset(-1, 0), line[13], line[0]);
            simulation.CreateGroup(VehicleKind.Train);
            simulation.SetGroup(train, 1);
            simulation.SetReplacement(train.Engine.name, simulation.Settings.engines[1].name, 1);
            simulation.DoTownAction(simulation.Towns[1], TownAction.Statue);
            simulation.DoTownAction(simulation.Towns[1], TownAction.NewBuildings);
            Run(simulation, Month * 30);
            Assert.IsNotEmpty(simulation.History);

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Run(simulation, Month * 24);
            Run(loaded, Month * 24);
            Assert.AreEqual(simulation.Company.Money, loaded.Company.Money, 0.001);
            Assert.AreEqual(simulation.News.Select(n => n.Text), loaded.News.Select(n => n.Text));
            Assert.AreEqual(simulation.Subsidies.Count, loaded.Subsidies.Count);
            Assert.AreEqual(simulation.Towns[1].Houses, loaded.Towns[1].Houses);
        }

        [Test]
        public void ManagementCommandsTravelAsTextAndRespectOwnership()
        {
            var simulation = Rich(s => s.autorenew = false);
            Assert.IsTrue(simulation.Execute(new FoundCompanyCommand("Rival")).Ok);
            CommandResult As(int company, Command command)
            {
                command.Company = company;
                return simulation.Execute(Command.Read(command.Write()));
            }

            var bus = simulation.Buses[0];
            Assert.IsFalse(As(1, new SellVehicleCommand(bus)).Ok, "A rival sold the bus.");
            Assert.IsTrue(As(0, new CreateGroupCommand(VehicleKind.Bus, "Mine")).Ok);
            Assert.IsFalse(As(1, new DeleteGroupCommand(1)).Ok);
            Assert.IsTrue(As(0, new SetGroupCommand(bus, 1)).Ok);
            Assert.IsTrue(As(0, new CloneVehicleCommand(bus)).Ok);
            Assert.IsFalse(As(1, new SetRuleCommand(GameRule.TownGrowth, 0)).Ok);
            Assert.IsTrue(As(1, new SetRuleCommand(GameRule.Autorenew, 1)).Ok);
            Assert.IsTrue(simulation.Companies[1].Autorenew);
            Assert.IsFalse(simulation.Companies[0].Autorenew);
            Assert.IsTrue(As(1, new TownActionCommand(0, TownAction.Statue)).Ok);
            Assert.IsTrue(simulation.Towns[0].HasStatue(1));
            Assert.IsFalse(simulation.Towns[0].HasStatue(0));
            Assert.IsFalse(As(0, new TownActionCommand(99, TownAction.Statue)).Ok);
            Assert.IsFalse(As(0, new FundIndustryCommand("nothing")).Ok);
        }
    }
}
