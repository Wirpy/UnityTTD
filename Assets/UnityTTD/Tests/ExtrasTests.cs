using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Exclusive transport rights, road works, the rarer disasters and the newer editor tools.</summary>
    public class ExtrasTests
    {
        private static void Ok(CommandResult result) => Assert.IsTrue(result.Ok, result.Error);

        private static Simulation Rich(int year = 1960, bool editing = false) => new Simulation(
            new GameSettings { startMoney = 50000000, startYear = year, vehicleBreakdowns = 0, daySeconds = 0.5f, editing = editing },
            CargoTests.TestContent());

        private static void Run(Simulation simulation, int days)
        {
            int steps = (int)(days * simulation.Settings.daySeconds / Simulation.StepSeconds);
            for (int i = 0; i < steps; i++) simulation.Step();
        }

        [Test]
        public void ExclusiveRightsShutOutOthersForAYear()
        {
            var simulation = Rich();
            var town = simulation.Towns[0];
            Ok(simulation.DoTownAction(town, TownAction.ExclusiveRights));
            Assert.IsTrue(town.MaySendTo(0));
            Assert.IsFalse(town.MaySendTo(1));
            Assert.IsFalse(simulation.DoTownAction(town, TownAction.ExclusiveRights).Ok, "Already held.");

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(town.ExclusiveMonths, loaded.Towns[0].ExclusiveMonths);
            SaveTests.AssertSame(simulation, loaded);

            Run(simulation, 400);
            Assert.AreEqual(0, town.ExclusiveMonths);
            Assert.IsTrue(town.MaySendTo(1));
        }

        [Test]
        public void NobodyElsesStopsGetPassengersUnderExclusiveRights()
        {
            var simulation = Rich();
            Run(simulation, 60);
            foreach (var town in simulation.Towns) town.GrantExclusive(1, 120);
            var before = simulation.Stations.Select(s => s.Waiting).ToList();
            Run(simulation, 60);
            for (int i = 0; i < before.Count; i++) Assert.LessOrEqual(simulation.Stations.ElementAt(i).Waiting, before[i]);
        }

        [Test]
        public void RoadWorksDigUpStreetsAndThenFinish()
        {
            var simulation = Rich();
            var town = simulation.Towns[0];
            Ok(simulation.DoTownAction(town, TownAction.RoadReconstruction));

            var dug = Enumerable.Empty<TileCoord>().ToList();
            for (int day = 0; day < 150 && dug.Count == 0; day++)
            {
                Run(simulation, 1);
                dug = Tiles(simulation).Where(simulation.Map.HasRoadWorks).ToList();
            }
            Assert.IsNotEmpty(dug);
            Assert.IsTrue(dug.All(simulation.IsTownRoad));
            Assert.IsFalse(simulation.RemoveRoad(dug[0]).Ok);
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));

            Run(simulation, 260);
            Assert.IsEmpty(Tiles(simulation).Where(simulation.Map.HasRoadWorks));
        }

        private static System.Collections.Generic.IEnumerable<TileCoord> Tiles(Simulation simulation)
        {
            for (int y = 0; y < simulation.Map.Height; y++)
            {
                for (int x = 0; x < simulation.Map.Width; x++) yield return new TileCoord(x, y);
            }
        }

        [Test]
        public void AZeppelinBlocksASmallAirfieldsRunwayForHalfAYear()
        {
            var simulation = Rich(1940);
            var type = AirportType.Get("small");
            var corner = Tiles(simulation).First(t => simulation.BuildAirport(t, type).Ok);
            simulation.ZeppelinCrash();
            var airport = simulation.AirportAt(corner);
            Assert.Greater(airport.ClosedDays, 0);
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));
            Run(simulation, 200);
            Assert.AreEqual(0, airport.ClosedDays);
        }

        [Test]
        public void TheBigUfoTakesTrackAndHousesAroundATrain()
        {
            var simulation = Rich(2005);
            simulation.Settings.neverExpireVehicles = true;
            var line = TrainTests.Line(simulation, 14);
            var train = TrainTests.Start(simulation, line[0].Offset(-1, 0), line[13], line[0]);
            for (int i = 0; i < 2000 && !(train.GetCar(0, out var leg, out _) && leg.Tile.Equals(line[7])); i++) simulation.Step();
            simulation.BigUfoLands();
            Assert.IsTrue(simulation.News.Any(n => n.Text.Contains("UFO")));
            Assert.IsTrue(train.Upkeep.BrokenDown);
            Assert.Less(line.Count(t => simulation.Map.TrackAt(t) != TrackPieces.None), line.Count);
        }

        [Test]
        public void SubmarinesCruiseTheSeaAndLeave()
        {
            var simulation = Rich(1945);
            for (int x = 0; x < simulation.Map.Width; x++)
            {
                for (int y = 0; y < 4; y++)
                {
                    simulation.Map[new TileCoord(x, y)] = TileType.Water;
                    simulation.Map[new TileCoord(x, simulation.Map.Height - 1 - y)] = TileType.Water;
                }
            }
            simulation.SubmarineSurfaces(false);
            Assert.AreEqual(1, simulation.Submarines.Count);
            var boat = simulation.Submarines[0];
            var start = boat.From;
            bool moved = false;
            for (int day = 0; day < 60; day++)
            {
                Run(simulation, 1);
                Assert.AreEqual(TileType.Water, simulation.Map[boat.To]);
                moved |= !boat.To.Equals(start);
            }
            Assert.IsTrue(moved);
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(boat.To, loaded.Submarines[0].To);
            Run(simulation, 70);
            Assert.IsEmpty(simulation.Submarines);
        }

        [Test]
        public void TheEditorFoundsTownsAndPlantsTrees()
        {
            var simulation = Rich(editing: true);
            double money = simulation.Company.Money;
            int towns = simulation.Towns.Count;
            var centre = Tiles(simulation).First(t => simulation.Execute(new FoundTownCommand(t, true)).Ok);
            Assert.AreEqual(towns + 1, simulation.Towns.Count);
            var streets = Tiles(simulation).Count(simulation.IsTownRoad);
            var grass = Tiles(simulation).First(t => simulation.Map[t] == TileType.Grass);
            Ok(simulation.Execute(new PlantTreesCommand(grass, grass)));
            Assert.AreEqual(TileType.Trees, simulation.Map[grass]);
            Assert.AreEqual(money, simulation.Company.Money);

            simulation.StartPlaying();
            Assert.IsTrue(simulation.IsTownRoad(centre));
            Assert.GreaterOrEqual(Tiles(simulation).Count(simulation.IsTownRoad), streets);
        }
    }
}
