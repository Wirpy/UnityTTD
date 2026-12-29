using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityTTD.Core
{
    /// <summary>The ship and air routes of computer companies. Prices and speeds come from the game's data.</summary>
    public partial class Simulation
    {
        private const int ShortestFlight = 24;
        /// <summary>Helicopters are worth it for shorter trips than aeroplanes.</summary>
        private const int ShortestHop = 16;
        /// <summary>How far a corner may be moved to make room for an airport.</summary>
        private const int MostLevelling = 2;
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
            if (field == null || !RoomFor(VehicleKind.Aircraft).Ok) return false;
            var craft = RivalCraft(Settings.planes, t => !(t.jet && field.ShortRunway), null);
            if (craft == null) return false;
            int cost = craft.price + 2 * AirportPrice(field);
            if (Company.Money + MaxLoan - Company.Loan < Price(cost) * 1.1) return false;

            if (!AirportSite(a, field, out var from, out int levelFrom) || !AirportSite(b, field, out var to, out int levelTo)) return false;
            return BuildAirports(from, field, levelFrom, to, field, levelTo, cost)
                && BuyRivalPlane(AirportAt(from.Corner), AirportAt(to.Corner), craft, null);
        }

        /// <summary>Somewhere an airport could go, and the height to level it to, or -1 if it is level already.</summary>
        private readonly struct AirfieldSite
        {
            public readonly TileCoord Corner;
            public readonly int Height;

            public AirfieldSite(TileCoord corner, int height)
            {
                Corner = corner;
                Height = height;
            }
        }

        /// <summary>Levels the ground if need be and builds both airports, or neither.</summary>
        private bool BuildAirports(AirfieldSite from, AirportType first, int levelFrom, AirfieldSite to, AirportType second, int levelTo, int cost)
        {
            // Two that would get in each other's way.
            if (from.Corner.X < to.Corner.X + second.Width && to.Corner.X < from.Corner.X + first.Width
                && from.Corner.Y < to.Corner.Y + second.Depth && to.Corner.Y < from.Corner.Y + first.Depth) return false;
            if (!Afford(Price(cost + (levelFrom + levelTo) * Settings.terraformCost) * 1.1)) return false;
            void Level(AirfieldSite site, AirportType type)
            {
                if (site.Height >= 0) LevelLand(site.Corner, site.Corner.Offset(type.Width - 1, type.Depth - 1), site.Height);
            }
            Level(from, first);
            if (!BuildAirport(from.Corner, first).Ok) return false;
            Level(to, second);
            if (!BuildAirport(to.Corner, second).Ok)
            {
                RemoveAirport(from.Corner);
                return false;
            }
            return true;
        }

        private bool AirportSite(Town town, AirportType type, out AirfieldSite site, out int corners) =>
            AirportSite(town.Centre, town, type.Catchment + 5, type, at => true, out site, out corners);

        /// <summary>
        /// Open ground for an airport close to a place: level already if there is any, or else what
        /// takes the least digging. <paramref name="corners"/> is how much digging that is.
        /// </summary>
        private bool AirportSite(TileCoord near, Town town, int reach, AirportType type, Predicate<TileCoord> suits,
            out AirfieldSite site, out int corners)
        {
            site = default;
            corners = 0;
            if (town != null && CouncilsObject && !Settings.airportNoise
                && airports.FindAll(p => p.Town == town).Count >= Settings.airportsPerTown) return false;
            int best = int.MaxValue, digging = int.MaxValue;
            for (int y = near.Y - reach - type.Depth; y <= near.Y + reach; y++)
            {
                for (int x = near.X - reach - type.Width; x <= near.X + reach; x++)
                {
                    var at = new TileCoord(x, y);
                    var middle = at.Offset(type.Width / 2, type.Depth / 2);
                    int far = middle.ManhattanDistance(near);
                    if (Math.Max(Math.Abs(middle.X - near.X), Math.Abs(middle.Y - near.Y)) > reach || !Map.Contains(at)) continue;
                    // Nothing level beats nothing to dig; after that the nearest.
                    if (digging == 0 && far >= best) continue;
                    if (!FieldFits(at, type, out int height, out int work)) continue;
                    if (work > digging || work == digging && far >= best) continue;
                    if (!AllowsNewStation(at).Ok || !suits(at)) continue;
                    var there = NearestTown(at);
                    if (town != null && there != town) continue;
                    if (Settings.airportNoise && TownNoise(there) + NoiseAt(type, at, there) > AllowedNoise(there)) continue;
                    site = new AirfieldSite(at, height);
                    best = far;
                    digging = work;
                }
            }
            if (best == int.MaxValue) return false;
            corners = digging;
            return true;
        }

        /// <summary>
        /// Whether an airport could stand with this corner: on level open ground (height -1), or on
        /// open ground that can be levelled by moving corners, <paramref name="work"/> steps in all.
        /// </summary>
        private bool FieldFits(TileCoord at, AirportType type, out int height, out int work)
        {
            height = -1;
            work = 0;
            bool Open(TileCoord t) => Map.Contains(t) && (Map[t] == TileType.Grass || Map[t] == TileType.Trees)
                && !Map.UnderBridge(t) && Map.SpanAt(t) == null && Map.LayersAt(t).Count == 0;
            bool level = true;
            for (int dy = 0; dy < type.Depth; dy++)
            {
                for (int dx = 0; dx < type.Width; dx++)
                {
                    var tile = at.Offset(dx, dy);
                    if (!Open(tile)) return false;
                    level &= Map.IsFlat(tile) && Map.TileHeight(tile) == Map.TileHeight(at);
                }
            }
            if (level) return true;

            var heights = new List<int>();
            for (int y = at.Y; y <= at.Y + type.Depth; y++)
            {
                for (int x = at.X; x <= at.X + type.Width; x++) heights.Add(Map.CornerHeight(x, y));
            }
            heights.Sort();
            // The middle height takes the least work. Never down to the sea, which would flood it.
            int target = Math.Max(1, heights[heights.Count / 2]);
            if (target - heights[0] > MostLevelling || heights[heights.Count - 1] - target > MostLevelling) return false;
            // Ground round about moves too, so nothing may stand there.
            for (int dy = -MostLevelling; dy < type.Depth + MostLevelling; dy++)
            {
                for (int dx = -MostLevelling; dx < type.Width + MostLevelling; dx++)
                {
                    if (!Open(at.Offset(dx, dy))) return false;
                }
            }
            height = target;
            foreach (int h in heights) work += Math.Abs(h - target);
            return true;
        }

        private bool BuyRivalPlane(Airport from, Airport to, CraftType type, string cargo)
        {
            if (!BuyAircraft(from.Tile, type, cargo).Ok) return false;
            var plane = aircraft[aircraft.Count - 1];
            AddAircraftOrder(plane, from.Tile);
            AddAircraftOrder(plane, to.Tile);
            if (cargo != null) plane.Orders.All[0].FullLoad = true;
            StartStopAircraft(plane);
            return true;
        }

        // Helicopters.

        /// <summary>A pad with a hangar at one town, and a heliport or another pad at the other.</summary>
        private bool BuildHelicopterRoute(Town a, Town b)
        {
            bool Served(Town town) => airports.Exists(p => p.Owner == acting.Id && p.Town == town);
            if (Served(a) || Served(b)) return false;
            AirportType home = null, pad = null;
            foreach (var type in AirportType.All)
            {
                if (!CanBuild(type) || !type.HelicoptersOnly) continue;
                if (type.HasHangar && (home == null || type.Width * type.Depth < home.Width * home.Depth)) home = type;
                if (pad == null || type.Width * type.Depth < pad.Width * pad.Depth) pad = type;
            }
            if (home == null) return false;
            var craft = RivalCraft(Settings.planes, t => t.helicopter, null);
            if (craft == null) return false;
            int cost = craft.price + AirportPrice(home) + AirportPrice(pad);
            if (Company.Money + MaxLoan - Company.Loan < Price(cost) * 1.1) return false;
            if (!AirportSite(a, home, out var from, out int levelFrom) || !AirportSite(b, pad, out var to, out int levelTo)) return false;
            return BuildAirports(from, home, levelFrom, to, pad, levelTo, cost)
                && BuyRivalPlane(AirportAt(from.Corner), AirportAt(to.Corner), craft, null);
        }

        // Cargo planes.

        /// <summary>The cargoes OpenTTD's aircraft can be fitted for, besides people and mail.</summary>
        private static bool FliesWell(string cargo) => cargo == "goods" || cargo == "valuables";

        /// <summary>An airfield by an industry, another by a town far off that takes what it makes.</summary>
        private bool BuildCargoPlanes(Industry source, string cargo)
        {
            if (!FliesWell(cargo)) return false;
            AirportType field = null;
            foreach (var type in AirportType.All)
            {
                if (CanBuild(type) && !type.HelicoptersOnly && (field == null || type.Width * type.Depth < field.Width * field.Depth)) field = type;
            }
            if (field == null || !RoomFor(VehicleKind.Aircraft).Ok) return false;
            var craft = RivalCraft(Settings.planes, t => !(t.jet && field.ShortRunway) && !t.helicopter, cargo);
            if (craft == null) return false;
            int cost = craft.price + 2 * AirportPrice(field);
            if (Company.Money + MaxLoan - Company.Loan < Price(cost) * 1.1) return false;

            // How far the airport's catchment goes from its middle.
            int reach = field.Catchment + Math.Max(field.Width, field.Depth) / 2;
            TileCoord Middle(TileCoord at) => at.Offset(field.Width / 2, field.Depth / 2);
            var home = source.Cells[0];
            if (!AirportSite(home, null, reach, field, at => source.Within(Middle(at), reach), out var from, out int levelFrom)) return false;
            // The farthest towns first, as they pay best.
            foreach (var town in Towns.OrderByDescending(t => t.Centre.ManhattanDistance(home)).Take(3))
            {
                if (town.Centre.ManhattanDistance(home) < ShortestFlight) break;
                if (!AirportSite(town.Centre, town, field.Catchment + 5, field,
                    at => !source.Within(Middle(at), reach * 2) && Cargo.Accepts(Middle(at), reach, cargo), out var to, out int levelTo)) continue;
                return BuildAirports(from, field, levelFrom, to, field, levelTo, cost)
                    && BuyRivalPlane(AirportAt(from.Corner), AirportAt(to.Corner), craft, cargo);
            }
            return false;
        }

        private bool AddPlaneWhereNeeded()
        {
            foreach (var first in aircraft)
            {
                if (first.Owner != acting.Id || first.Orders.All.Count < 2) continue;
                var from = AirportAt(first.Orders.All[0].Tile);
                var to = AirportAt(first.Orders.All[1].Tile);
                if (from == null || to == null) continue;
                int running = aircraft.Count(p => p.Owner == acting.Id && p.Orders.All.Count > 0 && p.Orders.All[0].Tile.Equals(from.Tile));
                // Fewer than it has gates, so that they need not circle.
                // Nor more than the smaller end has room for.
                int waiting = first.CargoId == null ? Math.Max(from.Waiting, to.Waiting) : from.Cargo.Waiting(first.CargoId);
                if (running >= Math.Min(from.Type.Gates, to.Type.Gates) + (from.Type.HelicoptersOnly ? 1 : 0) || waiting < first.Capacity * 2) continue;
                return Company.Money >= Price(first.Type.price) && BuyRivalPlane(from, to, first.Type, first.CargoId);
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
                    return OpenShipRoute(start, end, depot, null, craft, cargo, cost);
                }
            }
            // No two on the same water: dig from one water to another.
            int tries = 0;
            for (int i = 0; i < starts.Count && i < 3; i++)
            {
                var start = starts[i];
                foreach (var end in ends)
                {
                    if (tries >= CanalTries) return false;
                    if (start.Berth.Equals(end.Berth) || start.Tile.Equals(end.Tile)
                        || start.Berth.ManhattanDistance(end.Berth) > LongestCanalVoyage) continue;
                    tries++;
                    var works = PlanCanal(start, end);
                    if (works == null || !ShipDepotSite(start, end, out var depot, throughWater: false)) continue;
                    int dug = 0;
                    foreach (var work in works) dug += work.Lock ? Settings.lockCost : Settings.canalCost;
                    return OpenShipRoute(start, end, depot, works, craft, cargo, cost + dug);
                }
            }
            return false;
        }

        /// <summary>Builds the docks, any canal between them, the depot and the ship, or takes it all up again.</summary>
        private bool OpenShipRoute(DockSite start, DockSite end, TileCoord depot, List<(TileCoord Tile, bool Lock)> works,
            CraftType craft, string cargo, int cost)
        {
            if (!Afford(Price(cost) * 1.1)) return false;
            var from = DockAt(start.Tile) ?? (BuildDock(start.Tile).Ok ? DockAt(start.Tile) : null);
            if (from == null) return false;
            var to = DockAt(end.Tile) ?? (BuildDock(end.Tile).Ok ? DockAt(end.Tile) : null);
            var dug = new List<TileCoord>();
            bool done = to != null;
            foreach (var work in works ?? new List<(TileCoord Tile, bool Lock)>())
            {
                if (!done) break;
                done = (work.Lock ? BuildLock(work.Tile) : BuildCanal(work.Tile)).Ok;
                if (done) dug.Add(work.Tile);
            }
            done = done && FindWaterRoute(from.Berth, to.Berth) != null && BuildShipDepot(depot).Ok
                && BuyRivalShip(depot, craft, cargo, from, to);
            if (done) return true;
            if (shipDepots.Contains(depot) && MayChange(Map.OwnerAt(depot)).Ok) RemoveWaterWork(depot);
            foreach (var tile in dug) RemoveWaterWork(tile);
            if (from.Owner == acting.Id) RemoveWaterWork(from.Tile);
            if (to != null && to.Owner == acting.Id) RemoveWaterWork(to.Tile);
            return false;
        }

        /// <summary>How many canal tiles and locks a computer company will dig for one route.</summary>
        private const int LongestCanal = 16;
        private const int LongestCanalVoyage = 64;
        private const int CanalTries = 4;
        private const int CanalWeight = 10;
        private const int LockWeight = 30;
        private const int MostCanalSteps = 6000;

        /// <summary>
        /// The canal tiles and locks that would join one berth's water to the other's, or null if
        /// there is no short way. Canals run level over open ground, and locks take them up or down.
        /// </summary>
        private List<(TileCoord Tile, bool Lock)> PlanCanal(DockSite start, DockSite end)
        {
            var open = new PlanQueue();
            var nodes = new List<(TileCoord tile, int back, int cost, int dug, TileCoord? gate)>();
            var best = new Dictionary<TileCoord, int>();
            void Push(int back, TileCoord tile, int cost, int dug, TileCoord? gate)
            {
                if (dug > LongestCanal || best.TryGetValue(tile, out var known) && known <= cost) return;
                best[tile] = cost;
                open.Add(cost, nodes.Count);
                nodes.Add((tile, back, cost, dug, gate));
            }
            bool Diggable(TileCoord t) => Map.Contains(t) && OpenForCompany(t) && !Map.UnderBridge(t) && Map.SpanAt(t) == null
                && Map.LayersAt(t).Count == 0 && !t.Equals(start.Tile) && !t.Equals(end.Tile);

            Push(-1, start.Berth, 0, 0, null);
            for (int steps = 0; open.Count > 0 && steps < MostCanalSteps; steps++)
            {
                int index = open.Take();
                var node = nodes[index];
                if (node.cost > best[node.tile]) continue;
                if (node.tile.Equals(end.Berth))
                {
                    var works = new List<(TileCoord Tile, bool Lock)>();
                    var used = new HashSet<TileCoord>();
                    for (int i = index; i >= 0; i = nodes[i].back)
                    {
                        var at = nodes[i];
                        // A way that doubles back on itself at another height would not work.
                        if (!used.Add(at.tile) || at.gate.HasValue && !used.Add(at.gate.Value)) return null;
                        if (Map[at.tile] != TileType.Water && !ShipCanEnter(at.tile)) works.Add((at.tile, false));
                        if (at.gate.HasValue && Map[at.gate.Value] != TileType.Lock) works.Add((at.gate.Value, true));
                    }
                    works.Reverse();
                    return works.Count == 0 ? null : works;
                }

                var here = node.tile;
                int height = Map.TileHeight(here);
                foreach (var side in Track.Sides)
                {
                    var next = Track.Next(here, side);
                    if (!Map.Contains(next)) continue;
                    if (ShipCanEnter(next))
                    {
                        // Water that is there already, or a canal already dug.
                        if (Map[next] != TileType.Lock && Map[next] != TileType.Aqueduct && Map.TileHeight(next) == height)
                        {
                            Push(index, next, node.cost + 1, node.dug, null);
                        }
                        continue;
                    }
                    if (!Diggable(next)) continue;
                    if (Map.IsFlat(next))
                    {
                        if (Map.TileHeight(next) == height) Push(index, next, node.cost + CanalWeight, node.dug + 1, null);
                        continue;
                    }
                    // A lock: straight over a slope to flat ground or water a level away.
                    bool alongX = side == Side.East || side == Side.West;
                    if (Map.SlopeAt(next) != (alongX ? Slope.AlongX : Slope.AlongY)) continue;
                    var far = Track.Next(next, side);
                    if (!Map.Contains(far) || !Map.IsFlat(far)) continue;
                    int low = Map.TileHeight(next);
                    bool forward = side == Side.East || side == Side.North;
                    int ahead = Map.CornerHeight(next.X + (alongX && forward ? 1 : 0), next.Y + (!alongX && forward ? 1 : 0));
                    int before = ahead > low ? low : low + 1, after = ahead > low ? low + 1 : low;
                    if (height != before || Map.TileHeight(far) != after) continue;
                    bool wet = ShipCanEnter(far) && Map[far] != TileType.Lock && Map[far] != TileType.Aqueduct;
                    if (!wet && !Diggable(far)) continue;
                    Push(index, far, node.cost + LockWeight + (wet ? 1 : CanalWeight), node.dug + (wet ? 1 : 2), next);
                }
            }
            return null;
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

        private bool ShipDepotSite(DockSite start, DockSite end, out TileCoord depot, bool throughWater = true)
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
                        if (FindWaterRoute(depot, start.Berth) != null && (!throughWater || FindWaterRoute(depot, end.Berth) != null)) return true;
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
