using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class CargoTests
    {
        private static Content TestContent() => new Content
        {
            cargo = new[]
            {
                new CargoType { id = "coal", name = "Coal", basePayment = 5916, fastPeriods = 7 },
                new CargoType { id = "goods", name = "Goods", basePayment = 6144, fastPeriods = 5, slowPeriods = 28, townHousesNeeded = 4 },
            },
            industries = new[]
            {
                new IndustryType { id = "mine", name = "Mine", produces = new[] { new IndustryOutput("coal", 15) } },
                new IndustryType { id = "plant", name = "Plant", accepts = new[] { new IndustryInput("coal") } },
                new IndustryType { id = "factory", name = "Factory", produces = new[] { new IndustryOutput("goods") }, accepts = new[] { new IndustryInput("coal") } },
            },
        };

        private static Simulation NewGame(int seed = 1) =>
            new Simulation(new GameSettings { seed = seed, startMoney = 100000 }, TestContent());

        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        private static Industry Named(Simulation simulation, string id)
        {
            foreach (var industry in simulation.Cargo.Industries)
            {
                if (industry.Type.id == id) return industry;
            }
            Assert.Fail($"No {id} on the map.");
            return null;
        }

        private static TileCoord Beside(Simulation simulation, Industry industry)
        {
            for (int y = -1; y <= industry.Depth; y++)
            {
                for (int x = -1; x <= industry.Width; x++)
                {
                    var n = industry.Tile.Offset(x, y);
                    var type = simulation.Map[n];
                    if (type != TileType.Water && type != TileType.Industry && type != TileType.House && type != TileType.RoadDepot) return n;
                }
            }
            Assert.Fail("Industry is walled in.");
            return default;
        }

        /// <summary>New road next to a drive-through stop could bend it, so routes keep clear.</summary>
        private static bool BesideAStop(Simulation simulation, TileCoord tile)
        {
            foreach (var stop in simulation.Stops)
            {
                if (System.Math.Abs(stop.Tile.X - tile.X) <= 1 && System.Math.Abs(stop.Tile.Y - tile.Y) <= 1) return true;
            }
            return false;
        }

        /// <summary>Builds road from beside one industry to beside another, with a truck stop at each end.</summary>
        private static (TruckStop, TruckStop) Connect(Simulation simulation, Industry a, Industry b)
        {
            var map = simulation.Map;
            var from = Beside(simulation, a);
            var to = Beside(simulation, b);
            var path = PathFinder.Find(map, from, to,
                t => map[t] == TileType.Road
                    || ((map[t] == TileType.Grass || map[t] == TileType.Trees) && !BesideAStop(simulation, t)));
            Assert.IsNotNull(path, "No way to build between the industries.");
            foreach (var tile in path)
            {
                if (map[tile] != TileType.Road)
                {
                    var built = simulation.BuildRoad(tile);
                    Assert.IsTrue(built.Ok, $"{tile} {map[tile]} from {from} to {to}: {built.Error}");
                }
            }
            var back = new System.Collections.Generic.List<TileCoord>(path);
            back.Reverse();
            var stops = (StopNear(simulation, path, a), StopNear(simulation, back, b));
            BuildDepotBeside(simulation, path);
            return stops;
        }

        private static void BuildDepotBeside(Simulation simulation, System.Collections.Generic.List<TileCoord> path)
        {
            foreach (var tile in path)
            {
                foreach (var side in simulation.Map.Neighbours(tile))
                {
                    if (simulation.BuildRoadDepot(side).Ok) return;
                }
            }
            Assert.Fail("No room for a depot.");
        }

        /// <summary>A truck stop on the first tile of the path that takes one, still in reach of the industry.</summary>
        private static TruckStop StopNear(Simulation simulation, System.Collections.Generic.List<TileCoord> path, Industry industry)
        {
            foreach (var tile in path)
            {
                bool inReach = industry.Within(tile, 3);
                if (inReach && simulation.BuildTruckStop(tile).Ok) return simulation.TruckStopAt(tile);
            }

            // The road only turns here, so build a short side road and stop at its end.
            foreach (var tile in path)
            {
                foreach (var side in simulation.Map.Neighbours(tile))
                {
                    bool inReach = industry.Within(side, 3);
                    if (inReach && simulation.BuildRoad(side).Ok && simulation.BuildTruckStop(side).Ok) return simulation.TruckStopAt(side);
                }
            }
            Assert.Fail("No straight road for a stop near the industry.");
            return null;
        }

        [Test]
        public void EverySeedPlacesEveryIndustryAndTheyCanBeConnected()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var simulation = NewGame(seed);
                Assert.AreEqual(3, simulation.Cargo.Industries.Count, $"seed {seed}");
                Assert.AreEqual(1, simulation.RoadDepots.Count, $"seed {seed}");
                Connect(simulation, Named(simulation, "mine"), Named(simulation, "plant"));
            }
        }

        [Test]
        public void PaymentMatchesTheRule()
        {
            // 20 coal over 30 tiles, delivered fresh.
            Assert.AreEqual(431, CargoPayment.Income(5916, 30, 20, 10, 7, 255));
            // Late cargo pays less, and never less than the floor.
            Assert.Less(CargoPayment.Income(6144, 30, 20, 100, 5, 28), CargoPayment.Income(6144, 30, 20, 10, 5, 28));
            Assert.AreEqual(CargoPayment.Income(6144, 30, 20, 2000, 5, 28), CargoPayment.Income(6144, 30, 20, 4000, 5, 28));
        }

        [Test]
        public void NothingWaitsUntilAVehicleHasVisited()
        {
            var simulation = NewGame();
            var (from, _) = Connect(simulation, Named(simulation, "mine"), Named(simulation, "plant"));
            Run(simulation, 60f);
            Assert.AreEqual(0, from.Cargo.Waiting("coal"));

            from.Cargo.Load("coal", 0, 0f, out _);
            Run(simulation, 60f);
            Assert.Greater(from.Cargo.Waiting("coal"), 0);
        }

        [Test]
        public void TwoStationsShareWhatTheMineMakes()
        {
            var simulation = NewGame();
            var mine = Named(simulation, "mine");
            var a = simulation.Cargo.AddStation(mine.Tile.Offset(1, 0), 3);
            var b = simulation.Cargo.AddStation(mine.Tile.Offset(-1, 0), 3);
            a.Load("coal", 0, 0f, out _);
            b.Load("coal", 0, 0f, out _);
            Run(simulation, 70f);
            // Ten batches, about two thirds of which arrive at this rating, split in two.
            Assert.That(a.Waiting("coal"), Is.InRange(mine.Rate * 26 / 10, mine.Rate * 42 / 10));
            Assert.AreEqual(a.Waiting("coal"), b.Waiting("coal"));
        }

        [Test]
        public void NeglectedStationsLoseRating()
        {
            var simulation = NewGame();
            var station = simulation.Cargo.AddStation(Named(simulation, "mine").Tile.Offset(1, 0), 3);
            station.Load("coal", 0, 0f, out _);
            Run(simulation, 600f);
            Assert.Less(station.Rating("coal"), StationRating.Initial);
        }

        [Test]
        public void TruckCarriesCoalToThePowerStationAndGetsPaid()
        {
            var simulation = NewGame();
            var (from, to) = Connect(simulation, Named(simulation, "mine"), Named(simulation, "plant"));
            Assert.IsTrue(simulation.BuyTruck(from, to).Ok);
            Assert.AreEqual("coal", simulation.Trucks[0].CargoId);

            var withoutTruck = NewGame();
            Run(simulation, 600f);
            Run(withoutTruck, 600f);

            Assert.Greater(Named(simulation, "plant").Received, 0);
            Assert.Greater(simulation.Company.TotalEarned - withoutTruck.Company.TotalEarned, 1000);
        }

        [Test]
        public void AFullLoadTruckWaitsUntilItIsFull()
        {
            var simulation = NewGame();
            var (from, to) = Connect(simulation, Named(simulation, "mine"), Named(simulation, "plant"));
            Assert.IsTrue(simulation.BuyTruck(from, to, true).Ok);
            Run(simulation, 600f);
            int received = Named(simulation, "plant").Received;
            Assert.Greater(received, 0);
            // Every load arrives whole; one may be part way through unloading.
            Assert.AreEqual(0, (received + simulation.Trucks[0].Load) % simulation.Settings.truckCapacity);
        }

        [Test]
        public void AFactoryPassesOnWhatIsDeliveredToIt()
        {
            var simulation = NewGame();
            var factory = Named(simulation, "factory");
            var station = simulation.Cargo.AddStation(factory.Tile.Offset(1, 0), 3);
            station.Load("goods", 0, 0f, out _);
            Run(simulation, 20f);
            Assert.AreEqual(0, station.Waiting("goods"), "Nothing delivered yet.");

            Assert.AreEqual(20, simulation.Cargo.Deliver(factory.Tile, 0, "coal", 20));
            Run(simulation, 7f);
            Assert.That(station.Waiting("goods"), Is.InRange(12, 14));
        }

        [Test]
        public void TownsAcceptGoodsButNotCoal()
        {
            var simulation = NewGame();
            var centre = simulation.Towns[0].Centre;
            Assert.IsTrue(simulation.Cargo.Accepts(centre, 3, "goods"));
            Assert.IsFalse(simulation.Cargo.Accepts(centre, 3, "coal"));
        }

        [Test]
        public void ATruckStartsInADepotAndIsSoldOnlyOnceItIsBackThere()
        {
            var simulation = NewGame();
            var (from, to) = Connect(simulation, Named(simulation, "mine"), Named(simulation, "plant"));
            Assert.IsTrue(simulation.BuyTruck(from, to).Ok);
            var truck = simulation.Trucks[0];
            truck.GetSegment(out var start, out _, out _);
            Assert.AreEqual(TileType.RoadDepot, simulation.Map[start]);

            Run(simulation, 60f);
            Assert.IsTrue(simulation.SellTruck().Ok);
            Assert.AreEqual(1, simulation.Trucks.Count, "Still on its way.");
            Assert.IsFalse(simulation.SellTruck().Ok, "Already going.");
            Run(simulation, 300f);
            Assert.AreEqual(0, simulation.Trucks.Count);
        }

        [Test]
        public void TrucksQueueBehindOneThatIsLoading()
        {
            var simulation = NewGame();
            var (from, to) = Connect(simulation, Named(simulation, "mine"), Named(simulation, "plant"));
            // Nothing is made while the mine's first batches find no visitor, so the first truck waits.
            Assert.IsTrue(simulation.BuyTruck(from, to, true).Ok);
            Assert.IsTrue(simulation.BuyTruck(from, to, true).Ok);
            bool queued = false;
            for (int i = 0; i < 20000 && !queued; i++)
            {
                simulation.Step();
                var first = simulation.Trucks[0];
                var second = simulation.Trucks[1];
                queued = first.Stopped && second.Stopped && second.Load == 0 && Gap(first, second) > 0.4f && Gap(first, second) < 0.6f;
            }
            Assert.IsTrue(queued);
        }

        private static float Gap(RoadVehicle a, RoadVehicle b)
        {
            a.GetSegment(out var af, out var at, out var fa);
            b.GetSegment(out var bf, out var bt, out var fb);
            float x = af.X + (at.X - af.X) * fa - (bf.X + (bt.X - bf.X) * fb);
            float y = af.Y + (at.Y - af.Y) * fa - (bf.Y + (bt.Y - bf.Y) * fb);
            return System.Math.Abs(x) + System.Math.Abs(y);
        }

        [Test]
        public void IndustriesCoverTheirSizeAndRawOnesChangeOutput()
        {
            var content = TestContent();
            content.industries[0].shapes = new[] { "XXX/X.X" };
            var simulation = new Simulation(new GameSettings(), content);
            var mine = Named(simulation, "mine");
            Assert.AreEqual(TileType.Industry, simulation.Map[mine.Tile.Offset(2, 1)]);
            Assert.AreSame(mine, simulation.Cargo.At(mine.Tile.Offset(2, 1)));
            Assert.AreNotEqual(TileType.Industry, simulation.Map[mine.Tile.Offset(1, 1)]);
            Assert.AreEqual(5, mine.Cells.Count);

            int start = mine.Rate;
            bool changed = false;
            for (int month = 0; month < 200 && !changed && simulation.Cargo.News.Count == 0; month++)
            {
                Run(simulation, 60f);
                changed = mine.Rate != start;
            }
            Assert.Greater(simulation.Cargo.News.Count, 0);
        }

        [Test]
        public void VehiclesBreakDownAndAreServiced()
        {
            var settings = new GameSettings { vehicleBreakdowns = 2 };
            var simulation = new Simulation(settings);
            var bus = simulation.Buses[0];
            bool broke = false, visited = false;
            int lowest = 100;
            for (int i = 0; i < (int)(1200f / Simulation.StepSeconds); i++)
            {
                simulation.Step();
                broke |= bus.BrokenDown;
                bus.GetSegment(out _, out var to, out _);
                visited |= simulation.Map[to] == TileType.RoadDepot;
                lowest = System.Math.Min(lowest, bus.ReliabilityPercent);
            }
            Assert.IsTrue(broke);
            Assert.IsTrue(visited);
            Assert.Greater(lowest, 60, "Servicing keeps it reliable.");
        }

        [Test]
        public void NoBreakdownsWhenTurnedOff()
        {
            var simulation = new Simulation(new GameSettings { vehicleBreakdowns = 0 });
            for (int i = 0; i < (int)(600f / Simulation.StepSeconds); i++)
            {
                simulation.Step();
                Assert.IsFalse(simulation.Buses[0].BrokenDown);
            }
        }

        [Test]
        public void ClosedIndustriesAreReplacedInTime()
        {
            var simulation = new Simulation(new GameSettings { newIndustriesPerDecade = 3000f }, TestContent());
            Run(simulation, 1200f);
            Assert.Greater(simulation.Cargo.Industries.Count, 3);
            foreach (var industry in simulation.Cargo.Industries)
            {
                foreach (var cell in industry.Cells) Assert.AreEqual(TileType.Industry, simulation.Map[cell]);
            }
        }

        [Test]
        public void TrucksDriveDiagonalRoadAtTheSameSpeed()
        {
            var simulation = NewGame();
            var mine = Named(simulation, "mine");
            var (from, to) = Connect(simulation, mine, Named(simulation, "plant"));
            Assert.IsTrue(simulation.BuyTruck(from, to).Ok);
            var truck = simulation.Trucks[0];
            for (int i = 0; i < 4000; i++)
            {
                truck.GetSegment(out var a, out var b, out var before);
                simulation.Step();
                truck.GetSegment(out var c, out var d, out var after);
                if (!a.Equals(c) || !b.Equals(d)) continue;
                float moved = (after - before) * PathFinder.StepLength(a, b);
                Assert.LessOrEqual(moved, simulation.Settings.truckTilesPerSecond * Simulation.StepSeconds + 0.001f);
            }
        }

        [Test]
        public void RefusedTruckActionsSayWhyAndCostNothing()
        {
            var simulation = NewGame();
            var (from, to) = Connect(simulation, Named(simulation, "mine"), Named(simulation, "plant"));
            double money = simulation.Company.Money;

            Assert.IsFalse(simulation.BuyTruck(to, from).Ok, "The plant produces nothing.");
            Assert.IsFalse(simulation.BuyTruck(from, from).Ok);
            Assert.IsFalse(simulation.BuildStop(from.Tile).Ok);
            Assert.IsFalse(simulation.RemoveRoad(from.Tile).Ok);
            Assert.AreEqual(money, simulation.Company.Money);
        }

        private static Industry Build(IndustryType type) =>
            new Industry(type, new TileCoord(0, 0), IndustryShape.Parse("X"));

        [Test]
        public void EachKindOfCargoSuppliedAddsToWhatAProcessorConverts()
        {
            var plant = Build(new IndustryType
            {
                accepts = new[] { new IndustryInput("a", 5), new IndustryInput("b", 3) },
                produces = new[] { new IndustryOutput("x", 6), new IndustryOutput("y", 2) },
            });

            plant.Receive("a", 64);
            CollectionAssert.AreEqual(new[] { 30, 10 }, plant.Produce(), "Five eighths, split six to two.");
            plant.Receive("b", 64);
            CollectionAssert.AreEqual(new[] { 48, 16 }, plant.Produce(), "Both supplied, so all of it.");
            for (int i = 0; i < 30; i++) plant.Produce();
            Assert.AreEqual(0, plant.Conversion, "Deliveries stop counting after about three months.");
        }

        [Test]
        public void AProcessorThatNeedsEverythingStoresALittleAndThenUsesIt()
        {
            var plant = Build(new IndustryType
            {
                needsAll = true,
                accepts = new[] { new IndustryInput("a"), new IndustryInput("b") },
                produces = new[] { new IndustryOutput("x") },
            });

            plant.Receive("a", 100);
            CollectionAssert.AreEqual(new[] { 0 }, plant.Produce());
            plant.Receive("b", 10);
            CollectionAssert.AreEqual(new[] { 42 }, plant.Produce(), "Ten delivered and the 32 kept.");
        }

        [Test]
        public void SuppliesRaiseWhatARawSourceMakes()
        {
            var wells = Build(new IndustryType
            {
                boost = true,
                accepts = new[] { new IndustryInput("supplies") },
                produces = new[] { new IndustryOutput("oil", 28), new IndustryOutput("gas", 4) },
            });

            CollectionAssert.AreEqual(new[] { 28, 4 }, wells.Produce());
            wells.Receive("supplies", 16);
            CollectionAssert.AreEqual(new[] { 42, 6 }, wells.Produce());
            wells.Receive("supplies", 64);
            CollectionAssert.AreEqual(new[] { 70, 10 }, wells.Produce());
            for (int i = 0; i < 30; i++) wells.Produce();
            CollectionAssert.AreEqual(new[] { 28, 4 }, wells.Produce());
        }

        [Test]
        public void ATruckCanBeToldWhichCargoToCarry()
        {
            var content = TestContent();
            content.industries[0].produces = new[] { new IndustryOutput("coal", 15), new IndustryOutput("goods", 4) };
            content.industries[1].accepts = new[] { new IndustryInput("coal"), new IndustryInput("goods") };
            var simulation = new Simulation(new GameSettings { startMoney = 100000 }, content);
            var (from, to) = Connect(simulation, Named(simulation, "mine"), Named(simulation, "plant"));

            CollectionAssert.AreEqual(new[] { "coal", "goods" }, simulation.CargoBetween(from, to));
            Assert.IsFalse(simulation.BuyTruck(from, to, false, "wood").Ok);
            Assert.IsTrue(simulation.BuyTruck(from, to, false, "goods").Ok);
            Assert.AreEqual("goods", simulation.Trucks[0].CargoId);
        }

        [Test]
        public void MistakesInTheContentFileAreExplained()
        {
            Assert.IsEmpty(TestContent().Problems());
            var broken = TestContent();
            broken.industries[0].produces[0].cargo = "gold";
            broken.cargo[0].basePayment = 0;
            Assert.AreEqual(2, broken.Problems().Count, string.Join(" ", broken.Problems()));
        }
    }
}
