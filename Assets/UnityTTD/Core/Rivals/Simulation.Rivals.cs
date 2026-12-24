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
        public const int MostRivals = 7;
        private const int DaysBetweenMoves = 45;
        private const int MostTrucksPerRoute = 6;
        /// <summary>How far from the middle of a town its train station or airport may be.</summary>
        private const int TownStationReach = 6;

        private static readonly string[] RivalNames =
        {
            "Harbour Haulage", "Valley Lines", "Northern Carriers", "Twin Town Transport",
            "Quarry & Sons", "Meadow Motors", "Summit Freight",
        };

        private GameRandom rivalRandom;

        private void StartRivals()
        {
            rivalRandom = new GameRandom(unchecked(Settings.seed * 137 + 21));
            if (Editing) return;
            for (int i = 0; i < Math.Min(Settings.rivals, MostRivals); i++) AddCompany(RivalNames[i]).Computer = true;
        }

        private void StepRivalDay()
        {
            long day = Calendar.Date.Ticks / TimeSpan.TicksPerDay;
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
            if (rivalRandom.Next(4) == 0 && Vehicles.Count(v => v.Owner == acting.Id) + trains.Count(t => t.Owner == acting.Id) >= 3)
            {
                if (!BuildPassengerRoute()) BuildCargoRoute();
            }
            else if (!BuildCargoRoute()) BuildPassengerRoute();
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

        private bool BuildCargoRoute()
        {
            var sources = new List<Industry>();
            foreach (var industry in Cargo.Industries)
            {
                if (string.IsNullOrEmpty(industry.Type.produces)) continue;
                // One route from each industry for each company.
                // A works that nobody supplies has nothing to carry.
                if ((industry.Rate > 0 || industry.Received > 0) && !ServedByRival(industry)) sources.Add(industry);
            }

            // Try them in a random order, and only a few, so that a move stays quick.
            for (int tries = 0; tries < 3 && sources.Count > 0; tries++)
            {
                var source = sources[rivalRandom.Next(sources.Count)];
                sources.Remove(source);
                string cargo = source.Type.produces;
                int reach = Settings.stopCatchmentTiles;

                if (BuildRailRoute(source, cargo) || BuildCargoShips(source, cargo)) return true;
                var type = NewestRoadType(cargo);
                if (type == null) continue;

                bool Delivers(TileCoord t) => !source.Within(t, reach * 2) && Cargo.Accepts(t, reach, cargo);
                if (BuildRoute(t => source.Within(t, reach) && Cargo.At(t) == null, Delivers, (from, to) =>
                {
                    if (!BuildTruckStop(from).Ok || !BuildTruckStop(to).Ok) return false;
                    var start = TruckStopAt(from);
                    var end = TruckStopAt(to);
                    bool bought = BuyTruck(start, end).Ok;
                    if (bought) BuyTruck(start, end);
                    return bought;
                }, Settings.truckStopCost, type.price)) return true;
            }
            return false;
        }

        /// <summary>Opens one new way for people, between a pair of towns.</summary>
        private bool BuildPassengerRoute()
        {
            // The farthest apart first, as they pay best.
            var pairs = new List<(Town a, Town b)>();
            var far = FarFlungTowns();
            for (int i = 0; i < far.Count; i++)
            {
                for (int j = i + 1; j < far.Count; j++) pairs.Add((far[i], far[j]));
            }
            pairs = pairs.OrderByDescending(p => p.a.Centre.ManhattanDistance(p.b.Centre)).Take(3).ToList();

            foreach (var (a, b) in pairs)
            {
                int apart = a.Centre.ManhattanDistance(b.Centre);
                // Airports and passenger lines are slow to pay, so only a company well on its feet buys them.
                if (Company.Money <= Company.Loan) break;
                if (apart >= ShortestFlight && BuildAirRoute(a, b)) return true;
                if (apart >= ShortestRailHaul && (BuildPassengerRail(a, b) || BuildFerry(a, b))) return true;
            }
            return BuildBusRoute();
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

        private static bool NearCentre(Town town, TileCoord t, int reach) =>
            Math.Max(Math.Abs(t.X - town.Centre.X), Math.Abs(t.Y - town.Centre.Y)) <= reach;

        private bool BuildPassengerRail(Town a, Town b)
        {
            // Not where anyone has a station already.
            int reach = TownStationReach;
            if (railStations.Exists(s => s.Tiles.Any(t => NearCentre(a, t, reach) || NearCentre(b, t, reach)))) return false;
            return BuildRailway(t => NearCentre(a, t, reach), t => NearCentre(b, t, reach), null, Settings.carriagePrice);
        }

        private bool BuildBusRoute()
        {
            // One bus line for each company.
            var type = NewestRoadType();
            if (type == null || Towns.Count < 2 || buses.Exists(b => b.Owner == acting.Id)) return false;
            // Any town and the one nearest to it.
            Town first = Towns[0], second = Towns[1];
            if (Towns.Count > 2)
            {
                first = Towns[rivalRandom.Next(Towns.Count)];
                second = Towns.Where(t => t != first).OrderBy(t => t.Centre.ManhattanDistance(first.Centre)).First();
            }
            return BuildRoute(t => NearCentre(first, t, 3), t => NearCentre(second, t, 3), (from, to) =>
                BuildStop(from).Ok && BuildStop(to).Ok && BuyBus(StopAt(from), StopAt(to)).Ok,
                Settings.stopCost, type.price);
        }

        /// <summary>Whether this company already collects from an industry.</summary>
        private bool ServedByRival(Industry industry) =>
            truckStops.Exists(s => s.Owner == acting.Id && industry.Within(s.Tile, Settings.stopCatchmentTiles))
            || railStations.Exists(s => s.Owner == acting.Id && s.Tiles.Any(t => industry.Within(t, Settings.stationCatchmentTiles)))
            || ships.Exists(s => s.Owner == acting.Id && s.Orders.All.Any(o => industry.Within(o.Tile, Settings.dockCatchmentTiles)));
    }
}
