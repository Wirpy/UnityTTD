using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class CommandTests
    {
        private static Simulation Game()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 1000000 }, CargoTests.TestContent());
            Assert.IsTrue(simulation.Execute(new FoundCompanyCommand("Rival")).Ok);
            return simulation;
        }

        private static T As<T>(int company, T command) where T : Command
        {
            command.Company = company;
            return command;
        }

        [Test]
        public void EveryCommandSurvivesBeingWrittenAndRead()
        {
            foreach (var type in Command.Types.Values)
            {
                var command = (Command)Activator.CreateInstance(type);
                command.Company = 3;
                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    var t = field.FieldType;
                    if (t == typeof(int)) field.SetValue(command, 7);
                    else if (t == typeof(bool)) field.SetValue(command, true);
                    else if (t == typeof(string)) field.SetValue(command, "a \"name\"");
                    else if (t == typeof(TileCoord)) field.SetValue(command, new TileCoord(4, 9));
                    else if (t == typeof(List<TileCoord>)) field.SetValue(command, new List<TileCoord> { new TileCoord(1, 2), new TileCoord(1, 3) });
                    else if (t == typeof(List<TrackPieces>)) field.SetValue(command, new List<TrackPieces> { TrackPieces.NorthEast, TrackPieces.SouthWest });
                    else if (t == typeof(List<string>)) field.SetValue(command, new List<string> { "", "coal" });
                    else if (t.IsEnum) field.SetValue(command, Enum.GetValues(t).GetValue(1));
                    else Assert.Fail($"{type.Name}.{field.Name}: add this kind of value to the test.");
                }

                var read = Command.Read(command.Write());

                Assert.AreEqual(type, read.GetType());
                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    Assert.AreEqual(field.GetValue(command), field.GetValue(read), $"{type.Name}.{field.Name}");
                }
            }
        }

        [Test]
        public void CommandsWithNonsenseInThemAreRefusedAndNothingBreaks()
        {
            var simulation = Game();
            foreach (var type in Command.Types.Values)
            {
                var command = (Command)Activator.CreateInstance(type);
                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    var t = field.FieldType;
                    if (t == typeof(int) && field.Name != "Company") field.SetValue(command, -99);
                    else if (t == typeof(TileCoord)) field.SetValue(command, new TileCoord(-5, 100000));
                }
                Assert.DoesNotThrow(() => simulation.Execute(command), type.Name);
            }
            Assert.IsFalse(simulation.Execute(As(9, new BorrowCommand(false))).Ok);
            Assert.Throws<FormatException>(() => Command.Read("{\"command\":\"Nothing\"}"));
            Assert.Throws<FormatException>(() => Command.Read("nonsense"));
        }

        [Test]
        public void EachCompanyPaysForItsOwnAndCannotTouchTheOthers()
        {
            var simulation = Game();
            var line = TrainTests.Line(simulation, 14);
            double firstMoney = simulation.Companies[0].Money, rivalMoney = simulation.Companies[1].Money;

            Assert.IsFalse(simulation.Execute(As(1, new RemoveRailCommand(line[5]))).Ok);
            Assert.IsFalse(simulation.Execute(As(1, new BuildSignalCommand(line[5]))).Ok);

            var depot = new TileCoord(line[0].X, line[0].Y);
            foreach (var tile in simulation.Map.Neighbours(depot)) Assert.AreNotEqual(1, simulation.Map.OwnerAt(tile));
            Assert.AreEqual(firstMoney, simulation.Companies[0].Money);
            Assert.AreEqual(rivalMoney, simulation.Companies[1].Money);

            Assert.IsTrue(simulation.Execute(new BorrowCommand(false) { Company = 1 }).Ok);
            Assert.Greater(simulation.Companies[1].Loan, simulation.Companies[0].Loan);
            Assert.AreSame(simulation.Companies[0], simulation.Company);
        }

        [Test]
        public void TheSameCommandsGiveTheSameGame()
        {
            byte[] Play()
            {
                var simulation = Game();
                var stops = simulation.Stops;
                var commands = new Command[]
                {
                    new BuyBusCommand(stops[0].Tile, stops[1].Tile),
                    new BorrowCommand(true) { Company = 1 },
                };
                foreach (var command in commands) simulation.Execute(Command.Read(command.Write()));
                for (int i = 0; i < 20000; i++) simulation.Step();
                return SaveGame.Write(simulation);
            }

            CollectionAssert.AreEqual(Play(), Play());
        }

        [Test]
        public void CompaniesAndWhatTheyOwnAreSaved()
        {
            var simulation = Game();
            Assert.IsTrue(simulation.Execute(new BorrowCommand(false) { Company = 1 }).Ok);
            var line = TrainTests.Line(simulation, 14);

            var loaded = SaveGame.Read(SaveGame.Write(simulation));

            Assert.AreEqual("Rival", loaded.Companies[1].Name);
            Assert.AreEqual(simulation.Companies[1].Loan, loaded.Companies[1].Loan);
            Assert.AreEqual(0, loaded.Map.OwnerAt(line[5]));
            Assert.IsFalse(loaded.Execute(new RemoveRailCommand(line[5]) { Company = 1 }).Ok);
        }
    }
}
