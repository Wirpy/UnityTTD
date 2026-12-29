using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class ScriptTests
    {
        private static Simulation New(string game = null, string ai = null, int rivals = 0)
        {
            var settings = new GameSettings { startMoney = 1000000, rivals = rivals };
            if (game != null) settings.gameScripts = new[] { game };
            if (ai != null) settings.aiScripts = new[] { ai };
            return new Simulation(settings, CargoTests.TestContent());
        }

        private static void Days(Simulation simulation, int days)
        {
            var end = simulation.Calendar.Date.AddDays(days);
            while (simulation.Calendar.Date < end) simulation.Step();
        }

        private static bool Said(Simulation simulation, string text) => simulation.News.Any(n => n.Text == text);

        [Test]
        public void AScenarioScriptSetsGoalsGivesMoneyAndTellsNews()
        {
            var game = New(@"
                # Loops, functions and each kind of value.
                def sum(n)
                  local total = 0
                  for i = 1, n total = total + i end
                  return total
                end
                months = 0
                on start
                  add_goal(""houses"", 500, 1990)
                  news(""Sum is "" + sum(4) + "" in "" + year())
                end
                on month
                  months = months + 1
                  if months == 2 then give(1, 5000) news(""Paid"") elseif months > 2 and not false then news(""Later"") end
                end");
            Assert.IsTrue(Said(game, "Sum is 10 in 1950"));
            Assert.AreEqual(500, game.Settings.goals.Single().target);
            double before = game.Companies[0].Money;
            Days(game, 75);
            Assert.IsTrue(Said(game, "Paid"));
            Assert.Greater(game.Companies[0].Money, before);
        }

        [Test]
        public void RivalsThatStartLaterAreAlsoPlayedByTheirScripts()
        {
            var settings = new GameSettings { startMoney = 1000000, rivals = 2, rivalStartInterval = 1 };
            settings.aiScripts = new[]
            {
                "on start news(\"first \" + me()) command(\"BuildStop\", 0, 0) end on month news(error()) end",
                "on start news(\"second \" + me()) end",
            };
            var game = new Simulation(settings, CargoTests.TestContent());
            Assert.AreEqual(1, game.Companies.Count);
            Days(game, 90);
            Assert.AreEqual(3, game.Companies.Count);
            Assert.IsTrue(Said(game, "first 2"));
            Assert.IsTrue(Said(game, "second 3"));
            var loaded = SaveGame.Read(SaveGame.Write(game));
            Days(game, 40);
            Days(loaded, 40);
            Assert.AreEqual(StateHash.Of(game), StateHash.Of(loaded));
        }

        [Test]
        public void ScriptsCarryOnFromASave()
        {
            var game = New(@"
                n = 0
                on day n = n + 1 roll = random(100) if n % 10 == 0 then news(""Day "" + n + "" "" + roll) end end");
            Days(game, 15);
            var loaded = SaveGame.Read(SaveGame.Write(game));
            Days(game, 20);
            Days(loaded, 20);
            Assert.AreEqual(StateHash.Of(game), StateHash.Of(loaded));
            CollectionAssert.AreEqual(game.News.Select(n => n.Text), loaded.News.Select(n => n.Text));
            Assert.IsTrue(loaded.News.Any(n => n.Text.StartsWith("Day 30 ")));
        }

        [Test]
        public void AScriptPlaysAComputerCompanyWithAPlayersCommands()
        {
            var game = New(ai: @"
                on start
                  ok = command(""Borrow"", true)
                  news(""Loan "" + loan() + "" of company "" + me())
                  command(""PlaceSign"", town_x(0), town_y(0), ""mine"")
                  if not command(""BuildStop"", 0, 0) then news(""No: "" + error()) end
                end", rivals: 1);
            Assert.AreEqual(game.MaxLoan, game.Companies[1].Loan);
            Assert.AreEqual(game.Settings.startLoan, game.Companies[0].Loan);
            Assert.AreEqual(1, game.Signs.Single().Owner);
            Assert.IsTrue(game.News.Any(n => n.Text.StartsWith("No: ")));
        }

        [Test]
        public void AScriptedRivalCanUseTheGamesOwnPlanner()
        {
            var game = New(ai: "on month if vehicles() == 0 then build_cargo_route() end end", rivals: 1);
            Days(game, 40);
            Assert.IsTrue(game.Trucks.Any(t => t.Owner == 1) || game.Trains.Any(t => t.Owner == 1));
        }

        [TestCase("on month while true do end end", "did too much")]
        [TestCase("def f() return f() end on month f() end", "too deeply")]
        [TestCase("on month x = 1 / 0 end", "Divided by nothing")]
        [TestCase("on month give(1, 5) x = town_name(99) end", "there are")]
        [TestCase("on month build_bus_route() end", "computer player")]
        [TestCase("on month s = \"a\" while true do s = s + s end end", "did too much")]
        public void AScriptThatGoesWrongStopsAndSaysWhy(string source, string why)
        {
            var game = New(source);
            Days(game, 70);
            var told = game.News.Where(n => n.Text.StartsWith("The scenario's script stopped.")).ToList();
            Assert.AreEqual(1, told.Count);
            StringAssert.Contains(why, told[0].Text);
        }

        [TestCase("on tuesday end", "no event")]
        [TestCase("on day nothing() end", "no function")]
        [TestCase("on day news() end", "takes 1")]
        [TestCase("on day if 1 then end", "Expected \"end\"")]
        [TestCase("x = $", "means nothing")]
        public void AMistakeIsFoundWhenTheScriptIsRead(string source, string why) => StringAssert.Contains(why, Script.Problem(source));

        [Test]
        public void DeepNestingIsRefusedRatherThanCrashing()
        {
            Assert.IsNotNull(Script.Problem("x = " + new string('(', 20000)));
            Assert.IsNotNull(Script.Problem("x = " + new string('-', 20000) + "1"));
            var game = New("on start x = 1" + string.Concat(Enumerable.Repeat(" + 1", 10000)) + " end");
            Assert.IsTrue(game.News.Any(n => n.Text.Contains("too deep")));
        }
    }
}
