using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Ties the modules together and advances them in fixed steps.</summary>
    public partial class Simulation
    {
        public const float StepSeconds = 0.05f;

        public GameSettings Settings { get; }
        public GameMap Map { get; }
        public Calendar Calendar { get; private set; }
        public IReadOnlyList<Town> Towns { get; }
        public IReadOnlyList<BusStop> Stops => stops;
        public IReadOnlyList<Bus> Buses => buses;

        private readonly List<BusStop> stops = new List<BusStop>();
        private readonly List<Bus> buses = new List<Bus>();
        /// <summary>
        /// A new game. From a heightmap, the land follows the picture and there is no starting road
        /// or bus; otherwise the map is made from the settings' map number.
        /// </summary>
        public Simulation(GameSettings settings, Content content = null, Heightmap heightmap = null)
        {
            Settings = settings;
            breakdownRandom = new GameRandom(unchecked(settings.seed * 101 + 11));
            var random = new Random(settings.seed);
            int Side(int wanted) => Math.Max(32, Math.Min(GameMap.MaxSide, wanted));
            Map = new GameMap(Side(settings.mapSize), Side(settings.mapHeight > 0 ? settings.mapHeight : settings.mapSize));
            Map.BuildYear = settings.startYear;
            Calendar = new Calendar(settings.startYear, settings.daySeconds);
            acting = AddCompany("Company 1");

            // The two first towns stand by the middle of the map, however large it is.
            var (origin, span) = MapGenerator.TownArea(Map);
            var westCentre = origin.Offset(span.X / 5, span.Y / 3);
            var eastCentre = origin.Offset(span.X * 4 / 5, span.Y / 2);
            if (heightmap == null && settings.seaPercent > 0)
            {
                int edges = MapGenerator.SeaEdges(settings.seed, settings.seaCoasts, settings.waterEdges);
                MapGenerator.AddSeaByLevel(Map, settings.seed, settings.seaPercent, edges, westCentre, eastCentre);
            }
            else if (heightmap == null)
            {
                MapGenerator.AddSea(Map, settings.seed, settings.seaCoasts, settings.waterEdges, westCentre, eastCentre);
                if (settings.NaturalLand) MapGenerator.AddRaggedLake(Map, settings.seed);
                else MapGenerator.AddLake(Map, random);
            }
            else
            {
                heightmap.Shape(Map, settings.hillHeight, settings.heightmapTurn);
                westCentre = MapGenerator.LevelTownSite(Map, westCentre);
                eastCentre = MapGenerator.LevelTownSite(Map, eastCentre, westCentre);
            }
            bool ranges = heightmap == null && settings.mountainRanges > 0;
            int peak = ranges ? MapGenerator.PeakHeight(Map.ShorterSide, settings.hillHeight) : 0;
            var fjords = heightmap != null ? null : MapGenerator.AddFjordsAndIslands(Map, settings.seed, settings.fjords, westCentre, eastCentre);
            if (heightmap == null) MapGenerator.AddLargeLakes(Map, settings.seed, settings.largeLakes, westCentre, eastCentre);
            var valleys = heightmap == null ? MapGenerator.AddGreatRivers(Map, settings.seed, settings.valleys, westCentre, eastCentre) : null;
            if (ranges) MapGenerator.ShapeRanges(Map, settings, westCentre, eastCentre, fjords, valleys);
            var west = MapGenerator.AddTown(Map, random, "Westby", westCentre, settings.housesPerTown);
            var east = MapGenerator.AddTown(Map, random, "Eastholm", eastCentre, settings.housesPerTown);
            var towns = new List<Town> { west, east };
            Towns = towns;
            management = ManagementRandom(settings.seed);
            if (settings.townNames != "english")
            {
                // Dice of their own, so that the choice of language leaves the map as it was.
                var naming = new Random(unchecked(settings.seed * 61 + 7));
                west.Name = TownNames.Pick(towns, naming.Next, settings.townNames);
                east.Name = TownNames.Pick(towns, naming.Next, settings.townNames);
            }

            if (heightmap != null)
            {
                MapGenerator.AddMoreTowns(Map, settings, towns, level: true);
                CreateIndustries(content);
                MapGenerator.AddTrees(Map, random);
                MapGenerator.AddRivers(Map, settings.seed, settings.rivers);
                CreateZonedIndustries();
            }
            else
            {
                var road = settings.emptyStart ? null : PathFinder.Find(Map, west.Centre, east.Centre,
                    t => Map[t] != TileType.Water && Map[t] != TileType.House && (!ranges || Map.IsFlat(t)));
                if (road != null) foreach (var tile in road) Map[tile] = TileType.Road;
                else if (!settings.emptyStart) throw new InvalidOperationException("No road can be built between the towns.");
                MapGenerator.AddMoreTowns(Map, settings, towns, level: false, peak: peak);
                CreateIndustries(content);
                if (!settings.editing && road != null) AddStartingRoadDepot(road);
                if (settings.forests <= 0) MapGenerator.AddTrees(Map, random);
                if (!ranges) MapGenerator.AddHills(Map, settings.seed, settings.hillHeight, settings.smoothness, settings.variety);
                if (settings.forests > 0) MapGenerator.AddForests(Map, settings.seed, settings.forests, TreeLine);
                MapGenerator.AddRivers(Map, settings.seed, settings.rivers, peak, settings.roughAndRocks, settings.NaturalLand);
                CreateZonedIndustries();

                if (!settings.editing && road != null)
                {
                    var westStop = AddStop(road.Find(t => Map.IsStraightRoad(t)));
                    var eastStop = AddStop(road.FindLast(t => Map.IsStraightRoad(t)));
                    var route = PathFinder.FindRoad(Map, westStop.Tile, eastStop.Tile);
                    route.Reverse();
                    var first = NewestRoadType() ?? SameShape("", 1);
                    var bus = new Bus(route, StopAt) { Type = first, Id = nextVehicleId++, Number = 1 };
                    bus.Orders.Add(new Order(westStop.Tile));
                    bus.Orders.Add(new Order(eastStop.Tile));
                    bus.StartAtStop(route);
                    Connect(bus);
                    buses.Add(bus);
                }
            }
            StartTowns();
            if (ranges && settings.roughAndRocks) MapGenerator.AddRockyTops(Map, settings.seed, peak);
            if (heightmap == null && (settings.climate == "temperate" || settings.climate == "arctic"))
            {
                int below = settings.climate == "arctic" ? SnowLine : ranges ? TreeLine : GameMap.MaxHeight + 1;
                MapGenerator.AddBogsAndHeath(Map, settings.seed, settings.moors, settings.heaths, below);
            }
            StartLandscape();
            StartEconomy();
            SetWires();
            StartDisasters();
            StartGoals();
            StartRivals();
            routingRandom = new GameRandom(unchecked(settings.seed * 149 + 31));
            StartScripts();
        }

        public void Step()
        {
            // Time stands still in the scenario editor.
            if (Editing) return;
            long started = Timings == null ? 0 : FrameTimings.Now, mark = started;
            routes.Clear();
            TopUpSandbox();
            var shown = Calendar.Date;
            if (Calendar.Step(Settings.timeInMinutes ? Settings.minutesPerYear : -1))
            {
                foreach (var vehicle in RoadVehicles) vehicle.AgeOneDay();
                foreach (var ship in ships) ship.AgeOneDay();
                foreach (var plane in aircraft) plane.AgeOneDay();
                foreach (var vehicle in Vehicles) ((IHasOrders)vehicle).Orders.DayPassed();
                if (Calendar.Date != shown) Map.BuildYear = Calendar.Date.Year;
                if (Calendar.EconomyDate.Day == 1)
                {
                    StartMonth();
                    MonthlyManagement();
                }
                StepDisasterDay();
                StepRoadWorksDay();
                StepLandscapeDay();
                StepRivalDay();
                StepScriptDay();
                StepDestinationDay();
                DailyModels();
                DailyWarnings();
                ForgetPlaceNames();
            }
            Timings?.Lap(Timing.Daily, ref mark);

            StepRivalPlans();
            Timings?.Lap(Timing.Rivals, ref mark);
            StepSubmarines();
            GeneratePassengers(StepSeconds);
            GenerateHeadquartersPassengers(StepSeconds);
            TickStations();
            Timings?.Lap(Timing.Passengers, ref mark);

            traffic.Fill(RoadVehicles);
            for (int i = 0; i < buses.Count; i++)
            {
                var bus = buses[i];
                if (bus.TileClosed == null) Watch(bus);
                acting = companies[bus.Owner];
                double yearsPerStep = StepSeconds / (Settings.daySeconds * 365.0);
                double cost = bus.Type.runningCostPerYear * RunningFactor * yearsPerStep;
                Company.SpendRunning(VehicleKind.Bus, cost);
                Drive(bus, cost);
                if (bus.WantsService(Settings))
                {
                    SendForService(bus);
                    traffic.Place(bus);
                }
                if (!bus.InDepot) continue;
                buses.RemoveAt(i--);
                Company.Earn(bus.Value, FinanceCategory.Vehicles);
            }

            StepTrams();
            Timings?.Lap(Timing.RoadVehicles, ref mark);
            StepTrains();
            Timings?.Lap(Timing.Trains, ref mark);
            StepShips();
            Timings?.Lap(Timing.Ships, ref mark);
            StepAircraft();
            Timings?.Lap(Timing.Aircraft, ref mark);
            StepFlooding();
            StepUnbunching();
            StepCargo();
            Timings?.Lap(Timing.Cargo, ref mark);
            acting = companies[0];
            StepTowns();
            CollectCargoNews();
            Timings?.Lap(Timing.Towns, ref mark);
            Timings?.Lap(Timing.Step, ref started);
        }

        /// <summary>Where the parts of each step are timed, if anyone wants to know.</summary>
        public FrameTimings Timings { get; set; }

        /// <summary>Moves one road vehicle and books what it cost and earned.</summary>
        private void Drive(RoadVehicle vehicle, double cost)
        {
            var carried = (vehicle as Truck)?.CargoId;
            double earned = vehicle.Tick(StepSeconds, Settings, traffic, breakdownRandom);
            traffic.Place(vehicle);
            // An order can change a truck's cargo on the way, which costs money and may mean another model.
            if (vehicle is Truck truck && truck.CargoId != carried)
            {
                Company.Spend(Price(Settings.truckRefitCost), FinanceCategory.Vehicles);
                truck.Type = SameShape(truck.CargoId, truck.Type.shape);
            }
            // Subsidies can add to what the deliveries earned.
            foreach (var delivery in vehicle.Delivered) earned += Deliver(delivery) - delivery.Earned;
            vehicle.Delivered.Clear();
            earned *= Economy.PaymentFactor;
            Company.EarnFares(vehicle.Kind, earned);
            // Feeder shares move profit between vehicles; the company is only paid on delivery.
            vehicle.ProfitThisYear += earned - cost + vehicle.FeederCredit * Economy.PaymentFactor;
            vehicle.FeederCredit = 0;
            if (vehicle.JustServiced) OnServiced(vehicle);
        }

        public BusStop StopAt(TileCoord tile) => stops.Find(s => s.Tile.Equals(tile));

        public CommandResult BuildRoad(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            bool crossing = type == TileType.Rail;
            if (crossing)
            {
                var owns = MayCross(Map.OwnerAt(tile));
                if (!owns.Ok) return owns;
                if (GroundStationAt(tile) != null || !CanCross(tile, Map.TrackAt(tile)))
                {
                    return CommandResult.Fail("Road can only cross straight track at a right angle.");
                }
            }
            else if (!OpenForCompany(tile) && type != TileType.Tramway) return CommandResult.Fail($"You can only build road on open ground. {InTheWay(tile)}");
            if (crossing && !Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);
            if (JoinsCrossingAlongTrack(tile)) return CommandResult.Fail("Road cannot run along the track at a level crossing.");
            if (BendsIntoCrossing(tile, added: tile)) return CommandResult.Fail("Road can only cross track straight, not diagonally.");
            if (StopBends(added: tile)) return CommandResult.Fail("A drive-through stop needs straight road.");
            var changed = new List<(TileCoord tile, Bed was)>();
            if (!FoundRoad(tile, changed)) return CommandResult.Fail(WrongSlope);
            int founded = changed.FindAll(c => Map.HasFoundation(c.tile)).Count;
            var result = RoadMeetsCliff(tile) ? CommandResult.Fail(Cliff)
                : Pay(Settings.roadCost + founded * Settings.foundationCost
                    + (type == TileType.Trees ? Settings.clearTreesCost : type == TileType.Tramway ? 0 : GrassCost(tile)));
            if (!result.Ok)
            {
                Unreshape(changed);
                return result;
            }
            if (type == TileType.Trees) TreesCleared(tile);
            Map[tile] = TileType.Road;
            foreach (var change in changed) changedTiles.Add(change.tile);
            Map.SetRoadOwner(tile, acting.Id);
            DropBentOneWays(tile);
            if (type == TileType.OwnedLand) Map.SetOwner(tile, Nobody);
            return result;
        }

        public CommandResult RemoveRoad(TileCoord tile)
        {
            if (Map.Contains(tile) && Map[tile] == TileType.RoadDepot) return RemoveRoadDepot(tile);
            if (Map.Contains(tile) && Map[tile] != TileType.Road && TopFreeRoad(tile) is FreeRoad top)
            {
                return RemoveFreeRoad(tile, top.Piece, top.HeightA, top.HeightB);
            }
            if (!Map.Contains(tile) || Map[tile] != TileType.Road) return CommandResult.Fail("There is no road there.");
            var allowed = MayChange(Map.RoadOwnerAt(tile));
            if (!allowed.Ok) return allowed;
            var span = Map.SpanAt(tile);
            if (span != null)
            {
                // A town's bridge is guarded like its streets.
                townRoads.TryGetValue(tile, out var builder);
                if (builder != null && CouncilsObject && builder.RatingOf(acting.Id) < RatingNeededForBridge) return Refused(builder);
                var taken = RemoveSpan(span);
                if (taken.Ok && builder != null)
                {
                    builder.ChangeRating(acting.Id, -BridgeRemovalRating, 0);
                    townRoads.Remove(span.A);
                    townRoads.Remove(span.B);
                }
                return taken;
            }
            if (IsRoadWaypoint(tile)) return RemoveRoadWaypoint(tile);
            if (IsBayDoor(tile)) return CommandResult.Fail("A bay stop opens onto that road.");
            if (StopAt(tile) != null || TruckStopAt(tile) != null) return CommandResult.Fail("A stop is in the way.");
            if (Map.HasRoadWorks(tile)) return CommandResult.Fail("Road works are in progress there.");
            if (buses.Exists(b => Needs(b, tile))) return CommandResult.Fail("A bus uses that road.");
            if (trucks.Exists(t => Needs(t, tile))) return CommandResult.Fail("A truck uses that road.");
            if (StopBends(removed: tile)) return CommandResult.Fail("That would leave a stop on a bend.");
            if (BendsIntoCrossing(tile, removed: tile)) return CommandResult.Fail("That would bend the road into a level crossing.");
            if (!RoadFitsSlopes(tile, removed: tile)) return CommandResult.Fail(WrongSlope);
            // A town guards its own streets; taking one that leads both ways upsets it more.
            townRoads.TryGetValue(tile, out var owner);
            if (owner != null && CouncilsObject && owner.RatingOf(acting.Id) < RatingNeededForRoad) return Refused(owner);
            int links = 0;
            foreach (var _ in Map.RoadLinks(tile)) links++;
            var result = Pay(Settings.removeRoadCost);
            if (!result.Ok) return result;
            owner?.ChangeRating(acting.Id, links > 1 ? -50 : -18, -100);
            townRoads.Remove(tile);
            Map.SetOneWay(tile, null);
            Map.SetRoadOwner(tile, Nobody);
            Map[tile] = Map.TrackAt(tile) != TrackPieces.None ? TileType.Rail
                : Map.HasTram(tile) ? TileType.Tramway : TileType.Grass;
            return result;
        }

        /// <summary>
        /// Builds a bus stop on a straight road, or on open ground beside a road a bay that
        /// opens onto it: onto the side asked for if there is road there, else the first that has.
        /// </summary>
        public CommandResult BuildStop(TileCoord tile, Side? door = null)
        {
            if (Map.Contains(tile) && OpenForCompany(tile) && HasRoadBeside(tile)) return BuildBayStop(tile, door, false);
            if (!Map.Contains(tile) || (Map[tile] != TileType.Road && Map[tile] != TileType.Tramway))
            {
                return CommandResult.Fail("A bus stop has to be on a road or tramway.");
            }
            if (StopAt(tile) != null || TruckStopAt(tile) != null) return CommandResult.Fail("There is already a stop there.");
            if (IsRoadWaypoint(tile)) return CommandResult.Fail("A waypoint is in the way.");
            if (Map.TrackAt(tile) != TrackPieces.None) return CommandResult.Fail("A stop cannot go on a level crossing.");
            if ((Map[tile] == TileType.Road && !Map.IsStraightRoad(tile)) || (Map.HasTram(tile) && !Map.IsStraightTram(tile))) return CommandResult.Fail("A stop cannot go on a corner or junction.");
            if (!Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);
            if (Map.SpanAt(tile) != null || !ClearsBridges(tile)) return CommandResult.Fail("A bridge or tunnel is in the way.");
            var allowed = MayStopOn(tile);
            if (!allowed.Ok) return allowed;
            allowed = AllowsNewStation(tile);
            if (!allowed.Ok) return allowed;
            var result = Pay(Settings.stopCost);
            if (result.Ok) AddStop(tile);
            return result;
        }

        public CommandResult BuyBus(BusStop from, BusStop to, RoadVehicleType type = null)
        {
            if (from == null || to == null || from == to) return CommandResult.Fail("Pick two different stops.");
            if (Map[from.Tile] != TileType.Road || Map[to.Tile] != TileType.Road) return CommandResult.Fail("Buses only call at stops on a road.");
            var allowed = MayChange(from.Owner);
            if (allowed.Ok) allowed = MayChange(to.Owner);
            if (!allowed.Ok) return allowed;
            var route = PathFinder.FindRoad(Map, from.Tile, to.Tile);
            if (route == null) return CommandResult.Fail("No road connects those stops.");
            var lead = PathFromDepot(from.Tile);
            if (lead == null) return CommandResult.Fail("No road depot is connected to the first stop.");
            var room = RoomFor(VehicleKind.Bus);
            if (!room.Ok) return room;
            if (type == null) type = NewestRoadType();
            if (type == null) return NoneOnSale("");
            if (!type.IsBus || !CanBuy(type)) return CommandResult.Fail($"The {type.name} is not on sale.");
            var result = Pay(type.price, FinanceCategory.Vehicles);
            if (result.Ok)
            {
                var bus = new Bus(lead, StopAt, Price(type.price)) { Type = type, Id = nextVehicleId++, Owner = acting.Id, Number = NextNumber(VehicleKind.Bus) };
                bus.Orders.Add(new Order(from.Tile));
                bus.Orders.Add(new Order(to.Tile));
                bus.StartFrom(lead);
                Connect(bus);
                buses.Add(bus);
            }
            return result;
        }

        /// <summary>Sends the newest bus to a depot, to be sold for what it is still worth. Its passengers are lost.</summary>
        public CommandResult SellBus() => SendNewestHome(buses, "bus");

        /// <summary>Borrows one loan step, or with <paramref name="all"/> everything the bank still allows.</summary>
        public CommandResult Borrow(bool all = false)
        {
            double room = MaxLoan - Company.Loan;
            if (room <= 0) return CommandResult.Fail($"The most the bank will lend is {MaxLoan}.");
            Company.Borrow(all ? room : Math.Min(Settings.loanStep, room));
            return CommandResult.Success;
        }

        /// <summary>Pays back one loan step, or with <paramref name="all"/> as many whole steps as the cash covers.</summary>
        public CommandResult Repay(bool all = false)
        {
            if (Company.Loan <= 0) return CommandResult.Fail("You have no loan to repay.");
            double amount = Math.Min(Settings.loanStep, Company.Loan);
            if (all && Company.Money >= Company.Loan) amount = Company.Loan;
            else if (all) amount = Math.Max(amount, Math.Floor(Company.Money / Settings.loanStep) * Settings.loanStep);
            if (Company.Money < amount) return CommandResult.Fail($"You need {amount} money to repay that.");
            Company.Repay(amount);
            return CommandResult.Success;
        }

        /// <summary>
        /// Month end: interest on the loan and on any overdraft, the company fee and the debt check.
        /// In January this is charged before the new year's books are opened.
        /// </summary>
        private void StartMonth()
        {
            foreach (var company in companies)
            {
                if (company.Closed) continue;
                acting = company;
                EndCompanyMonth();
            }
            acting = companies[0];

            stationsByTown = IndexStations();
            foreach (var town in Towns)
            {
                foreach (var company in companies) UpdateTownRating(town, company.Id);
                DecideGrowth(town);
            }
            stationsByTown = null;

            StepLandscapeMonth();
            EndEconomyMonth();
            CheckGoals();
            CheckCompaniesInTrouble();
            // Last, so that a year's income still counts towards a goal.
            if (Calendar.EconomyDate.Month == 1)
            {
                foreach (var company in companies) company.StartYear(Calendar.EconomyDate.Year);
            }
        }

        private void EndCompanyMonth()
        {
            double owed = Company.Loan + Math.Max(0, -Company.Money);
            double interest = owed * Settings.loanInterestPercentPerYear / 100.0 / 12.0;
            if (interest > 0) Company.Spend(interest, FinanceCategory.LoanInterest);
            Company.Spend(Inflated(Settings.companyFeePerMonth), FinanceCategory.Other);
            if (Settings.infrastructureMaintenance)
            {
                double upkeep = InfrastructureUpkeep(Company).Total;
                if (upkeep > 0) Company.Spend(upkeep, FinanceCategory.Infrastructure);
            }

            bool inTrouble = Company.Money - Company.Loan < -MaxLoan;
            Company.MonthsInTrouble = inTrouble ? Company.MonthsInTrouble + 1 : 0;

            GrowHeadquarters();
        }

        /// <summary>Whether adding or removing this road tile would put any bus or truck stop on a bend.</summary>
        private bool StopBends(TileCoord? added = null, TileCoord? removed = null)
        {
            // Stops stand on straight road already, and only a change right beside one can bend it.
            bool Beside(TileCoord t) => added.HasValue && t.ManhattanDistance(added.Value) <= 1
                || removed.HasValue && t.ManhattanDistance(removed.Value) <= 1;
            return stops.Exists(s => Beside(s.Tile) && Map[s.Tile] == TileType.Road && !Map.IsStraightRoad(s.Tile, added, removed)) ||
                truckStops.Exists(s => Beside(s.Tile) && !Map.IsStraightRoad(s.Tile, added, removed)) ||
                roadWaypoints.Exists(t => Beside(t) && !t.Equals(removed) && !Map.IsStraightRoad(t, added, removed));
        }

        /// <summary>Charges a price given before inflation.</summary>
        private CommandResult Pay(int basePrice, FinanceCategory category = FinanceCategory.Construction)
        {
            if (Editing) return CommandResult.Success;
            int cost = Price(basePrice);
            if (Company.Money < cost) return CommandResult.Fail($"You need {cost} money for that.");
            Company.Spend(cost, category);
            return CommandResult.Success;
        }

        private BusStop AddStop(TileCoord tile)
        {
            var stop = new BusStop(NearestTown(tile), tile) { Owner = acting.Id };
            stops.Add(stop);
            JoinNeighbours(stop, new[] { tile });
            UpdateHousesInReach();
            return stop;
        }

        /// <summary>Each station once, however many stops and platforms it has.</summary>
        public IEnumerable<Station> Stations
        {
            get
            {
                var seen = new HashSet<object>();
                foreach (var part in Parts())
                {
                    if (seen.Add(part.Whole)) yield return part;
                }
            }
        }

        private IEnumerable<Station> Parts()
        {
            foreach (var stop in stops) yield return stop;
            foreach (var station in railStations) yield return station;
            foreach (var dock in docks) yield return dock;
            foreach (var airport in airports) yield return airport;
        }

        private void TickStations()
        {
            foreach (var station in Stations) station.Tick(StepSeconds, Settings, RatingBonus(station.Tile, station.Owner));
        }

        /// <summary>As in OpenTTD, a stop or platform built right beside another is the same station.</summary>
        private void JoinNeighbours(Station built, IEnumerable<TileCoord> tiles)
        {
            foreach (var tile in tiles)
            {
                foreach (var next in Map.Neighbours(tile))
                {
                    Station beside = (Station)StopAt(next) ?? (Station)RailStationAt(next) ?? (Station)DockOn(next) ?? AirportAt(next);
                    if (beside == null || beside == built || beside.Owner != built.Owner) continue;
                    built.Join(beside);
                    return;
                }
            }
        }

        /// <summary>Cargo, too, is shared by stops, platforms, docks and airports built side by side.</summary>
        private void JoinCargo(CargoStation built, int owner, IEnumerable<TileCoord> tiles)
        {
            foreach (var tile in tiles)
            {
                foreach (var next in Map.Neighbours(tile))
                {
                    var truck = TruckStopAt(next);
                    var rail = RailStationAt(next);
                    var dock = DockOn(next);
                    var airport = AirportAt(next);
                    var beside = truck != null && truck.Owner == owner ? truck.Cargo
                        : rail != null && rail.Owner == owner ? rail.Cargo
                        : dock != null && dock.Owner == owner ? dock.Cargo
                        : airport != null && airport.Owner == owner ? airport.Cargo : null;
                    if (beside == null || beside == built || beside.SameStationAs(built)) continue;
                    built.Join(beside);
                    return;
                }
            }
        }

        private Dock DockOn(TileCoord tile) => docks.Find(d => d.Tile.Equals(tile));

        private const int HouseSquare = 16;

        private float PassengersPerHouse => Settings.passengersPerHousePerSecond * (Settings.townCargoScale / 100f);

        /// <summary>
        /// As in OpenTTD, the best rated stop in reach decides how many of a house's people travel,
        /// and the stops share them by rating.
        /// </summary>
        private void GeneratePassengers(float seconds)
        {
            foreach (var town in Towns)
            {
                town.Figures.Add(Town.PassengersMade, PassengersPerHouse * town.TravelWeight * seconds);
            }
            var houses = housesInReach.Values;
            for (int house = 0; house < houses.Count; house++)
            {
                var inReach = houses[house].InReach;
                int best = 0, total = 0;
                foreach (var stop in inReach)
                {
                    if (!stop.Served || !stop.Town.MaySendTo(stop.Owner)) continue;
                    best = Math.Max(best, stop.Rating);
                    total += stop.Rating;
                }
                if (total == 0) continue;

                float travelling = PassengersPerHouse * (houses[house].Population / (float)HouseType.UsualPopulation) * seconds * best / StationRating.Maximum;
                if (Economy.InRecession) travelling /= 2f;
                foreach (var stop in inReach)
                {
                    if (!stop.Served || !stop.Town.MaySendTo(stop.Owner)) continue;
                    houses[house].Town.Figures.Add(Town.PassengersCarried, stop.Generate(travelling * stop.Rating / total, Settings.maxWaitingPassengers));
                }
            }
        }
    }
}
