using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Trams, ships and aircraft.</summary>
    public class TransportTests
    {
        internal static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        private static void Ok(CommandResult result) => Assert.IsTrue(result.Ok, result.Error);

        internal static Simulation Rich(int year = 1960) =>
            new Simulation(new GameSettings { startMoney = 2000000, startYear = year, vehicleBreakdowns = 0, mapSize = 96 }, CargoTests.TestContent());

        /// <summary>The corner of a rectangle of flat grass, with a free tile all round it.</summary>
        internal static TileCoord Open(Simulation simulation, int width, int depth, int fromX = 1)
        {
            var map = simulation.Map;
            for (int y = 1; y + depth < map.Height - 1; y++)
            {
                for (int x = fromX; x + width < map.Width - 1; x++)
                {
                    bool free = true;
                    for (int dy = -1; dy <= depth && free; dy++)
                    {
                        for (int dx = -1; dx <= width && free; dx++)
                        {
                            var t = new TileCoord(x + dx, y + dy);
                            free = map.Contains(t) && map[t] == TileType.Grass;
                        }
                    }
                    if (free) return new TileCoord(x, y);
                }
            }
            Assert.Fail("No open ground that big.");
            return default;
        }

        private static List<TileCoord> Tramway(Simulation simulation, out TileCoord depot)
        {
            var corner = Open(simulation, 12, 2);
            var line = new List<TileCoord>();
            for (int x = 0; x < 12; x++) line.Add(corner.Offset(x, 0));
            foreach (var tile in line) Ok(simulation.BuildTram(tile));
            depot = corner.Offset(0, 1);
            Ok(simulation.BuildTramDepot(depot));
            Ok(simulation.BuildStop(line[2]));
            Ok(simulation.BuildStop(line[10]));
            return line;
        }

        [Test]
        public void ATramRunsOverABridge()
        {
            var simulation = Rich(1965);
            var corner = Open(simulation, 12, 2);
            var line = new List<TileCoord>();
            for (int x = 0; x < 12; x++) line.Add(corner.Offset(x, 0));
            Ok(simulation.BuildBridge(line[4], line[7], true, BridgeKind.Wooden));
            foreach (var tile in new[] { 0, 1, 2, 3, 8, 9, 10, 11 }) Ok(simulation.BuildTram(line[tile]));
            Assert.IsNull(PathFinder.FindTram(simulation.Map, line[2], line[10]));
            Ok(simulation.BuildTram(line[7]));
            Assert.IsTrue(simulation.Map.HasTram(line[4]));
            Ok(simulation.BuildTramDepot(corner.Offset(0, 1)));
            Ok(simulation.BuildStop(line[2]));
            Ok(simulation.BuildStop(line[10]));
            Ok(simulation.BuyTram(simulation.StopAt(line[2]), simulation.StopAt(line[10])));
            var tram = simulation.Trams[0];
            bool arrived = false;
            for (int i = 0; i < 60 && !arrived; i++)
            {
                Run(simulation, 1f);
                tram.GetSegment(out _, out var to, out _);
                arrived = to.X > line[8].X;
            }
            Assert.IsTrue(arrived);
            Assert.IsFalse(simulation.RemoveTram(line[4]).Ok, "The tram uses the bridge.");
            Assert.IsFalse(simulation.RemoveRoad(line[4]).Ok);
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));
        }

        [Test]
        public void TramwayComesAwayWithItsBridge()
        {
            var simulation = Rich(1965);
            var corner = Open(simulation, 8, 1);
            Ok(simulation.BuildBridge(corner.Offset(2, 0), corner.Offset(5, 0), true, BridgeKind.Wooden));
            Ok(simulation.BuildTram(corner.Offset(2, 0)));
            Ok(simulation.RemoveTram(corner.Offset(5, 0)));
            Assert.IsFalse(simulation.Map.HasTram(corner.Offset(2, 0)));
            Ok(simulation.BuildTram(corner.Offset(2, 0)));
            Ok(simulation.RemoveRoad(corner.Offset(2, 0)));
            Assert.IsFalse(simulation.Map.HasTram(corner.Offset(5, 0)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TramwayCrossesARailway(bool road)
        {
            var simulation = Rich(1965);
            var corner = Open(simulation, 7, 5);
            var crossing = corner.Offset(3, 2);
            var line = new List<TileCoord>();
            for (int x = 0; x < 7; x++) line.Add(corner.Offset(x, 2));
            if (road) foreach (var tile in line) Ok(simulation.BuildRoad(tile));
            foreach (var tile in line) if (!tile.Equals(crossing)) Ok(simulation.BuildTram(tile));
            Ok(simulation.BuildRail(corner.Offset(3, 1), TrackPieces.SouthNorth));
            Ok(simulation.BuildRail(corner.Offset(3, 3), TrackPieces.SouthNorth));
            Ok(simulation.BuildRail(crossing, TrackPieces.SouthNorth));
            Ok(simulation.BuildTram(crossing));
            Assert.IsTrue(simulation.Map.IsCrossing(crossing));
            Assert.IsNotNull(PathFinder.FindTram(simulation.Map, line[0], line[6]));
            Assert.IsFalse(simulation.BuildTram(corner.Offset(3, 1)).Ok, "Not along the track.");
            Assert.IsFalse(simulation.BuildStop(crossing).Ok);

            // Either can go first and leaves the other behind.
            Ok(simulation.RemoveTram(crossing));
            Assert.AreEqual(road ? TileType.Road : TileType.Rail, simulation.Map[crossing]);
            Ok(simulation.BuildTram(crossing));
            Ok(simulation.RemoveRail(crossing));
            Assert.AreEqual(road ? TileType.Road : TileType.Tramway, simulation.Map[crossing]);
            Assert.IsTrue(simulation.Map.HasTram(crossing));

            // And track can be laid across tramway that is already there.
            Ok(simulation.BuildRail(crossing, TrackPieces.SouthNorth));
            Assert.IsTrue(simulation.Map.IsCrossing(crossing));
            Assert.IsFalse(simulation.BuildRail(crossing, TrackPieces.WestEast).Ok);
        }

        [Test]
        public void TruckStopsBuiltSideBySideShareTheirCargo()
        {
            var simulation = Rich();
            var corner = Open(simulation, 6, 2);
            for (int x = 0; x < 6; x++) Ok(simulation.BuildRoad(corner.Offset(x, 0)));
            var cargo = simulation.Cargo;
            var first = cargo.AddStation(corner.Offset(1, 0), 4);
            var second = cargo.AddStation(corner.Offset(2, 0), 4);
            first.Supply("coal", 10 * 256);
            second.Join(first);
            Assert.IsTrue(second.SameStationAs(first));
            Assert.AreEqual(10, second.Waiting("coal"));
            Assert.AreEqual(first.Tile, second.Place);
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            SaveTests.AssertSame(simulation, loaded);
            cargo.RemoveStation(first);
            Assert.AreEqual(second.Tile, second.Place);
            Assert.AreEqual(10, second.Waiting("coal"));
        }

        [Test]
        public void ACanalCanBeDugOnBoughtLand()
        {
            var simulation = Rich(1955);
            var (a, _, _) = Canal(simulation);
            var corner = a.Tile.Offset(0, -1);
            simulation.Map[corner] = TileType.Grass;
            Ok(simulation.BuyLand(corner, corner));
            Ok(simulation.BuildCanal(corner));
            Assert.AreEqual(TileType.Water, simulation.Map[corner]);
        }

        [Test]
        public void TramwayAndAirportsGoOnBoughtLand()
        {
            var simulation = Rich(1965);
            var corner = Open(simulation, 4, 5);
            Ok(simulation.BuyLand(corner, corner.Offset(3, 4)));
            double money = simulation.Company.Money;
            Ok(simulation.BuildTram(corner));
            Assert.AreEqual(money - simulation.Settings.tramCost, simulation.Company.Money);
            Ok(simulation.RemoveTram(corner));
            Ok(simulation.BuildAirport(corner.Offset(0, 1), AirportType.Get("heliport")));
            Ok(simulation.BuildCanal(corner.Offset(2, 2)));
        }

        [Test]
        public void AirportNoiseIsLimitedByTownSize()
        {
            var simulation = Rich(1995);
            simulation.Settings.airportNoise = true;
            var town = simulation.Towns[0];
            int allowed = simulation.AllowedNoise(town);
            var international = AirportType.Get("international");
            var near = town.Centre;
            var far = new TileCoord(near.X < 48 ? 88 : 0, near.Y < 48 ? 88 : 0);
            Assert.Greater(simulation.NoiseAt(international, near, town), simulation.NoiseAt(international, far, town));
            Assert.Greater(simulation.NoiseAt(international, near, town), allowed);
            Assert.LessOrEqual(simulation.NoiseAt(AirportType.Get("heliport"), near, town), allowed);
        }

        [Test]
        public void ATruckSlowsOnAClimb()
        {
            var simulation = Rich();
            var corner = Open(simulation, 9, 3);
            var map = simulation.Map;
            for (int x = corner.X + 5; x <= corner.X + 9; x++)
            {
                for (int y = corner.Y; y <= corner.Y + 3; y++) map.SetCornerHeight(x, y, 1);
            }
            var way = new List<TileCoord>();
            for (int x = 0; x < 9; x++) way.Add(corner.Offset(x, 1));
            float Time(IEnumerable<TileCoord> order, bool climbing)
            {
                var path = order.ToList();
                var bus = new Bus(path, _ => null);
                if (climbing) bus.Uphill = (from, to) => map.SurfaceHeight(to.X + 0.5f, to.Y + 0.5f) - map.SurfaceHeight(from.X + 0.5f, from.Y + 0.5f) > 0.25f;
                float seconds = 0f;
                while (bus.Position < path.Count - 1 && seconds < 100f)
                {
                    bus.Tick(0.1f, simulation.Settings, new RoadVehicle.Traffic(), new System.Random(1));
                    seconds += 0.1f;
                }
                return seconds;
            }
            Assert.Greater(Time(way, true), Time(way, false));
        }

        [Test]
        public void BuyingACompanyTakesOverItsTramsAndTramway()
        {
            var simulation = Rich(1965);
            var line = Tramway(simulation, out _);
            Ok(simulation.BuyTram(simulation.StopAt(line[2]), simulation.StopAt(line[10])));
            Ok(simulation.Execute(new FoundCompanyCommand("Buyer")));
            var seller = simulation.Companies[0];
            seller.Computer = true;
            seller.MonthsInTrouble = Simulation.MonthsUntilForSale;
            Ok(simulation.Execute(new BuyCompanyCommand(0) { Company = 1 }));
            Assert.AreEqual(1, simulation.Trams[0].Owner);
            Assert.AreEqual(1, simulation.Map.TramOwnerAt(line[5]));
            Run(simulation, 30f);
        }

        [Test]
        public void TramsAreListedAndClonedLikeOtherRoadVehicles()
        {
            var simulation = Rich(1965);
            var line = Tramway(simulation, out _);
            Ok(simulation.BuyTram(simulation.StopAt(line[2]), simulation.StopAt(line[10])));
            var tram = simulation.Trams[0];
            Assert.Contains(tram, simulation.Vehicles.ToList());
            Assert.AreEqual(VehicleKind.Tram, tram.Kind);
            Ok(simulation.CloneVehicle(tram, true));
            Assert.AreEqual(2, simulation.Trams.Count);
            Assert.AreEqual(0, simulation.Buses.Count(b => b.Owner == tram.Owner && b.Id == simulation.Trams[1].Id));
            Run(simulation, 60f);
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            SaveTests.AssertSame(simulation, loaded);
        }

        [Test]
        public void ATramRunsBetweenTwoStopsOnTramway()
        {
            var simulation = Rich();
            var line = Tramway(simulation, out _);
            var from = simulation.StopAt(line[2]);
            var to = simulation.StopAt(line[10]);
            Assert.IsFalse(simulation.BuyBus(from, to).Ok, "Buses need a road.");
            Ok(simulation.BuyTram(from, to));
            var tram = simulation.Trams[0];
            bool arrived = false;
            for (int i = 0; i < 2000 && !arrived; i++)
            {
                simulation.Step();
                tram.GetSegment(out var from2, out var next, out var fraction);
                arrived = (next.Equals(line[10]) && fraction > 0.99f) || (from2.Equals(line[10]) && fraction < 0.01f);
            }
            Assert.IsTrue(arrived);
            Assert.IsFalse(simulation.RemoveTram(line[5]).Ok);
            Ok(simulation.SellTram());
            Run(simulation, 60f);
            Assert.IsEmpty(simulation.Trams);
        }

        [Test]
        public void TramwayAndRoadShareATile()
        {
            var simulation = Rich();
            var tile = Open(simulation, 2, 1);
            Ok(simulation.BuildRoad(tile));
            Ok(simulation.BuildTram(tile));
            Assert.AreEqual(TileType.Road, simulation.Map[tile]);
            Ok(simulation.RemoveRoad(tile));
            Assert.AreEqual(TileType.Tramway, simulation.Map[tile]);
            Ok(simulation.BuildRoad(tile));
            Ok(simulation.RemoveTram(tile));
            Assert.AreEqual(TileType.Road, simulation.Map[tile]);
        }

        /// <summary>A canal with a dock at each end and a ship depot.</summary>
        internal static (Dock, Dock, TileCoord) Canal(Simulation simulation, int length = 14)
        {
            var corner = Open(simulation, length, 3);
            for (int x = 0; x < length; x++) Ok(simulation.BuildCanal(corner.Offset(x, 1)));
            Ok(simulation.BuildDock(corner.Offset(0, 0)));
            Ok(simulation.BuildDock(corner.Offset(length - 1, 0)));
            var depot = corner.Offset(length / 2, 1);
            Ok(simulation.BuildShipDepot(depot));
            // Two cottages by each dock, so that people can get off there.
            foreach (int x in new[] { 0, 1, length - 2, length - 1 }) simulation.Map[corner.Offset(x, 2)] = TileType.House;
            return (simulation.Docks[0], simulation.Docks[1], depot);
        }

        internal static Ship Sail(Simulation simulation, TileCoord depot, string cargo, params TileCoord[] orders)
        {
            var type = simulation.Settings.ships[cargo == null ? 0 : 1];
            Ok(simulation.BuyShip(depot, type, cargo));
            var ship = simulation.Ships[simulation.Ships.Count - 1];
            foreach (var tile in orders) Ok(simulation.AddShipOrder(ship, tile));
            Ok(simulation.StartStopShip(ship));
            return ship;
        }

        [Test]
        public void AShipCallsAtItsDocksAndStopsInItsDepot()
        {
            var simulation = Rich();
            var (a, b, depot) = Canal(simulation);
            var ship = Sail(simulation, depot, null, a.Tile, b.Tile);
            var visited = new HashSet<TileCoord>();
            for (int i = 0; i < 4000; i++)
            {
                simulation.Step();
                if (ship.State == CraftState.AtStation) visited.Add(ship.Tile);
            }
            CollectionAssert.AreEquivalent(new[] { a.Berth, b.Berth }, visited);
            Assert.IsTrue(a.Served && b.Served);
            Assert.IsFalse(simulation.SellShip(ship).Ok);
            Ok(simulation.SendShipToDepot(ship));
            Run(simulation, 60f);
            Assert.AreEqual(CraftState.InDepot, ship.State);
            Ok(simulation.SellShip(ship));
        }

        [Test]
        public void AFerryIsPaidForThePeopleItCarries()
        {
            var simulation = Rich();
            var (a, b, depot) = Canal(simulation);
            var ship = Sail(simulation, depot, null, a.Tile, b.Tile);
            ship.Orders.All[0].FullLoad = false;
            Run(simulation, 30f);
            // Too few live by these docks to wait for, so people are put there by hand.
            a.Generate(80, 100);
            double before = simulation.Company.ThisYear[FinanceCategory.TransportIncome];
            Run(simulation, 120f);
            Assert.Greater(simulation.Company.ThisYear[FinanceCategory.TransportIncome], before);
        }

        [Test]
        public void ALockTakesShipsUpALevel()
        {
            var simulation = Rich();
            var corner = Open(simulation, 9, 5);
            var map = simulation.Map;
            // A step up along x, between corner + 4 and corner + 5.
            for (int x = corner.X + 5; x <= corner.X + 9; x++)
            {
                for (int y = corner.Y; y <= corner.Y + 5; y++) map.SetCornerHeight(x, y, 1);
            }
            var gate = corner.Offset(4, 2);
            Assert.AreEqual(Slope.AlongX, map.SlopeAt(gate));
            for (int x = 0; x < 9; x++)
            {
                if (x != 4) Ok(simulation.BuildCanal(corner.Offset(x, 2)));
            }
            Assert.IsNull(simulation.FindWaterRoute(corner.Offset(0, 2), corner.Offset(8, 2)));
            Ok(simulation.BuildLock(gate));
            var path = simulation.FindWaterRoute(corner.Offset(0, 2), corner.Offset(8, 2));
            Assert.IsNotNull(path);
            Assert.AreEqual(9, path.Count);
        }

        [Test]
        public void AnOilRigComesWithADock()
        {
            var content = CargoTests.TestContent();
            var list = new List<IndustryType>(content.industries)
            {
                new IndustryType { id = "oil_rig", name = "Oil rig", produces = "coal", unitsPerBatch = 12 },
            };
            content.industries = list.ToArray();
            var simulation = new Simulation(new GameSettings { startMoney = 1000000 }, content);
            // The rig is put in open water by hand, as the industry that will use this comes separately.
            var rig = CargoTests.Named(simulation, "oil_rig").Tile;
            foreach (var next in simulation.Map.Neighbours(rig)) simulation.Map[next] = TileType.Water;
            simulation.Step();
            Assert.AreEqual(1, simulation.Docks.Count);
            Assert.AreEqual(simulation.Docks[0].Tile, simulation.Docks[0].Berth);
            simulation.Step();
            Assert.AreEqual(1, simulation.Docks.Count);
            Assert.IsFalse(simulation.RemoveWaterWork(simulation.Docks[0].Tile).Ok);
        }

        private static Simulation Breaking(int year = 1960) =>
            new Simulation(new GameSettings { startMoney = 2000000, startYear = year, vehicleBreakdowns = 2, serviceIntervalDays = 0, mapSize = 96 }, CargoTests.TestContent());

        [Test]
        public void AShipBreaksDownAndIsPutRightInItsDepot()
        {
            var simulation = Breaking();
            var (a, b, depot) = Canal(simulation);
            var ship = Sail(simulation, depot, null, a.Tile, b.Tile);
            ship.Orders.All[0].FullLoad = ship.Orders.All[1].FullLoad = false;
            bool broke = false;
            for (int i = 0; i < 200000 && !broke; i++)
            {
                simulation.Step();
                broke = ship.BrokenDown;
            }
            Assert.IsTrue(broke);
            float held = ship.Position;
            simulation.Step();
            Assert.AreEqual(held, ship.Position);
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));

            int worn = ship.ReliabilityPercent;
            Run(simulation, 60f);
            Ok(simulation.SendShipToDepot(ship));
            for (int i = 0; i < 200000 && ship.State != CraftState.InDepot; i++) simulation.Step();
            Assert.AreEqual(CraftState.InDepot, ship.State);
            Assert.Greater(ship.ReliabilityPercent, worn);
        }

        [Test]
        public void AFaultyPlaneFliesSlowlyToAHangar()
        {
            var simulation = Breaking(1955);
            var (a, b) = TwoAirports(simulation);
            var plane = Fly(simulation, 0, a.Tile, b.Tile);
            bool broke = false;
            for (int i = 0; i < 400000 && !broke; i++)
            {
                simulation.Step();
                broke = plane.BrokenDown;
            }
            Assert.IsTrue(broke);
            var phases = new HashSet<FlightPhase>();
            for (int i = 0; i < 20000 && plane.BrokenDown; i++)
            {
                simulation.Step();
                phases.Add(plane.Phase);
            }
            Assert.IsFalse(plane.BrokenDown);
            Assert.AreEqual(FlightPhase.Hangar, plane.Phase);
            // It goes back to work by itself.
            Run(simulation, 30f);
            Assert.AreNotEqual(FlightPhase.Hangar, plane.Phase);
        }

        [Test]
        public void ACrashLosesThePlaneAndWhatWasWaiting()
        {
            var simulation = Rich(1955);
            var (a, b) = TwoAirports(simulation);
            var plane = Fly(simulation, 0, a.Tile, b.Tile);
            Run(simulation, 5f);
            a.Generate(50, 100);
            simulation.Crash(plane, a);
            Assert.IsTrue(plane.Crashed);
            Assert.AreEqual(0, a.Waiting);
            Assert.IsFalse(simulation.StartStopAircraft(plane).Ok);
            Assert.IsFalse(simulation.SellAircraft(plane).Ok);
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));
            Run(simulation, 60f);
            Assert.AreEqual(0, simulation.Aircraft.Count);
        }

        [Test]
        public void APassengerAircraftTakesMailAsWell()
        {
            var content = CargoTests.TestContent();
            content.cargo = content.cargo.Append(new CargoType { id = "mail", name = "Mail", basePayment = 4550, fastPeriods = 20, slowPeriods = 90, townHousesNeeded = 4 }).ToArray();
            var simulation = new Simulation(new GameSettings { startMoney = 2000000, startYear = 1955, vehicleBreakdowns = 0, mapSize = 96 },
                content);
            simulation.Settings.neverExpireVehicles = true;
            var (a, b) = TwoAirports(simulation);
            var plane = Fly(simulation, 0, a.Tile, b.Tile);
            var waiting = new System.Collections.Generic.List<CargoPacket>();
            CargoPacket.Add(waiting, 40, a.Tile, 0f);
            a.Cargo.Receive("mail", waiting[0]);
            for (int i = 0; i < 60000 && plane.MailLoad == 0; i++) simulation.Step();
            Assert.Greater(plane.MailLoad, 0);
            SaveTests.AssertSame(simulation, SaveGame.Read(SaveGame.Write(simulation)));
        }

        [Test]
        public void JetsCrashOnShortRunways()
        {
            var simulation = new Simulation(new GameSettings
            {
                startMoney = 20000000, startYear = 1990, vehicleBreakdowns = 0, planeCrashes = 0, mapSize = 96, neverExpireVehicles = true,
            }, CargoTests.TestContent());
            var (a, b) = TwoAirports(simulation, "commuter");
            var jet = simulation.Settings.planes.ToList().FindIndex(p => p.jet);
            var planes = new[] { Fly(simulation, jet, a.Tile, b.Tile), Fly(simulation, jet, b.Tile, a.Tile), Fly(simulation, jet, a.Tile, b.Tile) };
            for (int i = 0; i < 3000000 && !planes.Any(p => p.Crashed); i++) simulation.Step();
            Assert.IsTrue(planes.Any(p => p.Crashed));
        }

        internal static (Airport, Airport) TwoAirports(Simulation simulation, string kind = "small")
        {
            var type = AirportType.Get(kind);
            var first = Open(simulation, type.Width, type.Depth);
            Ok(simulation.BuildAirport(first, type));
            var second = Open(simulation, type.Width, type.Depth, 50);
            Ok(simulation.BuildAirport(second, type));
            return (simulation.Airports[0], simulation.Airports[1]);
        }

        internal static Aircraft Fly(Simulation simulation, int type, params TileCoord[] orders)
        {
            Ok(simulation.BuyAircraft(orders[0], simulation.Settings.planes[type]));
            var plane = simulation.Aircraft[simulation.Aircraft.Count - 1];
            foreach (var tile in orders) Ok(simulation.AddAircraftOrder(plane, tile));
            Ok(simulation.StartStopAircraft(plane));
            return plane;
        }

        [Test]
        public void PlanesShareARunwayAndAreAllServed()
        {
            var simulation = Rich(1955);
            var (a, b) = TwoAirports(simulation);
            var planes = new List<Aircraft>();
            for (int i = 0; i < 4; i++) planes.Add(Fly(simulation, 0, a.Corner.Offset(1, 1), b.Corner.Offset(1, 1)));
            var seen = new Dictionary<Aircraft, HashSet<TileCoord>>();
            foreach (var plane in planes) seen.Add(plane, new HashSet<TileCoord>());
            for (int i = 0; i < 12000; i++)
            {
                simulation.Step();
                foreach (var airport in simulation.Airports)
                {
                    int onRunway = 0;
                    foreach (var plane in planes)
                    {
                        if (plane.OnRunway && plane.At.Equals(airport.Tile)) onRunway++;
                    }
                    Assert.LessOrEqual(onRunway, 1);
                }
                foreach (var plane in planes)
                {
                    if (plane.Phase == FlightPhase.AtGate) seen[plane].Add(plane.At);
                }
            }
            foreach (var plane in planes) Assert.AreEqual(2, seen[plane].Count);
        }

        [Test]
        public void APlaneGoesHomeToItsHangarAndCanBeSold()
        {
            var simulation = Rich(1955);
            var (a, b) = TwoAirports(simulation);
            var plane = Fly(simulation, 0, a.Tile, b.Tile);
            Run(simulation, 20f);
            Assert.IsFalse(simulation.RemoveAirport(b.Corner).Ok && simulation.RemoveAirport(a.Corner).Ok);
            Ok(simulation.SendAircraftToHangar(plane));
            Run(simulation, 200f);
            Assert.AreEqual(CraftState.InDepot, plane.State);
            Ok(simulation.SellAircraft(plane));
        }

        [Test]
        public void OnlyHelicoptersUseAHeliport()
        {
            var simulation = Rich(1965);
            simulation.Settings.neverExpireVehicles = true;
            var (a, _) = TwoAirports(simulation, "city");
            var pad = Open(simulation, 1, 1, 20);
            Ok(simulation.BuildAirport(pad, AirportType.Get("heliport")));
            Ok(simulation.BuyAircraft(a.Tile, simulation.Settings.planes[0]));
            Assert.IsFalse(simulation.AddAircraftOrder(simulation.Aircraft[0], pad).Ok);
            var helicopter = Fly(simulation, System.Array.FindIndex(simulation.Settings.planes, p => p.helicopter), a.Tile);
            Ok(simulation.AddAircraftOrder(helicopter, pad));
            bool landed = false;
            for (int i = 0; i < 4000; i++)
            {
                simulation.Step();
                landed |= helicopter.Phase == FlightPhase.AtGate && helicopter.At.Equals(pad);
            }
            Assert.IsTrue(landed);
        }

        [Test]
        public void ATownTakesOnlyTwoAirports()
        {
            var simulation = Rich(1955);
            var type = AirportType.Get("small");
            for (int y = 1; y < 90; y++)
            {
                for (int x = 1; x < 90; x++) simulation.BuildAirport(new TileCoord(x, y), type);
            }
            foreach (var town in simulation.Towns)
            {
                int count = 0;
                foreach (var airport in simulation.Airports)
                {
                    if (airport.Town == town) count++;
                }
                Assert.LessOrEqual(count, 2);
            }
            Assert.Greater(simulation.Airports.Count, 0);
        }

        [Test]
        public void EverythingSurvivesALoad()
        {
            var simulation = Rich(1965);
            var line = Tramway(simulation, out _);
            Ok(simulation.BuyTram(simulation.StopAt(line[2]), simulation.StopAt(line[10])));
            var (a, b, depot) = Canal(simulation, 10);
            Ok(simulation.BuildBuoy(a.Berth.Offset(3, 0)));
            Sail(simulation, depot, null, a.Tile, a.Berth.Offset(3, 0), b.Tile);
            Sail(simulation, depot, "coal", a.Tile, b.Tile);
            var (c, d) = TwoAirports(simulation, "city");
            Fly(simulation, 3, c.Tile, d.Tile);
            Fly(simulation, 2, c.Tile, d.Tile);
            Run(simulation, 37f);
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            SaveTests.AssertSame(simulation, loaded);
            Run(simulation, 150f);
            Run(loaded, 150f);
            SaveTests.AssertSame(simulation, loaded);
        }
    }
}
