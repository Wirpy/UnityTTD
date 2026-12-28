using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityTTD.Core
{
    /// <summary>The ship and air routes of computer companies. Prices and speeds come from the game's data.</summary>
    public partial class Simulation
    {
        private const int ShortestFlight = 24;
        private const int ShortestVoyage = 14;
        private const int MostShipsPerRoute = 4;

        /// <summary>The ship or aircraft that carries the most of this (null for people) for its price and running cost.</summary>
        private CraftType RivalCraft(CraftType[] types, Predicate<CraftType> suits, string cargo)
        {
            CraftType choice = null;
            float best = 0f;
            foreach (var type in types)
            {
                if (!CanBuy(type) || !type.Carries(cargo) || !suits(type)) continue;
                int capacity = cargo == null ? type.passengers : type.cargo;
                // Ten years of running it.
                float worth = capacity * type.tilesPerSecond / (type.price + 10f * type.runningCostPerYear);
                if (worth <= best) continue;
                best = worth;
                choice = type;
            }
            return choice;
        }

        // Air.

        private bool BuildAirRoute(Town a, Town b)
        {
            bool Served(Town town) => airports.Exists(p => p.Owner == acting.Id && p.Town == town);
            if (Served(a) || Served(b)) return false;

            // The smallest airfield there is, and a plane that can safely use it.
            AirportType field = null;
            foreach (var type in AirportType.All)
            {
                if (CanBuild(type) && !type.HelicoptersOnly && (field == null || type.Width * type.Depth < field.Width * field.Depth)) field = type;
            }
            if (field == null) return false;
            var craft = RivalCraft(Settings.planes, t => !(t.jet && field.ShortRunway), null);
            if (craft == null) return false;
            int cost = craft.price + 2 * AirportPrice(field);
            if (Company.Money + MaxLoan - Company.Loan < Price(cost) * 1.1) return false;

            if (!AirportSite(a, field, out var from) || !AirportSite(b, field, out var to)) return false;
            if (!Afford(Price(cost) * 1.1)) return false;
            if (!BuildAirport(from, field).Ok) return false;
            if (!BuildAirport(to, field).Ok)
            {
                RemoveAirport(from);
                return false;
            }
            return BuyRivalPlane(AirportAt(from), AirportAt(to), craft);
        }

        /// <summary>Level open ground for an airport close to the middle of a town.</summary>
        private bool AirportSite(Town town, AirportType type, out TileCoord corner)
        {
            corner = default;
            if (!AllowsNewStation(town.Centre).Ok) return false;
            if (CouncilsObject && airports.FindAll(p => p.Town == town).Count >= Settings.airportsPerTown) return false;
            // Near enough for the houses to use it.
            int reach = type.Catchment + 5, best = int.MaxValue;
            for (int y = town.Centre.Y - reach - type.Depth; y <= town.Centre.Y + reach; y++)
            {
                for (int x = town.Centre.X - reach - type.Width; x <= town.Centre.X + reach; x++)
                {
                    var at = new TileCoord(x, y);
                    var middle = at.Offset(type.Width / 2, type.Depth / 2);
                    int far = middle.ManhattanDistance(town.Centre);
                    if (far >= best || !NearCentre(town, middle, reach) || !Map.Contains(at)) continue;
                    bool fits = true;
                    for (int dy = 0; fits && dy < type.Depth; dy++)
                    {
                        for (int dx = 0; fits && dx < type.Width; dx++)
                        {
                            var tile = at.Offset(dx, dy);
                            fits = Map.Contains(tile) && (Map[tile] == TileType.Grass || Map[tile] == TileType.Trees) && Map.IsFlat(tile)
                                && Map.TileHeight(tile) == Map.TileHeight(at) && !Map.UnderBridge(tile);
                        }
                    }
                    if (!fits || NearestTown(at) != town || !AllowsNewStation(at).Ok) continue;
                    corner = at;
                    best = far;
                }
            }
            return best < int.MaxValue;
        }

        private bool BuyRivalPlane(Airport from, Airport to, CraftType type)
        {
            if (!BuyAircraft(from.Tile, type).Ok) return false;
            var plane = aircraft[aircraft.Count - 1];
            AddAircraftOrder(plane, from.Tile);
            AddAircraftOrder(plane, to.Tile);
            StartStopAircraft(plane);
            return true;
        }

        private bool AddPlaneWhereNeeded()
        {
            foreach (var first in aircraft)
            {
                if (first.Owner != acting.Id || first.CargoId != null || first.Orders.All.Count < 2) continue;
                var from = AirportAt(first.Orders.All[0].Tile);
                var to = AirportAt(first.Orders.All[1].Tile);
                if (from == null || to == null) continue;
                int running = aircraft.Count(p => p.Owner == acting.Id && p.Orders.All.Count > 0 && p.Orders.All[0].Tile.Equals(from.Tile));
                // Fewer than it has gates, so that they need not circle.
                if (running >= from.Type.Gates || Math.Max(from.Waiting, to.Waiting) < first.Capacity * 2) continue;
                return Company.Money >= Price(first.Type.price) && BuyRivalPlane(from, to, first.Type);
            }
            return false;
        }

        // Sea.

        /// <summary>A dock that could be built, or one already there for anyone to use.</summary>
        private readonly struct DockSite
        {
            public readonly TileCoord Tile;
            public readonly TileCoord Berth;

            public DockSite(TileCoord tile, TileCoord berth)
            {
                Tile = tile;
                Berth = berth;
            }
        }

        private List<DockSite> DockSites(Predicate<TileCoord> near, List<SearchArea> areas)
        {
            var sites = new List<DockSite>();
            // An oil rig has its own, which anyone may use.
            foreach (var dock in docks)
            {
                if (dock.Owner == Nobody && near(dock.Tile)) sites.Add(new DockSite(dock.Tile, dock.Berth));
            }
            if (sites.Count > 0) return sites;
            foreach (var tile in SiteSearchTiles(near, areas))
            {
                if (Map[tile] != TileType.Grass && Map[tile] != TileType.Trees) continue;
                if (Map.SlopeAt(tile) == Slope.Other || Map.UnderBridge(tile)) continue;
                // The first water beside it is where the berth would be.
                foreach (var next in Map.Neighbours(tile))
                {
                    if (Map[next] != TileType.Water || !Map.IsFlat(next) || Map.TileHeight(next) != Map.TileHeight(tile)) continue;
                    if (DockAt(next) != null || buoys.Contains(next)) continue;
                    if (near(tile) && AllowsNewStation(tile).Ok) sites.Add(new DockSite(tile, next));
                    break;
                }
            }
            return sites;
        }

        private bool BuildCargoShips(Industry source, string cargo)
        {
            if (truckStops.Exists(s => source.Within(s.Tile, Settings.stopCatchmentTiles))
                || railStations.Exists(s => s.Tiles.Any(t => source.Within(t, Settings.stationCatchmentTiles)))) return false;
            if (ships.Exists(s => s.Orders.All.Any(o => source.Within(o.Tile, Settings.dockCatchmentTiles)))) return false;
            int reach = Settings.dockCatchmentTiles;
            var home = source.Cells[0];
            return BuildShipRoute(t => source.Within(t, reach),
                t => home.ManhattanDistance(t) >= ShortestVoyage && !source.Within(t, reach * 2) && Cargo.Accepts(t, reach, cargo),
                new List<SearchArea> { SearchArea.Around(source, reach) }, Destinations(source, cargo, reach, ShortestVoyage), cargo);
        }

        private bool BuildFerry(Town a, Town b)
        {
            int reach = Settings.dockCatchmentTiles;
            if (docks.Exists(d => d.Owner != Nobody && (NearCentre(a, d.Tile, reach) || NearCentre(b, d.Tile, reach)))) return false;
            return BuildShipRoute(t => NearCentre(a, t, reach), t => NearCentre(b, t, reach), Around(a.Centre, reach), Around(b.Centre, reach), null);
        }

        /// <summary>Two docks on the same water, a depot near the first and a ship; for people if the cargo is null.</summary>
        private bool BuildShipRoute(Predicate<TileCoord> atStart, Predicate<TileCoord> atEnd,
            List<SearchArea> startAreas, List<SearchArea> endAreas, string cargo)
        {
            var craft = RivalCraft(Settings.ships, t => true, cargo);
            if (craft == null) return false;
            int cost = craft.price + 2 * Settings.dockCost + Settings.shipDepotCost;
            if (Company.Money + MaxLoan - Company.Loan < Price(cost) * 1.1) return false;
            var starts = DockSites(atStart, startAreas);
            if (starts.Count == 0) return false;
            var ends = DockSites(atEnd, endAreas);
            if (ends.Count == 0) return false;

            // A few places to start from are enough, as each search covers a whole stretch of water.
            for (int i = 0; i < starts.Count && i < 3; i++)
            {
                var start = starts[i];
                var water = WaterFrom(start.Berth, ends);
                foreach (var end in ends)
                {
                    if (start.Berth.Equals(end.Berth) || start.Tile.Equals(end.Tile) || !water.Contains(end.Berth)) continue;
                    if (!ShipDepotSite(start, end, out var depot)) break;
                    if (!Afford(Price(cost) * 1.1)) return false;
                    var from = DockAt(start.Tile) ?? (BuildDock(start.Tile).Ok ? DockAt(start.Tile) : null);
                    if (from == null) return false;
                    var to = DockAt(end.Tile) ?? (BuildDock(end.Tile).Ok ? DockAt(end.Tile) : null);
                    if (to == null || !BuildShipDepot(depot).Ok || !BuyRivalShip(depot, craft, cargo, from, to))
                    {
                        if (from.Owner == acting.Id) RemoveWaterWork(from.Tile);
                        if (to != null && to.Owner == acting.Id) RemoveWaterWork(to.Tile);
                        return false;
                    }
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The water a ship could sail to from here, nearest first. It stops once it has found every
        /// berth asked about, or has covered as much as a small map holds: a sea of a large map has
        /// millions of tiles.
        /// </summary>
        private HashSet<TileCoord> WaterFrom(TileCoord from, List<DockSite> ends)
        {
            var sought = new HashSet<TileCoord>();
            foreach (var end in ends) sought.Add(end.Berth);
            sought.Remove(from);
            var found = new HashSet<TileCoord> { from };
            var open = new Queue<TileCoord>();
            open.Enqueue(from);
            while (open.Count > 0 && sought.Count > 0 && found.Count < SearchWholeMapUpTo)
            {
                var here = open.Dequeue();
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        var next = here.Offset(dx, dy);
                        if ((dx != 0 || dy != 0) && ShipLink(here, next) && found.Add(next))
                        {
                            sought.Remove(next);
                            open.Enqueue(next);
                        }
                    }
                }
            }
            return found;
        }

        private bool ShipDepotSite(DockSite start, DockSite end, out TileCoord depot)
        {
            for (int reach = 2; reach <= 4; reach++)
            {
                for (int dy = -reach; dy <= reach; dy++)
                {
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        depot = start.Berth.Offset(dx, dy);
                        if (!Map.Contains(depot) || Map[depot] != TileType.Water || !Map.IsFlat(depot) || depot.Equals(start.Berth) || depot.Equals(end.Berth)) continue;
                        if (DockAt(depot) != null || buoys.Contains(depot) || Map.UnderBridge(depot) || !MayChange(Map.OwnerAt(depot)).Ok) continue;
                        var tile = depot;
                        if (ships.Exists(s => s.State != CraftState.InDepot && s.Uses(tile))) continue;
                        if (FindWaterRoute(depot, start.Berth) != null) return true;
                    }
                }
            }
            depot = default;
            return false;
        }

        private bool BuyRivalShip(TileCoord depot, CraftType type, string cargo, Dock from, Dock to)
        {
            if (!BuyShip(depot, type, cargo).Ok) return false;
            var ship = ships[ships.Count - 1];
            AddShipOrder(ship, from.Tile);
            AddShipOrder(ship, to.Tile);
            if (cargo != null) ship.Orders.All[0].FullLoad = true;
            StartStopShip(ship);
            return true;
        }

        private bool AddShipWhereNeeded()
        {
            foreach (var first in ships)
            {
                if (first.Owner != acting.Id || first.Orders.All.Count < 2 || !shipDepots.Contains(first.Depot)) continue;
                var from = DockAt(first.Orders.All[0].Tile);
                var to = DockAt(first.Orders.All[1].Tile);
                if (from == null || to == null) continue;
                int running = ships.Count(s => s.Owner == acting.Id && s.Orders.All.Count > 0 && s.Orders.All[0].Tile.Equals(first.Orders.All[0].Tile));
                if (running >= MostShipsPerRoute) continue;
                int waiting = first.CargoId == null ? Math.Max(from.Waiting, to.Waiting) : from.Cargo.Waiting(first.CargoId);
                if (waiting < first.Capacity * 2) continue;
                return Company.Money >= Price(first.Type.price) && BuyRivalShip(first.Depot, first.Type, first.CargoId, from, to);
            }
            return false;
        }
    }
}
