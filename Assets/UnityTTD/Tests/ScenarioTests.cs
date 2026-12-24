using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class ScenarioTests
    {
        private static Simulation Editor() => new Simulation(new GameSettings { editing = true }, new Content
        {
            cargo = new[] { new CargoType { id = "coal", name = "Coal", basePayment = 100 } },
            industries = new[] { new IndustryType { id = "mine", name = "Coal mine", produces = "coal", unitsPerBatch = 5, shapes = new[] { "XX/XX" } } },
        });

        private static TileCoord Open(Simulation simulation, int size)
        {
            for (int y = 1; y < simulation.Map.Height - size; y++)
            {
                for (int x = 1; x < simulation.Map.Width - size; x++)
                {
                    bool open = true;
                    for (int dy = 0; dy < size; dy++)
                    {
                        for (int dx = 0; dx < size; dx++) open &= simulation.Map[new TileCoord(x + dx, y + dy)] == TileType.Grass;
                    }
                    if (open) return new TileCoord(x, y);
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        [Test]
        public void TheEditorBuildsForFreeWithTimeStandingStill()
        {
            var simulation = Editor();
            var date = simulation.Calendar.Date;
            double money = simulation.Company.Money;
            Assert.AreEqual(0, simulation.Buses.Count);
            for (int i = 0; i < 1000; i++) simulation.Step();
            Assert.AreEqual(date, simulation.Calendar.Date);

            var tile = Open(simulation, 1);
            Assert.IsTrue(simulation.Execute(new EditWaterCommand(tile, true)).Ok);
            Assert.AreEqual(TileType.Water, simulation.Map[tile]);
            Assert.IsTrue(simulation.Execute(new EditWaterCommand(tile, false)).Ok);
            Assert.IsTrue(simulation.Execute(new EditHouseCommand(tile)).Ok);
            Assert.IsTrue(simulation.Execute(new DemolishHouseCommand(tile)).Ok);
            Assert.IsTrue(simulation.Execute(new BuildRoadCommand(tile)).Ok);
            Assert.AreEqual(money, simulation.Company.Money);
            Assert.IsFalse(simulation.Execute(new BuildStopCommand(tile)).Ok, "A scenario has no company's stops in it.");
        }

        [Test]
        public void IndustriesGoWhereTheyAreClickedAndComeAway()
        {
            var simulation = Editor();
            var tile = Open(simulation, 5);
            var type = simulation.Cargo.Content.industries[0];
            int before = simulation.Cargo.Industries.Count;
            Assert.IsTrue(simulation.Execute(new EditIndustryCommand(type.id, tile)).Ok);
            Assert.AreEqual(before + 1, simulation.Cargo.Industries.Count);
            var built = simulation.Cargo.Industries[before];
            Assert.IsTrue(simulation.Execute(new EditRemoveIndustryCommand(built.Cells[0])).Ok);
            Assert.AreEqual(before, simulation.Cargo.Industries.Count);
        }

        [Test]
        public void ASavedScenarioBecomesAGame()
        {
            var simulation = Editor();
            Assert.IsTrue(simulation.Execute(new EditStartYearCommand(1975)).Ok);
            Assert.IsTrue(simulation.Execute(new EditAddGoalCommand(Goal.Stations, 2, 0)).Ok);

            var scenario = SaveGame.Read(SaveGame.Write(simulation));
            Assert.IsTrue(scenario.Editing);
            scenario.StartPlaying();

            Assert.IsFalse(scenario.Editing);
            Assert.AreEqual(1975, scenario.Calendar.Date.Year);
            Assert.AreEqual(scenario.Settings.startMoney, scenario.Company.Money);
            Assert.AreEqual(GoalState.Open, scenario.GoalStateOf(0));
            Assert.IsFalse(scenario.Execute(new EditHouseCommand(Open(scenario, 1))).Ok);
            for (int i = 0; i < 2000; i++) scenario.Step();
        }
    }
}
