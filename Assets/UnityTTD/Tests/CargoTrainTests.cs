using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class CargoTrainTests
    {
        private static Content Chain() => new Content
        {
            cargo = new[]
            {
                new CargoType { id = "grain", name = "Grain", basePayment = 4778, fastPeriods = 4, slowPeriods = 40 },
                new CargoType { id = "livestock", name = "Livestock", basePayment = 4322, fastPeriods = 4, slowPeriods = 18, wagonCapacity = 25 },
                new CargoType { id = "goods", name = "Goods", basePayment = 6144, fastPeriods = 5, slowPeriods = 28 },
                new CargoType { id = "mail", name = "Mail", basePayment = 4550, fastPeriods = 20, slowPeriods = 90, townHousesNeeded = 4, perHouse = 16 },
            },
            industries = new[]
            {
                new IndustryType { id = "farm", name = "Farm", produces = "grain", unitsPerBatch = 10, producesAlso = "livestock", unitsPerBatchAlso = 10, count = 0 },
                new IndustryType { id = "factory", name = "Factory", produces = "goods", accepts = new[] { "grain", "livestock" }, count = 0 },
                new IndustryType { id = "bank", name = "Bank", produces = "goods", accepts = new[] { "goods" }, unitsPerBatch = 6, keeps = true, count = 0 },
            },
        };

        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        private static Industry Put(Simulation simulation, string id, TileCoord tile)
        {
            simulation.Map[tile] = TileType.Industry;
            simulation.Cargo.Add(System.Array.Find(simulation.Cargo.Content.industries, i => i.id == id), tile, new[] { new TileCoord(0, 0) });
            return simulation.Cargo.At(tile);
        }

        /// <summary>A line with a farm by the first station and a factory by the second.</summary>
        private static Simulation Farmed(out List<TileCoord> line, out Industry factory, GameSettings settings = null)
        {
            settings ??= new GameSettings();
            settings.startMoney = 1000000;
            settings.mapSize = 64;
            settings.hillHeight = 0;
            var simulation = new Simulation(settings, Chain());
            line = TrainTests.Line(simulation, 20);
            Put(simulation, "farm", Beside(simulation, line[0]));
            factory = Put(simulation, "factory", Beside(simulation, line[19]));
            return simulation;
        }

        private static TileCoord Beside(Simulation simulation, TileCoord tile)
        {
            for (int away = 2; away <= 4; away++)
            {
                foreach (var side in new[] { away, -away })
                {
                    var at = tile.Offset(0, side);
                    if (simulation.Map.Contains(at) && simulation.Map[at] == TileType.Grass) return at;
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        [Test]
        public void ATrainCarriesAFarmsGrainAndLivestockToAFactory()
        {
            var simulation = Farmed(out var line, out var factory);
            var wagons = new[] { "grain", "livestock" };
            var engine = simulation.Settings.engines[0];
            Assert.IsTrue(simulation.BuyTrain(line[0].Offset(-1, 0), engine, wagons).Ok);
            var train = simulation.Trains[0];
            Assert.IsTrue(simulation.AddOrder(train, line[0]).Ok);
            Assert.IsTrue(simulation.AddOrder(train, line[19]).Ok);
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);

            Run(simulation, 400f);

            Assert.Greater(factory.Received, 0);
            double earned = simulation.Company.TotalEarned;
            Assert.Greater(earned, 0);
            Assert.AreEqual(0, train.Passengers);
            var station = simulation.RailStationAt(line[0]);
            Assert.IsFalse(station.Served, "A goods train draws no passengers.");
            Assert.IsTrue(station.Cargo.Serves("grain") && station.Cargo.Serves("livestock"));
        }

        private static double Income(Simulation simulation)
        {
            double sum = 0;
            foreach (var year in simulation.Company.Years) sum += year[FinanceCategory.TransportIncome];
            return sum;
        }

        [Test]
        public void ATrainsProfitCountsWhatInflationAddsToItsPay()
        {
            var simulation = Farmed(out var line, out _, new GameSettings { inflation = true, startYear = 1950, vehicleBreakdowns = 0 });
            Assert.Greater(simulation.Economy.PaymentFactor, 1.2);
            var engine = simulation.Settings.engines[0];
            engine.runningCostPerYear = 0;
            Assert.IsTrue(simulation.SellVehicle(simulation.Buses[0]).Ok);
            Run(simulation, 60f);
            Assert.AreEqual(0, simulation.Buses.Count);
            double before = Income(simulation);
            Assert.IsTrue(simulation.BuyTrain(line[0].Offset(-1, 0), engine, new[] { "grain", "livestock" }).Ok);
            var train = simulation.Trains[0];
            Assert.IsTrue(simulation.AddOrder(train, line[0]).Ok);
            Assert.IsTrue(simulation.AddOrder(train, line[19]).Ok);
            Assert.IsTrue(simulation.StartStopTrain(train).Ok);

            Run(simulation, 400f);

            double income = Income(simulation) - before;
            Assert.Greater(income, 0);
            Assert.AreEqual(income, train.ProfitThisYear + train.ProfitLastYear, 0.01);
        }

        [Test]
        public void WagonsHaveTheirOwnPricesAndCapacities()
        {
            var simulation = Farmed(out var line, out _);
            var engine = simulation.Settings.engines[0];
            var depot = line[0].Offset(-1, 0);
            Assert.IsFalse(simulation.BuyTrain(depot, engine, new[] { "gold" }).Ok);
            Assert.IsTrue(simulation.BuyTrain(depot, engine, new[] { "", "livestock" }).Ok);
            var train = simulation.Trains[0];
            Assert.AreEqual(engine.price + simulation.Settings.carriagePrice + 1447, train.Price);
            Assert.AreEqual(1, train.PassengerCarriages);
            Assert.AreEqual(25, simulation.WagonCapacity(train.Wagons[1]));
        }

        [Test]
        public void CargoTrainsAndTrucksAreBoughtByCommand()
        {
            var simulation = Farmed(out var line, out _);
            var engine = simulation.Settings.engines[0];
            var sent = new BuyTrainCommand(line[0].Offset(-1, 0), engine.name, new[] { "grain", "" });
            Assert.IsTrue(simulation.Execute(Command.Read(sent.Write())).Ok);
            var train = simulation.Trains[0];
            Assert.AreEqual("grain", train.Wagons[0].CargoId);
            Assert.AreEqual(1, train.PassengerCarriages);
        }

        [Test]
        public void CargoAboardSurvivesASave()
        {
            var simulation = Farmed(out var line, out _);
            Assert.IsTrue(simulation.BuyTrain(line[0].Offset(-1, 0), simulation.Settings.engines[0], new[] { "grain" }).Ok);
            var train = simulation.Trains[0];
            simulation.AddOrder(train, line[0]);
            simulation.AddOrder(train, line[19]);
            train.Orders.All[0].FullLoad = true;
            simulation.StartStopTrain(train);
            for (int i = 0; i < 40000 && train.Wagons[0].Load == 0; i++) simulation.Step();
            Assert.Greater(train.Wagons[0].Load, 0);

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(train.Wagons[0].Load, loaded.Trains[0].Wagons[0].Load);
            Assert.AreEqual("grain", loaded.Trains[0].Wagons[0].CargoId);
            Assert.IsTrue(loaded.RailStationAt(line[0]).Cargo.Serves("grain"));
        }

        [Test]
        public void ABankKeepsWhatItIsSentAndGoesOnMakingItsOwn()
        {
            var simulation = Farmed(out var line, out _);
            var bank = Put(simulation, "bank", Beside(simulation, line[10]));
            int rate = bank.Rate;
            bank.Receive(20);
            Assert.AreEqual(rate, bank.Produce());
            Assert.AreEqual(20, bank.Received);
        }

        [Test]
        public void HousesSendMailToAStationThatHasBeenVisited()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 1000000 }, Chain());
            var town = simulation.Towns[0];
            var station = simulation.Cargo.AddStation(town.Centre, 4);
            Run(simulation, 30f);
            Assert.AreEqual(0, station.Waiting("mail"));
            station.Load("mail", 0, 0, out _);
            Run(simulation, 60f);
            Assert.Greater(station.Waiting("mail"), 0);
        }

        [Test]
        public void OilRigsAndOilWellsKeepToTheirYears()
        {
            var well = new IndustryType { lastYear = 1950 };
            var rig = new IndustryType { firstYear = 1960 };
            Assert.IsTrue(well.AvailableIn(1950));
            Assert.IsFalse(well.AvailableIn(1951));
            Assert.IsFalse(rig.AvailableIn(1959));
            Assert.IsTrue(rig.AvailableIn(1960));
        }
    }
}
