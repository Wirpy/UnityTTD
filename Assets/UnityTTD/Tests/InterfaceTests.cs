using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class InterfaceTests
    {
        private static Simulation Game(GameSettings settings = null) =>
            new Simulation(settings ?? new GameSettings(), CargoTests.TestContent());

        private static TileCoord First(Simulation game, System.Func<TileCoord, bool> wanted)
        {
            for (int y = 0; y < game.Map.Height; y++)
            {
                for (int x = 0; x < game.Map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (wanted(tile)) return tile;
                }
            }
            Assert.Fail("No such tile.");
            return default;
        }

        [Test]
        public void TheQueryToolSaysWhatATileIsAndWhoOwnsIt()
        {
            var game = Game();
            var stop = game.Stops[0].Tile;
            var house = First(game, t => game.Map[t] == TileType.House);

            Assert.AreEqual("Bus stop", game.ReportOn(stop).What);
            Assert.AreEqual(game.Companies[0].Name, game.ReportOn(stop).Owner);
            Assert.AreEqual("House", game.ReportOn(house).What);
            Assert.AreEqual(game.ReportOn(house).Authority, game.ReportOn(house).Owner);
            Assert.Contains(Simulation.PassengerName, game.ReportOn(house).Accepts);
            Assert.IsNull(game.ReportOn(new TileCoord(-1, 0)));
        }

        [Test]
        public void AnEstimateLeavesTheGameAlone()
        {
            var game = Game(new GameSettings { startMoney = 0, startLoan = 0 });
            var road = First(game, t => game.Map[t] == TileType.Grass && game.Map.IsFlat(t));

            var estimate = Estimate.Of(game, new BuildRoadCommand(road), 0);

            Assert.IsTrue(estimate.Ok, estimate.Error);
            Assert.Greater(estimate.Cost, 0);
            Assert.AreEqual(TileType.Grass, game.Map[road]);
            Assert.AreEqual(0, game.Companies[0].Money);
        }

        [Test]
        public void AnEstimateSaysWhyNot()
        {
            var game = Game();
            var estimate = Estimate.Of(game, new BuildStopCommand(First(game, t => game.Map[t] == TileType.Grass)), 0);
            Assert.IsFalse(estimate.Ok);
        }

        [Test]
        public void UnlimitedMoneyKeepsThePlayerInFundsAndMarksTheGame()
        {
            var game = Game(new GameSettings { startMoney = 0, startLoan = 0 });
            Assert.IsTrue(game.Execute(new SetRuleCommand(GameRule.UnlimitedMoney, 1)).Ok);

            Assert.GreaterOrEqual(game.Companies[0].Money, Simulation.SandboxMoney / 2);
            var loaded = SaveGame.Read(SaveGame.Write(game));
            Assert.IsTrue(loaded.Settings.unlimitedMoney);
            Assert.IsNull(HighScores.Of(loaded, 0));
        }

        [Test]
        public void AllVehiclesMakesTheLastEngineBuyable()
        {
            var game = Game();
            var engine = game.Settings.engines.Last();
            Assert.IsFalse(game.CanBuy(engine));
            game.Execute(new SetRuleCommand(GameRule.AllVehicles, 1));
            Assert.IsTrue(game.CanBuy(engine));
        }

        [Test]
        public void EveryRuleCanBeChanged()
        {
            var game = Game();
            foreach (GameRule rule in System.Enum.GetValues(typeof(GameRule)))
            {
                int wanted = game.RuleValue(rule) == 1 ? 0 : 1;
                // Some rules do not go that low.
                if (rule == GameRule.MinutesPerYear) wanted = 24;
                if (rule == GameRule.FreightWeight || rule == GameRule.PlaneSpeed) wanted = 2;
                if (rule == GameRule.TownCargoScale || rule == GameRule.IndustryCargoScale) wanted = 50;
                Assert.IsTrue(game.Execute(new SetRuleCommand(rule, wanted)).Ok);
                Assert.AreEqual(wanted, game.RuleValue(rule), rule.ToString());
            }
        }

        [Test]
        public void ListsFilterAndSort()
        {
            var names = new[] { "Westby North", "Eastholm", "Westby South" };
            var found = Listing.Apply(names, n => n, "west", n => n, true);
            CollectionAssert.AreEqual(new[] { "Westby South", "Westby North" }, found);
            CollectionAssert.AreEqual(names, Listing.Apply(names, n => n, "", n => 0, false));
        }

        [Test]
        public void TheIndustryChainRunsFromRawMaterialsToTowns()
        {
            var chain = IndustryChain.Of(CargoTests.TestContent());
            Assert.IsNotEmpty(chain.Links);
            foreach (var link in chain.Links) Assert.Less(link.From.Column, link.To.Column, $"{link.From.Name} to {link.To.Name}");
        }

        [Test]
        public void AnIndustrysOwnChainLeavesOutThoseThatOnlyShareABuyer()
        {
            var chain = IndustryChain.Of(CargoTests.TestContent());
            foreach (var node in chain.Nodes)
            {
                var around = chain.Around(node.Id);
                Assert.IsTrue(around.Contains(node.Id));
                foreach (var link in chain.Links)
                {
                    if (link.From.Id == node.Id) Assert.IsTrue(around.Contains(link.To.Id), link.To.Name);
                    if (link.To.Id == node.Id) Assert.IsTrue(around.Contains(link.From.Id), link.From.Name);
                }
            }
            // Two raw industries supplying one buyer are each not in the other's chain.
            foreach (var first in chain.Links)
            {
                foreach (var second in chain.Links)
                {
                    if (first.To != second.To || first.From == second.From || first.From.Column != 0 || second.From.Column != 0) continue;
                    Assert.IsFalse(chain.Around(first.From.Id).Contains(second.From.Id), $"{first.From.Name}, {second.From.Name}");
                }
            }
        }

        [Test]
        public void EveryMapViewPaintsTheWholeMap()
        {
            var game = Game();
            foreach (MapView view in System.Enum.GetValues(typeof(MapView)))
            {
                Assert.AreEqual(game.Map.Area, game.MapPicture(view).Length, view.ToString());
            }
        }

        [Test]
        public void TheStartingBusMakesOneFlow()
        {
            var game = Game();
            var flow = game.Flows(0).Single();
            Assert.AreEqual(1, flow.Vehicles);
            Assert.AreEqual(game.Buses[0].Type.capacity, flow.Capacity);
        }

        [Test]
        public void AVehicleGivesItsFigures()
        {
            var game = Game();
            var facts = game.FactsOf(game.Buses[0]);
            Assert.AreEqual(game.Buses[0].Type.capacity, facts.Capacity);
            Assert.AreEqual(56f, facts.TopSpeedKmh, 0.1f);
        }

        [Test]
        public void MoneyAndMeasuresAreWrittenAsAsked()
        {
            Assert.AreEqual("-£1,200", Currency.Get("GBP").Write(-1200));
            Assert.AreEqual("200 kr", Currency.Get("SEK").Write(10));
            Assert.AreEqual("You need $300 for that.", Units.Sums("You need 150 money for that.", Currency.Get("USD")));
            Assert.AreEqual("62 mph", Units.Speed(100f, SpeedUnit.Mph));
        }

        [Test]
        public void HighScoresKeepTheBestOfEachGame()
        {
            var scores = new HighScores();
            for (int i = 0; i < 12; i++) scores.Add(new HighScore { Game = $"g{i}", Company = "A\tB", Value = i, StartYear = 1950, Year = 1960 });
            Assert.IsFalse(scores.Add(new HighScore { Game = "g11", Company = "C", Value = 1 }));
            Assert.IsTrue(scores.Add(new HighScore { Game = "g11", Company = "C", Value = 100 }));

            var read = HighScores.Read(scores.Write());
            Assert.AreEqual(HighScores.Kept, read.Entries.Count);
            Assert.AreEqual(100, read.Entries[0].Value);
            Assert.AreEqual("A B", read.Entries[1].Company);
        }
    }
}
