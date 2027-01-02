using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class SaveTests
    {
        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        [Test]
        public void StatuesAndAngryTownsSurviveSaving()
        {
            var simulation = new Simulation(new GameSettings(), CargoTests.TestContent());
            var town = simulation.Towns[0];
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            ((bool[])typeof(Town).GetField("statues", flags).GetValue(town))[0] = true;
            ((int[])typeof(Town).GetField("unwanted", flags).GetValue(town))[0] = 4;

            var loaded = SaveGame.Read(SaveGame.Write(simulation)).Towns[0];
            Assert.IsTrue(loaded.HasStatue(0));
            Assert.AreEqual(4, loaded.UnwantedMonths(0));
        }

        /// <summary>
        /// Computers in a network game compare saves, so one that joined from a save has to list
        /// things in the same order as the host, also after more has been built and removed.
        /// </summary>
        [Test]
        public void AJoinedGameStaysTheSameAfterRemovingAndBuilding()
        {
            var host = Busy();
            var depot = host.Depots.Keys.First();
            var spare = new List<TileCoord>();
            for (int y = 1; y < host.Map.Height - 1 && spare.Count < 3; y++)
            {
                for (int x = 1; x < host.Map.Width - 1 && spare.Count < 3; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (host.Map[tile] == TileType.Grass && host.Map.IsFlat(tile) && tile.ManhattanDistance(depot) > 3) spare.Add(tile);
                }
            }
            Assert.IsTrue(host.BuildDepot(spare[0]).Ok);
            Assert.IsTrue(host.BuildDepot(spare[1]).Ok);
            Assert.IsTrue(host.Execute(new RemoveRailCommand(spare[0])).Ok);

            var joined = SaveGame.Read(SaveGame.Write(host));
            Assert.IsTrue(host.BuildDepot(spare[2]).Ok);
            Assert.IsTrue(joined.BuildDepot(spare[2]).Ok);
            Assert.AreEqual(StateHash.Of(host), StateHash.Of(joined));
        }

        /// <summary>A game with a bit of everything going on: buses, trucks, trains, signals and breakdowns.</summary>
        internal static Simulation Busy(bool destinations = false)
        {
            var settings = new GameSettings { passengerDestinations = destinations, mailDestinations = destinations, cargoDestinations = destinations, startMoney = 1000000, vehicleBreakdowns = 2, serviceIntervalDays = 30 };
            var simulation = new Simulation(settings, CargoTests.TestContent());

            var (from, to) = CargoTests.Connect(simulation, CargoTests.Named(simulation, "mine"), CargoTests.Named(simulation, "plant"));
            Assert.IsTrue(simulation.BuyTruck(from, to, true).Ok);
            Assert.IsTrue(simulation.BuyTruck(from, to).Ok);
            Assert.IsTrue(simulation.BuyBus(simulation.Stops[0], simulation.Stops[1]).Ok);

            var line = TrainTests.Line(simulation, 14);
            var depot = line[0].Offset(-1, 0);
            // Three clicks: one-way, one-way the other way, then two-way.
            for (int i = 0; i < 3; i++) Assert.IsTrue(simulation.BuildSignal(line[6]).Ok);
            var train = TrainTests.Start(simulation, depot, line[13], line[0]);
            train.Orders.All[0].FullLoad = true;
            TrainTests.Start(simulation, depot, line[13], depot);
            Assert.IsTrue(simulation.Borrow().Ok);
            return simulation;
        }

        [Test]
        public void TrucksAndTrainsStillEarnWhenCargoChoosesDestinations()
        {
            var original = Busy(true);
            Run(original, 600f);
            Assert.Greater(original.Company.TotalEarned, 0);
            var loaded = SaveGame.Read(SaveGame.Write(original));
            Run(original, 600f);
            Run(loaded, 600f);
            AssertSame(original, loaded);
        }

        [Test]
        public void ALoadedGameIsTheSameAsTheSavedOne()
        {
            var original = Busy();
            foreach (float seconds in new[] { 0f, 3f, 45f, 400f, 1500f })
            {
                Run(original, seconds);
                var loaded = SaveGame.Read(SaveGame.Write(original));
                AssertSame(original, loaded);
            }
        }

        [Test]
        public void ALoadedGameCarriesOnExactlyAsTheSavedOneWould()
        {
            var original = Busy();
            Run(original, 100f);
            var loaded = SaveGame.Read(SaveGame.Write(original));
            // Long enough for breakdowns, servicing, industry changes and several new years.
            for (int i = 0; i < 6; i++)
            {
                Run(original, 600f);
                Run(loaded, 600f);
                AssertSame(original, loaded);
            }
            Assert.Greater(original.Company.TotalEarned, 1000);
            Assert.AreEqual(2, original.Trains.Count);
        }

        [Test]
        public void ATrainSentToADepotAndAVehicleBeingSoldSurviveALoad()
        {
            var original = Busy();
            Run(original, 60f);
            Assert.IsTrue(original.SellBus().Ok);
            Assert.IsTrue(original.SellTruck().Ok);
            var sent = original.SendToDepot(original.Trains[0]);
            Assert.IsTrue(sent.Ok, sent.Error);
            Run(original, 1f);
            var loaded = SaveGame.Read(SaveGame.Write(original));
            Run(original, 200f);
            Run(loaded, 200f);
            AssertSame(original, loaded);
        }

        [Test]
        public void HillsBridgesAndTunnelsSurviveALoadWithATrainOnThem()
        {
            var settings = new GameSettings { startMoney = 1000000, hillHeight = 4 };
            var simulation = new Simulation(settings);
            var line = FlatLine(simulation, 14);
            Assert.IsTrue(simulation.BuildRailLine(line).Ok);
            Assert.IsTrue(simulation.BuildDepot(line[0].Offset(-1, 0)).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[0], line[1]).Ok);
            Assert.IsTrue(simulation.BuildRailStation(line[12], line[13]).Ok);
            // A bridge in the middle of the line.
            for (int x = 5; x <= 8; x++) Assert.IsTrue(simulation.RemoveRail(line[x]).Ok);
            var bridged = simulation.BuildBridge(line[5], line[8], false);
            Assert.IsTrue(bridged.Ok, bridged.Error);
            var train = TrainTests.Start(simulation, line[0].Offset(-1, 0), line[13], line[0]);

            bool onBridge = false;
            for (int i = 0; i < 3000 && !onBridge; i++)
            {
                simulation.Step();
                onBridge = train.GetCar(0, out var leg, out _) && leg.Span != null;
            }
            Assert.IsTrue(onBridge, "The train never got onto the bridge.");

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            AssertSame(simulation, loaded);
            Run(simulation, 200f);
            Run(loaded, 200f);
            AssertSame(simulation, loaded);
        }

        [Test]
        public void WideCurvesSurviveALoadAndStillComeUpWhole()
        {
            var simulation = new Simulation(new GameSettings { startMoney = 1000000 });
            var start = FlatSquare(simulation, 5);
            var built = simulation.BuildCurve(start, Side.East, true, 5);
            Assert.IsTrue(built.Ok, built.Error);

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            AssertSame(simulation, loaded);
            Assert.AreEqual(1, loaded.Curves.Count);
            Assert.IsTrue(simulation.RemoveRail(start).Ok);
            Assert.IsTrue(loaded.RemoveRail(start).Ok);
            Assert.AreEqual(0, loaded.Curves.Count);
            AssertSame(simulation, loaded);
        }

        /// <summary>The south west corner of an open flat square.</summary>
        private static TileCoord FlatSquare(Simulation simulation, int size)
        {
            var map = simulation.Map;
            var offsets = Enumerable.Range(0, size * size).Select(i => new TileCoord(i % size, i / size)).ToList();
            for (int y = 0; y + size < map.Height; y++)
            {
                for (int x = 0; x + size < map.Width; x++)
                {
                    var corner = new TileCoord(x, y);
                    if (offsets.All(o => map[corner.Offset(o.X, o.Y)] == TileType.Grass && map.IsFlat(corner.Offset(o.X, o.Y)))) return corner;
                }
            }
            Assert.Fail("No flat ground.");
            return default;
        }

        /// <summary>A row of flat open tiles, with one more before it for a depot.</summary>
        private static List<TileCoord> FlatLine(Simulation simulation, int length)
        {
            var map = simulation.Map;
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x + length < map.Width; x++)
                {
                    var row = Enumerable.Range(x, length + 1).Select(at => new TileCoord(at, y)).ToList();
                    if (row.All(t => map[t] == TileType.Grass && map.IsFlat(t) && map.TileHeight(t) == map.TileHeight(row[0])))
                    {
                        return row.Skip(1).ToList();
                    }
                }
            }
            Assert.Fail("No flat ground.");
            return null;
        }

        [Test]
        public void SettingsAndContentComeFromTheSave()
        {
            var content = CargoTests.TestContent();
            content.cargo[0].name = "Black coal \"A\\B\" åäö\n";
            var simulation = new Simulation(new GameSettings { seed = 5, stopCost = 1234, tramTilesPerSecond = 1.3f }, content);
            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(1234, loaded.Settings.stopCost);
            Assert.AreEqual(1.3f, loaded.Settings.tramTilesPerSecond);
            Assert.AreEqual(content.cargo[0].name, loaded.Cargo.Content.cargo[0].name);
        }

        [Test]
        public void SomethingThatIsNotASaveIsRefusedWithAMessage()
        {
            Assert.Throws<SaveException>(() => SaveGame.Read(new byte[0]));
            Assert.Throws<SaveException>(() => SaveGame.Read(new byte[] { 1, 2, 3, 4, 5 }));
            var save = SaveGame.Write(new Simulation(new GameSettings()));
            Assert.Throws<SaveException>(() => SaveGame.Read(save.Take(save.Length / 2).ToArray()));
            var newer = Assert.Throws<SaveException>(() => SaveGame.Read(Pack("{\"format\":\"UnityTTD save\",\"version\":999}")));
            StringAssert.Contains("newer version", newer.Message);
            Assert.Throws<SaveException>(() => SaveGame.Read(Pack("{\"format\":\"UnityTTD save\",\"version\":1,\"game\":{}}")));
        }

        [Test]
        public void SlotsSaveListLoadAndDelete()
        {
            var folder = Path.Combine(Path.GetTempPath(), "uttd-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var slots = new SaveSlots(folder);
                Assert.IsEmpty(slots.List());
                var simulation = new Simulation(new GameSettings());
                var name = SaveSlots.DefaultName(simulation);
                Assert.AreEqual("1 Jan 1950", name);
                slots.Save(name, simulation);
                Run(simulation, 10f);
                slots.Save(name, simulation);
                Assert.AreEqual(1, slots.List().Count);
                Assert.AreEqual(name, slots.List()[0].Name);
                Assert.IsTrue(slots.Exists(name));
                AssertSame(simulation, slots.Load(name));
                slots.Delete(name);
                Assert.IsEmpty(slots.List());
                Assert.Throws<SaveException>(() => slots.Load(name));
                Assert.Throws<SaveException>(() => slots.Save("../outside", simulation));
                Assert.Throws<SaveException>(() => slots.Save(" ", simulation));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        private static byte[] Pack(string text)
        {
            using (var packed = new MemoryStream())
            {
                using (var zip = new System.IO.Compression.GZipStream(packed, System.IO.Compression.CompressionMode.Compress, true))
                {
                    var bytes = System.Text.Encoding.UTF8.GetBytes(text);
                    zip.Write(bytes, 0, bytes.Length);
                }
                return packed.ToArray();
            }
        }

        // Every field of every class the game is made of, as "saved or worked out on load".
        // If this list is out of date, a new field is probably missing from SaveState.cs: save it
        // there, then name it here. Classes of plain public fields are saved without help.
        private static readonly Dictionary<string, string> Accounted = new Dictionary<string, string>
        {
            { "Simulation", "Settings Map companies acting nextVehicleId Calendar Towns Cargo stops buses roadDepots breakdownRandom railStations trains loose depots signals secondSignals truckStops trucks wantedIndustries builder curves townRoads changedTiles changedWoods growth signalledSpans semaphoreSpans railWaypoints roadWaypoints groups replaceRules subsidies news cargoNewsSeen NewsPosted visited management trams tramDepots docks shipDepots buoys ships airports aircraft Economy disasterRandom daysToDisaster goalStates rivalRandom rivalPlans signs routingRandom routes submarines townSquares townsIndexed houseCounts housesInReach townTotals stationSquares countedFor stationsByTown planOpen planNodes planBest steppingTowns housesChanged offers passedOver lowLand untilFlood Networked landscape scripts blasts Paid BlastsMade LastBlast sights lastCalls legs placeNames waypointNameTiles nextRivalDay Timings traffic curveNodes" },
            { "HouseCount", "Town Finished Population Mail InReach" },
            { "TownTotals", "Population Mail Tiles" },
            { "ModelOffer", "Model Company DaysLeft Accepted Asked" },
            { "GameMap", "houseYears BuildYear Width Height houseTiles trackTiles buildingCorners tiles track owner roadOwner changedTiles changedWoods onlyWoodsChange heights layers spans ends railTypes oneWay tram canal tramOwner foundations ramps roadWorks buildings bays cover saplings freeTrack freeRoad roadRoutes changedHouses species StopPenalty" },
            { "Building", "Tile Kind Width Depth Rebuilt Age" },
            { "Submarine", "From To Progress HeadingX HeadingY DaysLeft Big" },
            { "Span", "A B Tunnel Road Water Level Bridge" },
            { "RivalAttempt", "Company Kind First Second Left Tried" },
            { "FreeTrack", "Tile Piece A B HeightA HeightB RailType Owner Signal" },
            { "TrackCurve", "Legs Size Heading Left Added SBend Straight" },
            { "Calendar", "stepsPerDay stepsToday Date EconomyDate carry" },
            { "Company", "Id Name years Money Loan TotalEarned TotalSpent MonthsInTrouble QuarterIncome QuarterRunning QuarterDelivered history Autorenew Computer Closed Colour Headquarters HeadquartersLevel FoundedAs Manager face secondColour liveries QuarterCargo RenewMonthsBefore RenewMoney ReplaceKeepLength" },
            { "Bus", "pace pullingAway Uphill stopAt aboard untilLoad age transferred Type path phase calling leaving servicing replan blocked retry upkeep daysOwned Id Owner Value TileClosed Route IsRoadDepot Condition Position Stopped Orders Number GroupId ProfitThisYear ProfitLastYear Delivered JustServiced SpeedLimit PlanCall Halted StoppingAtDepot FeederCredit passing CallsAt FindNearestDepot OpenToPass Over Ground speedNow passingLeft passingId NoDepotDay bay bayFor FreeStop square turn" },
            { "Tram", "pace pullingAway Uphill stopAt aboard untilLoad age transferred Type path phase calling leaving servicing replan blocked retry upkeep daysOwned Id Owner Value TileClosed Route IsRoadDepot Condition Position Stopped Orders Number GroupId ProfitThisYear ProfitLastYear Delivered JustServiced SpeedLimit PlanCall Halted StoppingAtDepot FeederCredit passing CallsAt FindNearestDepot OpenToPass Over Ground speedNow passingLeft passingId NoDepotDay bay bayFor FreeStop square turn" },
            { "Truck", "pace pullingAway Uphill cargo aboard untilSlice ageSeconds unloading transferred daySeconds CargoId Type path phase calling leaving servicing replan blocked retry upkeep daysOwned Id Owner Value TileClosed Route IsRoadDepot Condition Position Stopped Orders Number GroupId ProfitThisYear ProfitLastYear Delivered JustServiced RefitTo SpeedLimit PlanCall Halted StoppingAtDepot FeederCredit passing CallsAt FindNearestDepot OpenToPass Over Ground speedNow passingLeft passingId NoDepotDay bay bayFor FreeStop square turn" },
            { "Upkeep", "reliability daysSinceService breakdownRisk dayTimer untilBreakdown repairTime brokenFor Name Interval best fresh Lost NewlyParked LostTold AgeStageTold OrderFaultTold breakdowns IntervalIsPercent" },
            { "CargoPacket", "Units Origin Seconds Bound Destination FeederShare" },
            { "Train", "Id Owner Path Head Age UntilLoad Riding Transferred Upkeep Pace Forced Reckless Servicing Wreck HeadingToDepot Engine LeadPrice wagons Orders State Started Depot Number GroupId ProfitThisYear ProfitLastYear yearSeconds EngineMail CalledAt OnTheWayCall LeadFlipped StuckSeconds BackingOff Held" },
            { "Wagon", "CargoId Engine Price Age Aboard Unloading Transferred Flipped" },
            { "VehicleGroup", "Id Owner Kind Name ParentId KeepLength Protected Colour SecondColour" },
            { "ReplaceRule", "Owner From To GroupId" },
            { "Subsidy", "Cargo From To MonthsLeft Winner" },
            { "NewsItem", "Date Kind Text Tile Company" },
            { "QuarterStats", "Year Quarter Income OperatingProfit Delivered CompanyValue CargoTypes Score" },
            { "OrderList", "orders Index LateSeconds elapsed autofill atPlace nearest startPending startIn Unbunching UnbunchDay RoundTripDays UnbunchSettled" },
            { "Order", "Tile Kind Load Unload Depot Variable Compare Value JumpTo WaitDays TravelDays Nearest Refit CallsOnTheWay StopAt SpeedLimit" },
            { "Ship", "Upkeep Id Owner Path Position Retry Type CargoId Orders State Started HeadingToDepot Depot Price Value Hold Age UntilSlice DaysOwned Number GroupId ProfitThisYear ProfitLastYear Servicing Delivered transferred MailHold mailTransferred FeederCredit" },
            { "Aircraft", "Wreck Upkeep Phase X Y Altitude HeadingX HeadingY At Gate OnRunway Circle Id Owner Type CargoId Orders State Started HeadingToDepot Depot Price Value Hold Age UntilSlice DaysOwned Number GroupId ProfitThisYear ProfitLastYear Servicing Delivered transferred MailHold mailTransferred FeederCredit Runway" },
            { "Dock", "queue Town Tile Owner Cargo Corner Width Depth catchment Berth" },
            { "Airport", "queue Town Tile Owner Cargo Corner Width Depth catchment Type ClosedDays Closed" },
            { "AirportType", "Id Name Width Depth FromYear ToYear Catchment Gates" },
            { "Sign", "Id Owner Tile Text" },
            { "YearlyFinances", "amounts Year fares running" },
            { "Town", "Figures TravelWeight MailWeight Name Centre Houses ratings Growing Progress RebuildIn statues unwanted FundedMonths Supplied RoadWorkMonths ExclusiveMonths ExclusiveCompany Population City Layout" },
            { "BusStop", "queue Town Tile Owner" },
            { "RailStation", "queue Town Tile Owner platformLength levels minX minY maxX maxY Cargo TilesChanged" },
            { "Queue", "Waiting SincePickup SinceRating VehicleAgeYears VehicleSpeed Rating Served Transfers Name NamePlace History ByShip" },
            { "CargoNetwork", "settings OriginalChanges RatingBonus industries industryTiles IndustryChanges stations housesNear random untilProduction ratingSeconds untilRating monthSeconds untilMonth months news closed Content InRecession TownSupplied MayReceive MovedIn HouseAccepts HouseSends closing HousesSent HouseCarried Headquarters HeadquartersAccepts about TownNear Announced" },
            { "Industry", "delivered madeThisMonth sentThisMonth monthsIdle Transported Type Tile Cells Width Depth Rate Received wreckedMonths Closing left leftAlso Figures" },
            { "CargoStation", "shared Tile Reach Low High MayLoad" },
            { "Shared", "Goods Parts PeriodsSinceUnload Name NamePlace Accepted" },
            { "Goods", "Waiting Fraction AgeSeconds Rating Served PeriodsSincePickup VehicleAgeYears VehicleSpeed Transfers History ByShip" },
            { "Economy", "random fluct PriceFactor PaymentFactor" },
            { "TruckStop", "Tile Cargo Owner" },
            { "GameRandom", "State" },
            { "MonthLog", "running months" },
        };

        internal static void AssertSame(Simulation original, Simulation loaded) =>
            Compare(original, loaded, "game", new Dictionary<object, object>(new ByReference()));

        private sealed class ByReference : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object value) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
        }

        /// <summary>
        /// Walks both games side by side, private fields and all. Things that are one object in the
        /// original must be one object in the copy, such as the people shared by two joined stops.
        /// </summary>
        private static void Compare(object a, object b, string path, Dictionary<object, object> seen)
        {
            // Vehicles are told about level crossings on their first step.
            if (a is Delegate || b is Delegate) return;
            // What the view has yet to redraw. A loaded game is drawn whole.
            if (path.EndsWith(".changedTiles") || path.EndsWith(".changedWoods")) return;
            // Explosions the view has yet to show.
            if (path == "game.blasts" || path == "game.sights" || path == "game.BlastsMade" || path == "game.LastBlast") return;
            // Route maps are drawn afresh each step.
            if (path == "game.routes") return;
            // Worked out from the towns when first asked for.
            if (path == "game.townSquares" || path == "game.townsIndexed") return;
            // Houses the game has yet to count again, and what it looks them up by when it does.
            // What was counted is compared: the houses in reach and each town's totals.
            if (path.EndsWith(".changedHouses")) return;
            if (path == "game.houseCounts" || path == "game.stationSquares" || path == "game.countedFor") return;
            // Kept only so that the next route search need not make them afresh.
            if (path == "game.planOpen" || path == "game.planNodes" || path == "game.planBest") return;
            // Counted only for the sum shown on the map, which starts again with a loaded game.
            if (path.EndsWith(".HandedOnTotal")) return;
            // Where the road vehicles are on the map, filled afresh in each step before it is read.
            if (path == "game.traffic" || path == "game.curveNodes" || path.EndsWith(".square") || path.EndsWith(".turn")) return;
            // Only tells the view that industries need drawing again.
            if (path.EndsWith(".IndustryChanges")) return;
            if (a == null || b == null)
            {
                Assert.IsTrue(a == null && b == null, $"{path}: {a ?? "null"} became {b ?? "null"}");
                return;
            }

            var type = a.GetType();
            Assert.AreEqual(type, b.GetType(), path);
            if (type.IsPrimitive || type.IsEnum || a is string || a is DateTime || a is decimal)
            {
                Assert.AreEqual(a, b, path);
                return;
            }

            if (!type.IsValueType)
            {
                if (seen.TryGetValue(a, out var partner))
                {
                    Assert.AreSame(partner, b, $"{path} is shared in the original but not in the copy");
                    return;
                }
                seen.Add(a, b);
            }

            if (a is HashSet<(TileCoord, TrackPieces)> laid)
            {
                Assert.IsTrue(laid.SetEquals((HashSet<(TileCoord, TrackPieces)>)b), path);
                return;
            }

            if (a is HashSet<TileCoord> set)
            {
                Assert.IsTrue(set.SetEquals((HashSet<TileCoord>)b), path);
                return;
            }

            if (a is IEnumerable items)
            {
                var left = items.Cast<object>().ToList();
                var right = ((IEnumerable)b).Cast<object>().ToList();
                // Looked up by tile only; their order depends on what has been removed.
                if (path.EndsWith(".ends") || path.EndsWith(".layers") || path.EndsWith(".townRoads") || path.EndsWith(".oneWay") || path.EndsWith(".bays"))
                {
                    left = left.OrderBy(Key).ToList();
                    right = right.OrderBy(Key).ToList();
                }
                Assert.AreEqual(left.Count, right.Count, $"{path} count");
                for (int i = 0; i < left.Count; i++) Compare(left[i], right[i], $"{path}[{i}]", seen);
                return;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
            {
                Compare(type.GetProperty("Key").GetValue(a), type.GetProperty("Key").GetValue(b), path + ".Key", seen);
                Compare(type.GetProperty("Value").GetValue(a), type.GetProperty("Value").GetValue(b), path + ".Value", seen);
                return;
            }

            var fields = new List<FieldInfo>();
            if (type.Name == "GameRandom")
            {
                // Its base class is System.Random, whose insides are not used.
                Assert.AreEqual(type.GetProperty("State").GetValue(a), type.GetProperty("State").GetValue(b), path);
                return;
            }
            for (var level = type; level != null && level != typeof(object) && level != typeof(ValueType); level = level.BaseType)
            {
                fields.AddRange(level.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
            }

            bool plainData = type == typeof(GameSettings) || type == typeof(Content) || type == typeof(CargoType)
                || type == typeof(IndustryType) || type == typeof(EngineType) || type == typeof(RoadVehicleType) || type == typeof(CraftType) || type == typeof(Goal);
            bool smallValue = type == typeof(TileCoord) || type == typeof(Signal) || type == typeof(RailLeg)
                || type == typeof(TileLayer) || type == typeof(SubsidyPlace) || type.Name.StartsWith("ValueTuple`");
            if (plainData)
            {
                Assert.IsTrue(fields.All(f => f.IsPublic), $"{type.Name} is saved by its public fields, but has a private one.");
            }
            else if (!smallValue)
            {
                Assert.IsTrue(Accounted.TryGetValue(type.Name, out var names), $"{type.Name} is new: save it in SaveState.cs and list it here.");
                var unlisted = fields.Select(Name).Except(names.Split(' ')).Where(n => n != "HandedOnTotal").ToList();
                Assert.IsEmpty(unlisted, $"New in {type.Name}: {string.Join(", ", unlisted)}. Save it in SaveState.cs and list it here.");
            }

            foreach (var field in fields) Compare(field.GetValue(a), field.GetValue(b), $"{path}.{Name(field)}", seen);
        }

        private static string Key(object pair) => pair.GetType().GetProperty("Key").GetValue(pair).ToString();

        private static string Name(FieldInfo field) =>
            field.Name.StartsWith("<") ? field.Name.Substring(1, field.Name.IndexOf('>') - 1) : field.Name;
    }
}
