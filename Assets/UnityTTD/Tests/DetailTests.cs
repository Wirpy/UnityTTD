using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>The figures of the town, station and industry windows, names, house years and sharing.</summary>
    public class DetailTests
    {
        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        [Test]
        public void AStopSaysWhatItAccepts()
        {
            var game = new Simulation(new GameSettings());
            Assert.IsTrue(game.AcceptedAt(game.Stops[0].Tile).Passengers);
        }

        [Test]
        public void ATownCountsItsPassengersByMonth()
        {
            var game = new Simulation(new GameSettings());
            Run(game, 200f);
            var town = game.Towns[0];
            Assert.Greater(town.Figures.Months, 1);
            Assert.Greater(town.Figures.Last(Town.PassengersMade), 0);
            Assert.Greater(town.Figures.Last(Town.PassengersCarried), 0);
            Assert.LessOrEqual(town.Figures.Last(Town.PassengersCarried), town.Figures.Last(Town.PassengersMade));
        }

        [Test]
        public void AnIndustryAndItsStationCountWhatWasCarried()
        {
            var game = SaveTests.Busy();
            Run(game, 400f);
            var mine = CargoTests.Named(game, "mine");
            Assert.Greater(mine.Figures.Months, 3);
            Assert.Greater(Enumerable.Range(0, mine.Figures.Months).Sum(m => mine.Figures.At(m, Industry.Made)), 0);
            Assert.Greater(Enumerable.Range(0, mine.Figures.Months).Sum(m => mine.Figures.At(m, Industry.Carried)), 0);
            Assert.IsTrue(game.TruckStops.Any(s => s.Cargo.HistoryOf("coal") is MonthLog log
                && Enumerable.Range(0, log.Months).Sum(m => log.At(m, 1)) > 0));
        }

        [Test]
        public void TheFlowMapShowsWhatWasReallyCarried()
        {
            var game = new Simulation(new GameSettings());
            Assert.AreEqual(0, game.Flows(0).Single().Carried);
            Run(game, 200f);
            var flow = game.Flows(0).Single();
            Assert.Greater(flow.Carried, 0);
            Assert.GreaterOrEqual(flow.Room, flow.Carried);

            var loaded = SaveGame.Read(SaveGame.Write(game)).Flows(0).Single();
            Assert.AreEqual(flow.Carried, loaded.Carried);
            Assert.AreEqual(flow.Room, loaded.Room);
        }

        [Test]
        public void TownsAndDepotsCanBeRenamed()
        {
            var game = new Simulation(new GameSettings());
            Assert.IsTrue(game.Execute(new RenameTownCommand(0, " Newtown ")).Ok);
            Assert.AreEqual("Newtown", game.Towns[0].Name);
            Assert.IsFalse(game.Execute(new RenameTownCommand(1, "Newtown")).Ok);
            Assert.IsFalse(game.Execute(new RenameTownCommand(1, "  ")).Ok);

            var depot = game.RoadDepots.First();
            Assert.IsTrue(game.Execute(new RenamePlaceCommand(depot, "Main garage")).Ok);
            Assert.AreEqual("Main garage", game.PlaceNameAt(depot));

            var loaded = SaveGame.Read(SaveGame.Write(game));
            Assert.AreEqual("Newtown", loaded.Towns[0].Name);
            Assert.AreEqual("Main garage", loaded.PlaceNameAt(depot));

            Assert.IsTrue(game.Execute(new RenamePlaceCommand(depot, "")).Ok);
            StringAssert.EndsWith("road depot", game.PlaceNameAt(depot));
        }

        [Test]
        public void EveryNameLanguageNamesManyTownsApart()
        {
            foreach (var language in TownNames.Languages)
            {
                var towns = new List<Town>();
                var random = new System.Random(1);
                for (int i = 0; i < 1500; i++) towns.Add(new Town(TownNames.Pick(towns, random.Next, language), new TileCoord(i, 0)));
                Assert.AreEqual(towns.Count, towns.Select(t => t.Name).Distinct().Count(), language);
                Assert.IsFalse(towns.Any(t => t.Name.StartsWith("Town ")), language);
            }
        }

        [Test]
        public void TheLanguageNamesTheTownsAndLeavesTheMapAlone()
        {
            var english = new Simulation(new GameSettings());
            var swedish = new Simulation(new GameSettings { townNames = "swedish" });
            Assert.AreEqual("Westby", english.Towns[0].Name);
            Assert.AreNotEqual("Westby", swedish.Towns[0].Name);
            Assert.AreEqual(english.Towns[0].Centre, swedish.Towns[0].Centre);
        }

        [Test]
        public void HousesAreOfTheirTime()
        {
            foreach (int year in new[] { 1920, 1950, 2000 })
            {
                var game = new Simulation(new GameSettings { startYear = year });
                var houses = game.Map.HouseTiles.ToList();
                Assert.IsNotEmpty(houses);
                foreach (var tile in houses)
                {
                    Assert.AreEqual(year, game.Map.HouseYear(tile));
                    Assert.IsTrue(game.HouseOn(tile).BuiltIn(year), $"{game.HouseOn(tile).Model} in {year}");
                }
                var loaded = SaveGame.Read(SaveGame.Write(game));
                foreach (var tile in houses) Assert.AreEqual(game.HouseOn(tile).Model, loaded.HouseOn(tile).Model);
            }
        }

        [Test]
        public void SharingCanBeSetForEachCargo()
        {
            var game = new Simulation(new GameSettings { cargoDestinations = true });
            Assert.AreEqual(Distribution.Asymmetric, game.SharingOf("valuables"));
            Assert.IsTrue(game.Execute(new SetRuleCommand(GameRule.CargoSharing, (int)Distribution.Manual)).Ok);
            Assert.AreEqual(Distribution.Manual, game.SharingOf("coal"));
            Assert.AreEqual(Distribution.Asymmetric, game.SharingOf("valuables"));
            Assert.IsTrue(game.Execute(new SetRuleCommand(GameRule.MailSharing, (int)Distribution.Symmetric)).Ok);
            Assert.AreEqual(Distribution.Symmetric, game.SharingOf("mail"));
            Assert.AreEqual(Distribution.Manual, game.SharingOf(Delivery.Passengers));
        }

        [Test]
        public void ATownAndAPlaceSayWhatTheyAccept()
        {
            var game = new Simulation(new GameSettings());
            var stop = game.Stops[0].Tile;
            Assert.IsTrue(game.AcceptedInTown(game.Towns[0]).Passengers);
            var low = stop.Offset(-3, -3);
            var high = stop.Offset(3, 3);
            Assert.IsTrue(game.AcceptedBetween(low, high).Passengers);
            // The plain content has no mail to carry; people are supplied wherever there are houses.
            Assert.IsTrue(game.SuppliedBetween(low, high).Passengers);
        }
    }
}
