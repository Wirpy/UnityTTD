using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Computer companies. They run inside the game and build with the same actions, prices and
    /// council rules as a player, so they play out the same on every computer in a shared game.
    /// Each one looks around every few weeks and lays one road route, with trucks or buses, or
    /// adds a truck where cargo is piling up.
    /// </summary>
    public partial class Simulation
    {
        public const int MostRivals = 7;
        private const int DaysBetweenMoves = 45;
        private const int MostTrucksPerRoute = 6;

        private static readonly string[] RivalNames =
        {
            "Harbour Haulage", "Valley Lines", "Northern Carriers", "Twin Town Transport",
            "Quarry & Sons", "Meadow Motors", "Summit Freight",
        };

        private GameRandom rivalRandom;

        /// <summary>A stop to be: a tile with straight road through it.</summary>
        private readonly struct StopSite
        {
            public readonly TileCoord Tile;
            public readonly TileCoord Before;
            public readonly TileCoord After;

            public StopSite(TileCoord tile, int dx, int dy)
            {
                Tile = tile;
                Before = tile.Offset(-dx, -dy);
                After = tile.Offset(dx, dy);
            }
        }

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
                if (!company.Computer || company.Closed || (day + company.Id * 13) % DaysBetweenMoves != 0) continue;
                acting = company;
                RivalMove();
            }
            acting = before;
        }

        private void RivalMove()
        {
            // Money lying idle pays off the loan.
            if (Company.Money > Company.Loan + Price(Settings.truckCost) * 4) Repay();
            if (AddTruckWhereNeeded()) return;
            if (!BuildCargoRoute()) BuildBusRoute();
        }

        /// <summary>Borrows until there is this much money, if the bank will lend it.</summary>
        private bool Afford(double amount)
        {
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
                if (stop.Cargo.Waiting(first.CargoId) < Settings.truckCapacity * 2) continue;
                var to = TruckStopAt(first.Orders.All[1].Tile);
                return to != null && Afford(Price(Settings.truckCost)) && BuyTruck(stop, to, false, first.CargoId).Ok;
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
                if (!truckStops.Exists(s => s.Owner == acting.Id && industry.Within(s.Tile, Settings.stopCatchmentTiles))) sources.Add(industry);
            }

            // Try them in a random order, and only a few, so that a move stays quick.
            for (int tries = 0; tries < 3 && sources.Count > 0; tries++)
            {
                var source = sources[rivalRandom.Next(sources.Count)];
                sources.Remove(source);
                string cargo = source.Type.produces;
                int reach = Settings.stopCatchmentTiles;

                bool Delivers(TileCoord t) => !source.Within(t, reach * 2) && Cargo.Accepts(t, reach, cargo);
                if (BuildRoute(t => source.Within(t, reach) && Cargo.At(t) == null, Delivers, (from, to) =>
                {
                    if (!BuildTruckStop(from).Ok || !BuildTruckStop(to).Ok) return false;
                    var start = TruckStopAt(from);
                    var end = TruckStopAt(to);
                    bool bought = BuyTruck(start, end).Ok;
                    if (bought) BuyTruck(start, end);
                    return bought;
                }, Settings.truckStopCost, Settings.truckCost)) return true;
            }
            return false;
        }

        private void BuildBusRoute()
        {
            // One bus line for each company.
            if (buses.Exists(b => b.Owner == acting.Id)) return;
            bool In(Town town, TileCoord t) => Math.Max(Math.Abs(t.X - town.Centre.X), Math.Abs(t.Y - town.Centre.Y)) <= 3;
            BuildRoute(t => In(Towns[0], t), t => In(Towns[1], t), (from, to) =>
                BuildStop(from).Ok && BuildStop(to).Ok && BuyBus(StopAt(from), StopAt(to)).Ok,
                Settings.stopCost, Settings.busCost);
        }

        /// <summary>
        /// Lays road from a stop near one place to a stop near another, with a depot beside it,
        /// and then has <paramref name="open"/> put the stops and vehicles on it.
        /// </summary>
        private bool BuildRoute(Predicate<TileCoord> atStart, Predicate<TileCoord> atEnd, Func<TileCoord, TileCoord, bool> open, int stopCost, int vehicleCost)
        {
            var path = PlanRoad(atStart, atEnd);
            if (path == null) return false;

            int missing = 0;
            foreach (var tile in path)
            {
                if (Map[tile] != TileType.Road) missing++;
            }
            int cost = missing * (Settings.roadCost + Settings.clearGrassCost) + stopCost * 2 + Settings.roadDepotCost + vehicleCost * 2;
            if (!Afford(Price(cost) * 1.1)) return false;

            foreach (var tile in path)
            {
                if (Map[tile] != TileType.Road && !BuildRoad(tile).Ok) return false;
            }
            return BuildDepotBeside(path) && open(path[1], path[path.Count - 2]);
        }

        private bool BuildDepotBeside(List<TileCoord> path)
        {
            // Not beside the stops at either end, which must stay straight.
            for (int i = 2; i < path.Count - 2; i++)
            {
                foreach (var beside in Map.Neighbours(path[i]))
                {
                    if (path.Contains(beside) || Map[beside] != TileType.Grass && Map[beside] != TileType.Trees) continue;
                    if (RoadDepotEntrance(beside, out var entrance) && entrance.Equals(path[i]) && BuildRoadDepot(beside).Ok) return true;
                }
            }
            return false;
        }

        private bool CanCarryRoad(TileCoord t) =>
            Map.Contains(t) && Map.IsFlat(t) && Map.LayersAt(t).Count == 0 && Map.TrackAt(t) == TrackPieces.None
            && (Map[t] == TileType.Grass || Map[t] == TileType.Trees || Map[t] == TileType.Road);

        private List<StopSite> Sites(Predicate<TileCoord> near)
        {
            var sites = new List<StopSite>();
            for (int y = 1; y < Map.Size - 1; y++)
            {
                for (int x = 1; x < Map.Size - 1; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (!CanCarryRoad(tile) || !near(tile) || StopAt(tile) != null || TruckStopAt(tile) != null) continue;
                    for (int axis = 0; axis < 2; axis++)
                    {
                        var site = new StopSite(tile, axis == 0 ? 1 : 0, axis);
                        // No road may join it from the side.
                        bool side = false;
                        foreach (var beside in Map.Neighbours(tile))
                        {
                            side |= !beside.Equals(site.Before) && !beside.Equals(site.After) && Map[beside] == TileType.Road;
                        }
                        if (!side && CanCarryRoad(site.Before) && CanCarryRoad(site.After)) sites.Add(site);
                    }
                }
            }
            return sites;
        }

        /// <summary>
        /// The shortest flat way from a stop site at one place to one at the other, with a tile
        /// beyond each stop so that both stand on straight road. Null if there is none.
        /// </summary>
        private List<TileCoord> PlanRoad(Predicate<TileCoord> atStart, Predicate<TileCoord> atEnd)
        {
            var starts = Sites(atStart);
            var ends = Sites(atEnd);
            if (starts.Count == 0 || ends.Count == 0) return null;

            // Where a search can begin or finish, and the stop behind that point.
            var open = new Queue<TileCoord>();
            var cameFrom = new Dictionary<TileCoord, TileCoord>();
            var startAt = new Dictionary<TileCoord, (StopSite site, TileCoord outer)>();
            var endAt = new Dictionary<TileCoord, (StopSite site, TileCoord outer)>();
            foreach (var site in starts)
            {
                foreach (var (inner, outer) in new[] { (site.After, site.Before), (site.Before, site.After) })
                {
                    if (startAt.ContainsKey(inner)) continue;
                    startAt.Add(inner, (site, outer));
                    cameFrom.Add(inner, inner);
                    open.Enqueue(inner);
                }
            }
            foreach (var site in ends)
            {
                foreach (var (inner, outer) in new[] { (site.After, site.Before), (site.Before, site.After) })
                {
                    if (!endAt.ContainsKey(inner)) endAt.Add(inner, (site, outer));
                }
            }

            while (open.Count > 0)
            {
                var current = open.Dequeue();
                if (endAt.TryGetValue(current, out var end))
                {
                    var middle = new List<TileCoord> { current };
                    for (var back = current; !cameFrom[back].Equals(back);) middle.Add(back = cameFrom[back]);
                    middle.Reverse();
                    var start = startAt[middle[0]];
                    var path = new List<TileCoord> { start.outer, start.site.Tile };
                    path.AddRange(middle);
                    path.Add(end.site.Tile);
                    path.Add(end.outer);
                    // The two ends must not run over each other or the way between.
                    if (new HashSet<TileCoord>(path).Count == path.Count && StraightAtStops(path)) return path;
                }

                foreach (var next in Map.Neighbours(current))
                {
                    if (cameFrom.ContainsKey(next) || !CanCarryRoad(next)) continue;
                    cameFrom.Add(next, current);
                    open.Enqueue(next);
                }
            }
            return null;
        }

        /// <summary>Whether no other part of the way passes beside either stop.</summary>
        private static bool StraightAtStops(List<TileCoord> path)
        {
            foreach (int stop in new[] { 1, path.Count - 2 })
            {
                for (int i = 0; i < path.Count; i++)
                {
                    if (Math.Abs(i - stop) > 1 && path[i].ManhattanDistance(path[stop]) == 1) return false;
                }
            }
            return true;
        }
    }
}
