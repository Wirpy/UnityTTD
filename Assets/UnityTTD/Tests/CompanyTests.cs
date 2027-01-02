using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class CompanyTests
    {
        private static void Ok(CommandResult result) => Assert.IsTrue(result.Ok, result.Error);

        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        [Test]
        public void FaresAndRunningCostsAreBookedByKindOfVehicle()
        {
            var simulation = new Simulation(new GameSettings(), CargoTests.TestContent());
            Run(simulation, 300f);
            var year = simulation.Company.ThisYear;
            Assert.Greater(year.Fares(TransportGroup.Road), 0);
            Assert.Less(year.Running(TransportGroup.Road), 0);
            Assert.AreEqual(0, year.Fares(TransportGroup.Trains));
            Assert.AreEqual(0, year.Unsplit(FinanceCategory.TransportIncome));
            Assert.AreEqual(0, year.Unsplit(FinanceCategory.RunningCosts));

            var loaded = SaveGame.Read(SaveGame.Write(simulation)).Company.ThisYear;
            Assert.AreEqual(year.Fares(TransportGroup.Road), loaded.Fares(TransportGroup.Road));
        }

        [Test]
        public void TheShipThatHandsPeopleOnIsCreditedWithItsShare()
        {
            var simulation = TransportTests.Rich();
            var (a, b, depot) = TransportTests.Canal(simulation);
            Ok(simulation.BuildDock(a.Tile.Offset(6, 0)));
            var c = simulation.Docks[2];
            foreach (int x in new[] { 6, 7 }) simulation.Map[a.Tile.Offset(x, 2)] = TileType.House;
            // Nobody new turns up where the first ship starts, so that everyone it hands on can arrive.
            foreach (int x in new[] { 0, 1 }) simulation.Map[a.Tile.Offset(x, 2)] = TileType.Grass;

            var feeder = TransportTests.Sail(simulation, depot, null, a.Tile, b.Tile);
            feeder.Orders.All[0].FullLoad = false;
            Ok(simulation.Execute(new SetOrderUnloadCommand(feeder.Id, 1, UnloadChoice.Transfer)));
            Run(simulation, 30f);
            a.Generate(20, 100);
            Run(simulation, 60f);
            // Profit is net of running costs, which both ships' shares of the fares have to cover.
            double Running() => simulation.Company.Years.Sum(y => y.Running(TransportGroup.Ships));
            double credited = feeder.ProfitThisYear + feeder.ProfitLastYear - Running();
            Assert.Greater(credited, 0, "before anything is paid for");
            Assert.AreEqual(0, simulation.Company.ThisYear.Fares(TransportGroup.Ships));

            var onward = TransportTests.Sail(simulation, depot, null, b.Tile, c.Tile);
            onward.Orders.All[0].FullLoad = false;
            Run(simulation, 120f);
            double paid = simulation.Company.Years.Sum(y => y.Fares(TransportGroup.Ships));
            double both = feeder.ProfitThisYear + feeder.ProfitLastYear + onward.ProfitThisYear + onward.ProfitLastYear;
            Assert.Greater(paid, 0);
            Assert.AreEqual(paid + Running(), both, 0.01, "the two shares add up to what the company was paid");
        }

        [Test]
        public void ThePerformanceScoreCountsNineMeasures()
        {
            var simulation = new Simulation(new GameSettings { daySeconds = 1f, vehicleBreakdowns = 0, serviceIntervalDays = 0 }, CargoTests.TestContent());
            Run(simulation, 300f);
            var lines = simulation.Performance(simulation.Company);
            Assert.AreEqual(9, lines.Count);
            Assert.AreEqual(1000, lines.Sum(l => l.MaxPoints));
            Assert.Greater(lines.Single(l => l.Name == "Delivered").Have, 0);
            Assert.AreEqual(1, lines.Single(l => l.Name == "Cargo").Have, "passengers only");
            Assert.AreEqual(simulation.PerformanceScore(simulation.Company), simulation.Company.History.Last().Score, 20);
        }

        [Test]
        public void TheLeagueGoesByTheLastRatingAndGivesItATitle()
        {
            Assert.AreEqual("Engineer", Simulation.PerformanceTitle(0));
            Assert.AreEqual("Traffic Manager", Simulation.PerformanceTitle(128));
            Assert.AreEqual("President", Simulation.PerformanceTitle(959));
            Assert.AreEqual("Tycoon", Simulation.PerformanceTitle(1000));

            var simulation = new Simulation(new GameSettings { daySeconds = 1f }, CargoTests.TestContent());
            Assert.AreEqual(0, Simulation.LastRating(simulation.Company), "before the first quarter");
            Run(simulation, 300f);
            Assert.AreEqual(simulation.Company.History.Last().Score, Simulation.LastRating(simulation.Company));
            CollectionAssert.AreEqual(new[] { simulation.Company }, simulation.PerformanceLeague());
        }

        [Test]
        public void WhatOneShipHandsOnShowsAsTransferCreditsInTheNext()
        {
            var simulation = TransportTests.Rich();
            var (a, b, depot) = TransportTests.Canal(simulation);
            Ok(simulation.BuildDock(a.Tile.Offset(6, 0)));
            var c = simulation.Docks[2];
            foreach (int x in new[] { 6, 7 }) simulation.Map[a.Tile.Offset(x, 2)] = TileType.House;
            foreach (int x in new[] { 0, 1 }) simulation.Map[a.Tile.Offset(x, 2)] = TileType.Grass;
            var feeder = TransportTests.Sail(simulation, depot, null, a.Tile, b.Tile);
            feeder.Orders.All[0].FullLoad = false;
            Ok(simulation.Execute(new SetOrderUnloadCommand(feeder.Id, 1, UnloadChoice.Transfer)));
            Run(simulation, 30f);
            a.Generate(20, 100);
            Run(simulation, 60f);
            var onward = TransportTests.Sail(simulation, depot, null, b.Tile, c.Tile);
            onward.Orders.All[0].FullLoad = false;

            double most = 0;
            TileCoord? source = null;
            for (int i = 0; i < (int)(120f / Simulation.StepSeconds); i++)
            {
                simulation.Step();
                double credits = simulation.TransferCreditsOf(onward);
                if (credits <= most) continue;
                most = credits;
                source = Simulation.SourceOf(onward);
            }
            Assert.Greater(most, 0);
            Assert.AreEqual(a.Tile, source, "where they began, not where they changed ships");
            Assert.AreEqual(simulation.Calendar.Date.Year, simulation.BuiltYearOf(onward));
            Assert.LessOrEqual(simulation.LastServiceOf(onward), simulation.Calendar.Date);
            Assert.GreaterOrEqual(simulation.BestReliabilityOf(onward), onward.ReliabilityPercent);
        }

        [Test]
        public void UpkeepIsOffUntilSwitchedOnAndGrowsWithTheNetwork()
        {
            var simulation = TransportTests.Rich();
            var corner = TransportTests.Open(simulation, 12, 3);
            for (int x = 0; x < 6; x++) Ok(simulation.BuildRoad(corner.Offset(x, 1)));
            double six = simulation.InfrastructureUpkeep(simulation.Company).Road;
            for (int x = 6; x < 12; x++) Ok(simulation.BuildRoad(corner.Offset(x, 1)));
            double twelve = simulation.InfrastructureUpkeep(simulation.Company).Road;
            Assert.Greater(six, 0);
            Assert.Greater(twelve, 2 * six, "a bigger network costs more for each piece");

            Run(simulation, 62f * 2);
            Assert.AreEqual(0, simulation.Company.ThisYear[FinanceCategory.Infrastructure]);
            Ok(simulation.Execute(new SetRuleCommand(GameRule.Upkeep, 1)));
            Run(simulation, 62f * 2);
            Assert.Less(simulation.Company.ThisYear[FinanceCategory.Infrastructure], 0);
        }

        [Test]
        public void NameManagerAndColoursByKindAreKept()
        {
            var simulation = TransportTests.Rich();
            Ok(simulation.Execute(new FoundCompanyCommand("Rivals")));
            Ok(simulation.Execute(new SetCompanyNameCommand("  Northern Lines ")));
            Ok(simulation.Execute(new SetManagerNameCommand("A. Smith")));
            Assert.IsFalse(simulation.Execute(new SetCompanyNameCommand("rivals")).Ok, "taken");
            Assert.IsFalse(simulation.Execute(new SetCompanyNameCommand(" ")).Ok);
            Ok(simulation.Execute(new SetLiveryCommand(VehicleKind.Train, CompanyColour.Pink)));
            Ok(simulation.Execute(new SetLiveryCommand(VehicleKind.Bus, CompanyColour.Red)));
            Ok(simulation.Execute(new SetLiveryCommand(VehicleKind.Bus, null)));

            var company = SaveGame.Read(SaveGame.Write(simulation)).Companies[0];
            Assert.AreEqual("Northern Lines", company.Name);
            Assert.AreEqual("Company 1", company.FoundedAs);
            Assert.AreEqual("A. Smith", company.Manager);
            Assert.AreEqual(CompanyColour.Pink, company.ColourOf(VehicleKind.Train));
            Assert.AreEqual(company.Colour, company.ColourOf(VehicleKind.Bus));
        }
    }
}
