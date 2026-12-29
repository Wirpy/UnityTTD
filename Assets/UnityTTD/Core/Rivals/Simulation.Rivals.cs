using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityTTD.Core
{
    /// <summary>
    /// Computer companies. They run inside the game and build with the same actions, prices and
    /// council rules as a player, so they play out the same on every computer in a shared game.
    /// Each one looks around every few weeks and either adds a vehicle where cargo or people are
    /// piling up, or opens one new route by rail, road, sea or air. The way there is planned in
    /// Simulation.RivalPlanner.cs.
    /// </summary>
    public partial class Simulation
    {
        public const int MostRivals = 14;
        /// <summary>With no time set between rivals, how often a gap left by a closed one is filled.</summary>
        private const int MinutesBetweenLooks = 10;
        private const int DaysBetweenMoves = 45;
        private const int MostTrucksPerRoute = 6;
        /// <summary>How far from the middle of a town its train station or airport may be.</summary>
        private const int TownStationReach = 6;

        private static readonly string[] RivalNames =
        {
            "Harbour Haulage", "Valley Lines", "Northern Carriers", "Twin Town Transport",
            "Quarry & Sons", "Meadow Motors", "Summit Freight", "Ferryman Freight", "Orchard Express",
            "Lantern Lines", "Cobble Carriers", "Heron Transport", "Juniper Junction", "Saltmarsh Shipping",
        };

        private GameRandom rivalRandom;

        /// <summary>The day the next computer company may start.</summary>
        private long nextRivalDay;

        private long Today => Calendar.EconomyDate.Ticks / TimeSpan.TicksPerDay;

        private void StartRivals()
        {
            rivalRandom = new GameRandom(unchecked(Settings.seed * 137 + 21));
            rivalPlans.Clear();
            if (Editing) return;
            if (Settings.rivalStartInterval <= 0)
            {
                for (int i = 0; i < Math.Min(Settings.rivals, MostRivals) && StartRival(out _); i++)
                {
                }
            }
            ScheduleRival();
        }

        /// <summary>
        /// Sets when to start the next one. As in OpenTTD, the time between them is in real
        /// minutes, give or take an eighth.
        /// </summary>
        private void ScheduleRival()
        {
            int minutes = Settings.rivalStartInterval > 0 ? Settings.rivalStartInterval : MinutesBetweenLooks;
            int days = Math.Max(1, (int)(minutes * 60 / Settings.daySeconds));
            if (Settings.rivalStartInterval > 0 && days >= 4) days += rivalRandom.Next(days / 4) - days / 8;
            nextRivalDay = Today + days;
        }

        /// <summary>Starts computer companies that are due, also in place of ones that have closed.</summary>
        private void StartDueRivals()
        {
            if (Today < nextRivalDay) return;
            int trading = companies.Count(c => c.Computer && !c.Closed);
            int wanted = Math.Min(Settings.rivals, MostRivals);
            while (trading < wanted && StartRival(out var started))
            {
                StartScript(started);
                trading++;
                Cargo.Announce($"A new company has started: {started.Name}.", NewsKind.Company);
                if (Settings.rivalStartInterval > 0) break;
            }
            ScheduleRival();
        }

        /// <summary>
        /// Adds a computer company. When there is no more room in the list, it takes the place of
        /// one that has closed. False if there is no room at all.
        /// </summary>
        private bool StartRival(out Company started)
        {
            started = null;
            var name = RivalNames.First(n => !companies.Exists(c => c.FoundedAs == n && !c.Closed));
            if (companies.Count < MaxCompanies)
            {
                started = AddCompany(name);
                started.Computer = true;
                return true;
            }
            int gone = companies.FindIndex(c => c.Computer && c.Closed);
            if (gone < 0) return false;
            var old = companies[gone];
            companies[gone] = new Company(Settings.startMoney, Settings.startLoan, Calendar.EconomyDate.Year)
            {
                Id = gone, Name = name, FoundedAs = name, Colour = old.Colour, Autorenew = Settings.autorenew, Computer = true,
            };
            rivalPlans.RemoveAll(p => p.Company == gone);
            foreach (var town in Towns) town.Forget(gone);
            started = companies[gone];
            return true;
        }

        private void StepRivalDay()
        {
            long day = Today;
            StartDueRivals();
            var before = acting;
            foreach (var company in companies)
            {
                // Spread out, so that they do not all build at once.
                if (!company.Computer || company.Closed || Scripted(company.Id) || (day + company.Id * 13) % DaysBetweenMoves != 0) continue;
                acting = company;
                RivalMove();
            }
            acting = before;
        }

        private void RivalMove()
        {
            // Money lying idle pays off the loan.
            // Until there are trucks to buy, the price of the first of them stands in.
            int truckPrice = NewestRoadType("goods")?.price ?? RoadVehicleType.FirstTruck.price;
            if (Company.Money > Company.Loan + Price(truckPrice) * 4) Repay();
            if (AddTruckWhereNeeded() || AddTrainWhereNeeded() || AddShipWhereNeeded() || AddPlaneWhereNeeded()) return;
            // Planning takes a while, so not for a company that could not start even a short route.
            int cheapest = Settings.truckStopCost * 2 + Settings.roadDepotCost + truckPrice * 2;
            if (Company.Money + Math.Max(0, MaxLoan - Company.Loan) < Price(cheapest)) return;
            // Now and then people come first, so that a map full of industries still sees some carried.
            bool people = rivalRandom.Next(4) == 0 && Vehicles.Count(v => v.Owner == acting.Id) + trains.Count(t => t.Owner == acting.Id) >= 3;
            var cargo = new RivalAttempt { Company = acting.Id, Kind = AttemptKind.Cargo, Left = CargoTries };
            var passengers = new RivalAttempt { Company = acting.Id, Kind = AttemptKind.Passengers };
            rivalPlans.Add(people ? passengers : cargo);
            rivalPlans.Add(people ? cargo : passengers);
            // A small map is planned at once. On a large one StepRivalPlans makes one attempt a step.
            if (Map.Area <= SearchWholeMapUpTo)
            {
                while (rivalPlans.Count > 0) TryNextPlan();
            }
        }

        /// <summary>Borrows until there is this much money. Borrows nothing if the bank will not lend enough.</summary>
        private bool Afford(double amount)
        {
            if (Company.Money + Math.Max(0, MaxLoan - Company.Loan) < amount) return false;
            while (Company.Money < amount && Borrow().Ok)
            {
            }
            return Company.Money >= amount;
        }

        private bool AddTruckWhereNeeded()
        {
            foreach (var stop in truckStops)
            {
                if (stop.Owner != acting.Id) continue;
                int running = 0;
                Truck first = null;
                foreach (var truck in trucks)
                {
                    if (truck.Owner != acting.Id || truck.GoingToDepot || truck.Orders.All.Count < 2 || !truck.Orders.All[0].Tile.Equals(stop.Tile)) continue;
                    running++;
                    first = first ?? truck;
                }
                if (first == null || running >= MostTrucksPerRoute) continue;
                var type = NewestRoadType(first.CargoId);
                if (type == null || stop.Cargo.Waiting(first.CargoId) < type.capacity * 2) continue;
                var to = TruckStopAt(first.Orders.All[1].Tile);
                return to != null && Afford(Price(type.price)) && BuyTruck(stop, to, false, first.CargoId).Ok;
            }
            return false;
        }

        private const int CargoTries = 3;

        /// <summary>What a computer company may try, to open a new route.</summary>
        private enum AttemptKind
        {
            /// <summary>Picks an industry and lines up the three ways of serving it.</summary>
            Cargo,
            CargoRail,
            CargoShip,
            CargoRoad,
            /// <summary>Lines up the ways of carrying people.</summary>
            Passengers,
            Air,
            PassengerRail,
            Ferry,
            Bus,
            // New ones go last, as saves hold the names.
            CargoAir,
            Helicopter,
            Tram,
        }

        /// <summary>One thing a company has still to try. They are saved, so that a loaded game carries on.</summary>
        private sealed class RivalAttempt
        {
            public int Company;
            public AttemptKind Kind;
            /// <summary>The industry's first tile, or one town's centre.</summary>
            public TileCoord First;
            /// <summary>The other town's centre.</summary>
            public TileCoord Second;
            /// <summary>How many more industries to try.</summary>
            public int Left;
            /// <summary>The first tiles of those already tried.</summary>
            public List<TileCoord> Tried = new List<TileCoord>();

            public SaveNode ToSave()
            {
                var node = new SaveNode();
                node.Set("company", Company);
                node.Set("kind", Kind.ToString());
                node.Set("first", First);
                node.Set("second", Second);
                node.Set("left", Left);
                node.SetTiles("tried", Tried);
                return node;
            }

            public static RivalAttempt FromSave(SaveNode node) => new RivalAttempt
            {
                Company = node.GetInt("company"),
                Kind = node.GetEnum<AttemptKind>("kind"),
                First = node.GetTile("first"),
                Second = node.GetTile("second"),
                Left = node.GetInt("left"),
                Tried = node.GetTiles("tried"),
            };
        }

        private readonly List<RivalAttempt> rivalPlans = new List<RivalAttempt>();

        /// <summary>Makes the next attempt waiting, if there is one. Called every step.</summary>
        private void StepRivalPlans()
        {
            if (rivalPlans.Count == 0) return;
            var before = acting;
            TryNextPlan();
            acting = before;
        }

        private void TryNextPlan()
        {
            var plan = rivalPlans[0];
            rivalPlans.RemoveAt(0);
            var company = companies[plan.Company];
            if (!company.Computer || company.Closed || Scripted(company.Id)) return;
            acting = company;
            // Once one has worked, the rest of this company's ideas are dropped.
            if (Attempt(plan, rivalPlans)) rivalPlans.RemoveAll(p => p.Company == plan.Company);
        }

        /// <summary>Tries at once to open a cargo route for the acting company, as a script asks.</summary>
        private bool BuildCargoRoute()
        {
            var plans = new List<RivalAttempt> { new RivalAttempt { Company = acting.Id, Kind = AttemptKind.Cargo, Left = CargoTries } };
            while (plans.Count > 0)
            {
                var plan = plans[0];
                plans.RemoveAt(0);
                if (Attempt(plan, plans)) return true;
            }
            return false;
        }

        /// <summary>Whether a route was opened. An attempt may instead put smaller ones at the head of <paramref name="queue"/>.</summary>
        private bool Attempt(RivalAttempt plan, List<RivalAttempt> queue)
        {
            RivalAttempt Then(AttemptKind kind, TileCoord first = default, TileCoord second = default) =>
                new RivalAttempt { Company = plan.Company, Kind = kind, First = first, Second = second };

            switch (plan.Kind)
            {
                case AttemptKind.Cargo:
                    PickSource(plan, queue);
                    return false;
                case AttemptKind.Passengers:
                    var ways = new List<RivalAttempt>();
                    // The farthest apart first, as they pay best.
                    var pairs = new List<(Town a, Town b)>();
                    var far = FarFlungTowns();
                    for (int i = 0; i < far.Count; i++)
                    {
                        for (int j = i + 1; j < far.Count; j++) pairs.Add((far[i], far[j]));
                    }
                    // Now and then a company fancies helicopters, and otherwise they are for where no aeroplane fits.
                    bool rotors = rivalRandom.Next(4) == 0;
                    foreach (var (a, b) in pairs.OrderByDescending(p => p.a.Centre.ManhattanDistance(p.b.Centre)).Take(3))
                    {
                        if (rotors) ways.Add(Then(AttemptKind.Helicopter, a.Centre, b.Centre));
                        ways.Add(Then(AttemptKind.Air, a.Centre, b.Centre));
                        if (!rotors) ways.Add(Then(AttemptKind.Helicopter, a.Centre, b.Centre));
                        ways.Add(Then(AttemptKind.PassengerRail, a.Centre, b.Centre));
                        ways.Add(Then(AttemptKind.Ferry, a.Centre, b.Centre));
                    }
                    // Some like trams better than buses; in the end a company may have a line of each.
                    bool rails = rivalRandom.Next(2) == 0;
                    ways.Add(Then(rails ? AttemptKind.Tram : AttemptKind.Bus));
                    ways.Add(Then(rails ? AttemptKind.Bus : AttemptKind.Tram));
                    queue.InsertRange(0, ways);
                    return false;
                case AttemptKind.Bus:
                    return BuildBusRoute();
                case AttemptKind.Tram:
                    return BuildTramRoute();
                case AttemptKind.Helicopter:
                case AttemptKind.Air:
                case AttemptKind.PassengerRail:
                case AttemptKind.Ferry:
                    // Airports and passenger lines are slow to pay, so only a company well on its feet buys them.
                    var from = Towns.FirstOrDefault(t => t.Centre.Equals(plan.First));
                    var to = Towns.FirstOrDefault(t => t.Centre.Equals(plan.Second));
                    if (from == null || to == null || Company.Money <= Company.Loan) return false;
                    int apart = from.Centre.ManhattanDistance(to.Centre);
                    if (plan.Kind == AttemptKind.Air) return apart >= ShortestFlight && BuildAirRoute(from, to);
                    if (plan.Kind == AttemptKind.Helicopter) return apart >= ShortestHop && BuildHelicopterRoute(from, to);
                    if (apart < ShortestRailHaul) return false;
                    return plan.Kind == AttemptKind.PassengerRail ? BuildPassengerRail(from, to) : BuildFerry(from, to);
                default:
                    var source = Cargo.At(plan.First);
                    if (source == null || string.IsNullOrEmpty(source.Type.produces)) return false;
                    if (plan.Kind == AttemptKind.CargoRail) return BuildRailRoute(source, source.Type.produces);
                    if (plan.Kind == AttemptKind.CargoShip) return BuildCargoShips(source, source.Type.produces);
                    if (plan.Kind == AttemptKind.CargoAir) return BuildCargoPlanes(source, source.Type.produces);
                    return BuildCargoTrucks(source, source.Type.produces);
            }
        }

        /// <summary>Picks an industry at random, to try by rail, then by sea, then by road, and then another.</summary>
        private void PickSource(RivalAttempt plan, List<RivalAttempt> queue)
        {
            var sources = new List<Industry>();
            foreach (var industry in Cargo.Industries)
            {
                if (string.IsNullOrEmpty(industry.Type.produces)) continue;
                // One route from each industry for each company.
                // A works that nobody supplies has nothing to carry.
                if ((industry.Rate > 0 || industry.Received > 0) && !plan.Tried.Contains(industry.Cells[0]) && !ServedByRival(industry)) sources.Add(industry);
            }
            if (sources.Count == 0) return;
            var tile = sources[rivalRandom.Next(sources.Count)].Cells[0];
            var next = new List<RivalAttempt>();
            var kinds = new List<AttemptKind> { AttemptKind.CargoRail, AttemptKind.CargoShip, AttemptKind.CargoRoad };
            // Valuable goods may go by air, once a company is well enough off to buy airports.
            var made = Cargo.At(tile).Type.produces;
            if (FliesWell(made) && Company.Money > Company.Loan && rivalRandom.Next(3) == 0) kinds.Insert(0, AttemptKind.CargoAir);
            foreach (var kind in kinds)
            {
                next.Add(new RivalAttempt { Company = plan.Company, Kind = kind, First = tile });
            }
            // Only a few, so that the queue stays short.
            if (plan.Left > 1)
            {
                var more = new RivalAttempt { Company = plan.Company, Kind = AttemptKind.Cargo, Left = plan.Left - 1, Tried = new List<TileCoord>(plan.Tried) };
                more.Tried.Add(tile);
                next.Add(more);
            }
            queue.InsertRange(0, next);
        }

        private bool BuildCargoTrucks(Industry source, string cargo)
        {
            var type = NewestRoadType(cargo);
            if (type == null) return false;
            int reach = Settings.stopCatchmentTiles;

            bool Delivers(TileCoord t) => !source.Within(t, reach * 2) && Cargo.Accepts(t, reach, cargo);
            return BuildRoute(t => source.Within(t, reach) && Cargo.At(t) == null, Delivers,
                new List<SearchArea> { SearchArea.Around(source, reach) }, Destinations(source, cargo, reach, 0), (from, to) =>
                {
                    if (!BuildTruckStop(from).Ok || !BuildTruckStop(to).Ok) return false;
                    var start = TruckStopAt(from);
                    var end = TruckStopAt(to);
                    bool bought = BuyTruck(start, end).Ok;
                    if (bought) BuyTruck(start, end);
                    return bought;
                }, Settings.truckStopCost, type.price);
        }

        /// <summary>
        /// The towns that the three pairs farthest apart are sure to be among: the three farthest out
        /// towards each corner of the map. Pairing every town with every other is too slow on a large map.
        /// </summary>
        private List<Town> FarFlungTowns()
        {
            var chosen = new HashSet<Town>();
            foreach (var (x, y) in new[] { (1, 1), (-1, -1), (1, -1), (-1, 1) })
            {
                chosen.UnionWith(Towns.OrderByDescending(t => t.Centre.X * x + t.Centre.Y * y).Take(3));
            }
            // In the map's order, so that equal pairs fall out the same way on every computer.
            return Towns.Where(chosen.Contains).ToList();
        }

        private static List<SearchArea> Around(TileCoord centre, int reach) =>
            new List<SearchArea> { SearchArea.Around(centre, reach) };

        private static bool NearCentre(Town town, TileCoord t, int reach) =>
            Math.Max(Math.Abs(t.X - town.Centre.X), Math.Abs(t.Y - town.Centre.Y)) <= reach;

        private bool BuildPassengerRail(Town a, Town b)
        {
            // Not where anyone has a station already.
            int reach = TownStationReach;
            if (railStations.Exists(s => s.Tiles.Any(t => NearCentre(a, t, reach) || NearCentre(b, t, reach)))) return false;
            return BuildRailway(t => NearCentre(a, t, reach), t => NearCentre(b, t, reach),
                Around(a.Centre, reach), Around(b.Centre, reach), null, Settings.carriagePrice);
        }

        /// <summary>Any town and the one nearest to it.</summary>
        private (Town first, Town second) NeighbouringTowns()
        {
            Town first = Towns[0], second = Towns[1];
            if (Towns.Count > 2)
            {
                first = Towns[rivalRandom.Next(Towns.Count)];
                second = Towns.Where(t => t != first).OrderBy(t => t.Centre.ManhattanDistance(first.Centre)).First();
            }
            return (first, second);
        }

        private bool BuildBusRoute()
        {
            // One bus line for each company.
            var type = NewestRoadType();
            if (type == null || Towns.Count < 2 || buses.Exists(b => b.Owner == acting.Id) || !RoomFor(VehicleKind.Bus).Ok) return false;
            var (first, second) = NeighbouringTowns();
            return BuildRoute(t => NearCentre(first, t, 3), t => NearCentre(second, t, 3),
                Around(first.Centre, 3), Around(second.Centre, 3), (from, to) =>
                BuildStop(from).Ok && BuildStop(to).Ok && BuyBus(StopAt(from), StopAt(to)).Ok,
                Settings.stopCost, type.price);
        }

        /// <summary>Whether this company already collects from an industry.</summary>
        private bool ServedByRival(Industry industry) =>
            truckStops.Exists(s => s.Owner == acting.Id && industry.Within(s.Tile, Settings.stopCatchmentTiles))
            || railStations.Exists(s => s.Owner == acting.Id && s.Tiles.Any(t => industry.Within(t, Settings.stationCatchmentTiles)))
            || ships.Exists(s => s.Owner == acting.Id && s.Orders.All.Any(o => industry.Within(o.Tile, Settings.dockCatchmentTiles)))
            || airports.Exists(p => p.Owner == acting.Id && aircraft.Exists(a => a.Owner == acting.Id && a.CargoId != null && a.CargoId == industry.Type.produces
                && a.Orders.All.Count > 0 && a.Orders.All[0].Tile.Equals(p.Tile)) && p.Tiles.Any(t => industry.Within(t, p.Type.Catchment)));
    }
}
