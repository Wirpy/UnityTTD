using System;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Economy types, the rules added with them, and what the sandbox can do.</summary>
    public class GameRuleTests
    {
        private static Simulation Game(GameSettings settings = null) =>
            new Simulation(settings ?? new GameSettings(), CargoTests.TestContent());

        private static void Run(Simulation game, float seconds)
        {
            for (int i = 0; i < seconds / Simulation.StepSeconds; i++) game.Step();
        }

        private static void Do(Simulation game, Command command)
        {
            var result = game.Execute(command);
            Assert.IsTrue(result.Ok, result.Error);
        }

        private static IndustryType Mine() => new IndustryType { id = "mine", name = "Mine", produces = "coal", unitsPerBatch = 8 };

        [Test]
        public void TheOriginalEconomyHalvesDownToAQuarterThenCloses()
        {
            var type = Mine();
            type.declines = true;
            var mine = new Industry(type, new TileCoord(0, 0), new[] { new TileCoord(0, 0) });
            var random = new Random(1);

            Assert.IsTrue(mine.ChangeAsOriginal(random));
            Assert.AreEqual(4, mine.Rate);
            Assert.IsTrue(mine.ChangeAsOriginal(random));
            Assert.AreEqual(2, mine.Rate);
            Assert.IsFalse(mine.ChangeAsOriginal(random), "At the bottom it closes.");
        }

        [Test]
        public void TheOriginalEconomyRaisesOutputToEightTimesAtMost()
        {
            var mine = new Industry(Mine(), new TileCoord(0, 0), new[] { new TileCoord(0, 0) });
            var random = new Random(1);
            int highest = 0;
            for (int i = 0; i < 2000; i++)
            {
                if (!mine.ChangeAsOriginal(random)) mine.SetRate(8);
                highest = Math.Max(highest, mine.Rate);
            }
            Assert.AreEqual(64, highest);
        }

        [Test]
        public void AFrozenEconomyNeverChangesAnIndustry()
        {
            var game = Game(new GameSettings { economyType = CargoNetwork.FrozenEconomy, daySeconds = 0.1f });
            var before = game.Cargo.Industries.Select(i => i.Rate).ToArray();
            Run(game, 0.1f * 365 * 6);
            CollectionAssert.AreEqual(before, game.Cargo.Industries.Select(i => i.Rate).ToArray());
        }

        [Test]
        public void TheOriginalEconomyStartsEveryIndustryAtItsUsualRate()
        {
            var game = Game(new GameSettings { economyType = CargoNetwork.OriginalEconomy });
            foreach (var industry in game.Cargo.Industries) Assert.AreEqual(industry.Type.unitsPerBatch, industry.Rate);
        }

        [Test]
        public void TheDateCanStandStillWhileTheEconomyGoesOn()
        {
            var game = Game(new GameSettings { timeInMinutes = true, minutesPerYear = 0, daySeconds = 0.1f });
            Run(game, 0.1f * 400);
            Assert.AreEqual(new DateTime(1950, 1, 1), game.Calendar.Date);
            Assert.AreEqual(1951, game.Calendar.EconomyDate.Year);
            Assert.AreEqual("Period 2", game.YearLabel(game.Company.ThisYear.Year));
        }

        [Test]
        public void ASlowerCalendarFallsBehindTheEconomyAndSurvivesALoad()
        {
            var game = Game(new GameSettings { timeInMinutes = true, minutesPerYear = 24 });
            Run(game, 24 * 60f);
            var passed = game.Calendar.Date - new DateTime(1950, 1, 1);
            Assert.AreEqual(365, passed.TotalDays, 2);
            Assert.AreEqual(720, (game.Calendar.EconomyDate - new DateTime(1950, 1, 1)).TotalDays, 2);

            var loaded = SaveGame.Read(SaveGame.Write(game));
            SaveTests.AssertSame(game, loaded);
        }

        [Test]
        public void TwelveMinutesAYearIsTheSameAsDays()
        {
            var game = Game(new GameSettings { timeInMinutes = true });
            Run(game, 100f);
            Assert.AreEqual(game.Calendar.EconomyDate, game.Calendar.Date);
            Assert.AreEqual("2 min 30 s", game.Duration(75));
        }

        [Test]
        public void TheSandboxCanJumpToAnotherYear()
        {
            var game = Game(new GameSettings { rivals = 1 });
            Run(game, 10f);
            Do(game, new SandboxSetYearCommand(1990));
            Assert.AreEqual(1990, game.Calendar.Date.Year);
            Assert.AreEqual(1990, game.Calendar.EconomyDate.Year);
            Assert.IsTrue(game.Settings.sandbox);
            Run(game, 100f);
            Assert.IsFalse(game.Execute(new SandboxSetYearCommand(3000)).Ok);
        }

        [Test]
        public void VehicleLimitsStopPurchases()
        {
            var game = Game();
            Do(game, new SetRuleCommand(GameRule.MaxRoadVehicles, game.Buses.Count));
            var result = game.BuyBus(game.Stops[0], game.Stops[1]);
            Assert.IsFalse(result.Ok);
            StringAssert.Contains("road vehicles", result.Error);
            Do(game, new SetRuleCommand(GameRule.MaxRoadVehicles, game.Buses.Count + 1));
            Assert.IsTrue(game.BuyBus(game.Stops[0], game.Stops[1]).Ok);
        }

        [Test]
        public void CargoThatAgesMoreSlowlyPaysMore()
        {
            double usual = CargoPayment.Income(5000, 50, 100, 60, 5, 10);
            Assert.Greater(CargoPayment.Income(5000, 50, 100, 60, 5, 10, 50), usual);
            Assert.AreEqual(CargoPayment.Income(5000, 50, 100, 0, 5, 10), CargoPayment.Income(5000, 50, 100, 60, 5, 10, 0));
        }

        [Test]
        public void TheSandboxCanRemoveAnIndustryAndSetWhatOneMakes()
        {
            var game = Game();
            var mine = CargoTests.Named(game, "mine");
            Assert.IsFalse(game.Execute(new ClearTileCommand(mine.Tile)).Ok);
            Assert.IsFalse(game.Execute(new SandboxSetProductionCommand(mine.Tile, 100)).Ok);

            Do(game, new SetRuleCommand(GameRule.SetProduction, 1));
            Do(game, new SandboxSetProductionCommand(mine.Tile, 100));
            Assert.AreEqual(100, mine.Rate);

            Do(game, new SetRuleCommand(GameRule.MagicBulldozer, 1));
            Do(game, new ClearTileCommand(mine.Tile));
            Assert.IsNull(game.Cargo.At(mine.Tile));
            Assert.AreEqual(TileType.Grass, game.Map[mine.Tile]);
        }

        [Test]
        public void OnlyTheFirstCompanyUsesTheSandboxAndScriptsCannot()
        {
            var game = Game();
            Do(game, new FoundCompanyCommand("Other"));
            Assert.IsFalse(game.Execute(new SandboxSetYearCommand(1990) { Company = 1 }).Ok);
            Do(game, new SandboxSwitchCompanyCommand(1));
            Assert.IsTrue(game.Settings.sandbox);
        }

        [Test]
        public void ATurnedHeightmapTurnsTheLand()
        {
            // Land in the west half of the picture only.
            var picture = new Heightmap(2, 2, new byte[] { 40, 0, 40, 0 });
            var settings = new GameSettings { mapSize = 64, hillHeight = 2, heightmapTurn = 1 };
            var game = new Simulation(settings, CargoTests.TestContent(), picture);
            // A quarter turn to the right puts the west in the north.
            Assert.Greater(game.Map.CornerHeight(32, 56), 0);
            Assert.AreEqual(0, game.Map.CornerHeight(32, 8));
        }

        [Test]
        public void TheNewGameChoicesReachTheSettings()
        {
            var choices = NewGameChoices.From(new GameSettings { rivers = 3 });
            Assert.AreEqual("Medium", NewGameChoices.RiverNames[choices.Rivers]);
            choices.Economy = Array.IndexOf(NewGameChoices.EconomyNames, "Frozen");
            choices.TimeInMinutes = true;
            choices.YearLength = 0;
            var settings = new GameSettings();
            choices.Apply(settings, CargoTests.TestContent());
            Assert.AreEqual(3, settings.rivers);
            Assert.AreEqual(CargoNetwork.FrozenEconomy, settings.economyType);
            Assert.IsTrue(settings.timeInMinutes);
            Assert.AreEqual(0, settings.minutesPerYear);
        }

        [Test]
        public void CargoKeepsLosingValueAfterTheSteadyFall()
        {
            double late = CargoPayment.Income(6144, 30, 100, 400, 5, 28), later = CargoPayment.Income(6144, 30, 100, 800, 5, 28);
            Assert.Greater(late, later);
            Assert.Greater(later, 0);
        }

        [Test]
        public void RawMaterialsCannotBeBoughtUnlessProspectingIsOn()
        {
            var game = Game(new GameSettings { startMoney = 50000000 });
            var mine = game.Cargo.Content.industries.First(Simulation.IsProspected);
            double money = game.Company.Money;
            Assert.IsFalse(game.FundIndustry(mine).Ok);
            Assert.AreEqual(money, game.Company.Money);
        }

        [Test]
        public void ARatingGivesATitle()
        {
            Assert.AreEqual("Businessman", HighScore.TitleOf(0));
            Assert.AreEqual("Tycoon of the Century", HighScore.TitleOf(1000));
        }
    }
}
