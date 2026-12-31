using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Canals, locks, docks, buoys, ship depots and ships.</summary>
    public partial class Simulation
    {
        /// <summary>The industry that stands in the water and has a dock of its own.</summary>
        private const string OilRig = "oil_rig";
        /// <summary>Ships crawl while a lock fills or empties.</summary>
        private const float LockSpeed = 0.3f;

        private readonly List<Dock> docks = new List<Dock>();
        private readonly List<TileCoord> shipDepots = new List<TileCoord>();
        private readonly List<TileCoord> buoys = new List<TileCoord>();
        private readonly List<Ship> ships = new List<Ship>();
        internal Ship ShipWithId(int id) => ships.Find(s => s.Id == id);

        public IReadOnlyList<Dock> Docks => docks;
        public IReadOnlyList<TileCoord> ShipDepots => shipDepots;
        public IReadOnlyList<TileCoord> Buoys => buoys;
        public IReadOnlyList<Ship> Ships => ships;

        public Dock DockAt(TileCoord tile) => docks.Find(d => d.Tile.Equals(tile) || d.Berth.Equals(tile));

        /// <summary>Flat water, a ship depot or a lock.</summary>
        public bool ShipCanEnter(TileCoord tile)
        {
            if (!Map.Contains(tile)) return false;
            var type = Map[tile];
            if (type == TileType.Lock || type == TileType.Aqueduct) return true;
            return (type == TileType.Water || type == TileType.ShipDepot) && Map.IsFlat(tile);
        }

        /// <summary>Whether a ship can sail straight from one tile to the one beside it or at its corner.</summary>
        private bool ShipLink(TileCoord a, TileCoord b)
        {
            if (!ShipCanEnter(a) || !ShipCanEnter(b)) return false;
            if (Map[a] == TileType.Aqueduct || Map[b] == TileType.Aqueduct) return AqueductLink(a, b);
            int dx = b.X - a.X, dy = b.Y - a.Y;
            if (Math.Abs(dx) > 1 || Math.Abs(dy) > 1) return false;
            bool aLock = Map[a] == TileType.Lock, bLock = Map[b] == TileType.Lock;
            if (aLock || bLock)
            {
                if (aLock && bLock || dx != 0 && dy != 0) return false;
                var gate = aLock ? a : b;
                var water = aLock ? b : a;
                // Only in at one end and out at the other, at the height of that end.
                bool alongX = Map.SlopeAt(gate) == Slope.AlongX;
                if (alongX != (dx != 0)) return false;
                int low = Map.TileHeight(gate);
                bool upper = alongX
                    ? Map.CornerHeight(water.X > gate.X ? gate.X + 1 : gate.X, gate.Y) > low
                    : Map.CornerHeight(gate.X, water.Y > gate.Y ? gate.Y + 1 : gate.Y) > low;
                return Map.TileHeight(water) == low + (upper ? 1 : 0);
            }
            if (Map.TileHeight(a) != Map.TileHeight(b)) return false;
            // No cutting across a corner of land.
            return dx == 0 || dy == 0 || (ShipCanEnter(a.Offset(dx, 0)) && ShipCanEnter(a.Offset(0, dy))
                && Map[a.Offset(dx, 0)] != TileType.Aqueduct && Map[a.Offset(0, dy)] != TileType.Aqueduct);
        }

        /// <summary>The shortest way over water, both ends included, or null if there is none.</summary>
        public List<TileCoord> FindWaterRoute(TileCoord from, TileCoord to)
        {
            if (!ShipCanEnter(from) || !ShipCanEnter(to)) return null;
            var distance = new Dictionary<TileCoord, float> { { from, 0f } };
            var cameFrom = new Dictionary<TileCoord, TileCoord>();
            var open = new SortedSet<(float, int, int)> { (0f, from.X, from.Y) };
            while (open.Count > 0)
            {
                var nearest = open.Min;
                open.Remove(nearest);
                var current = new TileCoord(nearest.Item2, nearest.Item3);
                if (current.Equals(to))
                {
                    var path = new List<TileCoord> { current };
                    while (!current.Equals(from))
                    {
                        current = cameFrom[current];
                        path.Add(current);
                    }
                    path.Reverse();
                    return path;
                }
                void Try(TileCoord next)
                {
                    float total = distance[current] + PathFinder.StepLength(current, next);
                    if (distance.TryGetValue(next, out var known))
                    {
                        if (known <= total) return;
                        open.Remove((known, next.X, next.Y));
                    }
                    distance[next] = total;
                    cameFrom[next] = current;
                    open.Add((total, next.X, next.Y));
                }
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        var next = current.Offset(dx, dy);
                        if ((dx != 0 || dy != 0) && ShipLink(current, next)) Try(next);
                    }
                }
                if (Map[current] == TileType.Aqueduct) Try(Map.SpanAt(current).Other(current));
            }
            return null;
        }

        public CommandResult BuildCanal(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (!OpenForCompany(tile)) return CommandResult.Fail("A canal needs open ground.");
            if (!Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);
            var result = Pay(Settings.canalCost);
            if (!result.Ok) return result;
            if (type == TileType.Trees) TreesCleared(tile);
            Map[tile] = TileType.Water;
            Map.SetCanal(tile, true);
            Map.SetOwner(tile, acting.Id);
            return result;
        }

        public CommandResult BuildLock(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (!OpenForCompany(tile)) return CommandResult.Fail("A lock needs open ground.");
            var slope = Map.SlopeAt(tile);
            if (slope != Slope.AlongX && slope != Slope.AlongY) return CommandResult.Fail("A lock goes on a slope that rises one way.");
            if (Map.UnderBridge(tile)) return CommandResult.Fail("A bridge is in the way.");
            var result = Pay(Settings.lockCost);
            if (!result.Ok) return result;
            if (type == TileType.Trees) TreesCleared(tile);
            Map[tile] = TileType.Lock;
            Map.SetOwner(tile, acting.Id);
            return result;
        }

        public CommandResult BuildDock(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (!OpenForCompany(tile)) return CommandResult.Fail("A dock goes on open ground beside water.");
            if (Map.SlopeAt(tile) == Slope.Other) return CommandResult.Fail("The shore is too rough for a dock.");
            if (Map.UnderBridge(tile)) return CommandResult.Fail("A bridge is in the way.");
            TileCoord? berth = null;
            foreach (var next in Map.Neighbours(tile))
            {
                if (Map[next] != TileType.Water || !Map.IsFlat(next) || Map.TileHeight(next) != Map.TileHeight(tile)) continue;
                if (DockAt(next) != null || buoys.Contains(next)) continue;
                berth = next;
                break;
            }
            if (berth == null) return CommandResult.Fail("A dock needs water beside it, at its own level.");
            var allowed = AllowsNewStation(tile);
            if (!allowed.Ok) return allowed;
            var result = Pay(Settings.dockCost);
            if (!result.Ok) return result;
            if (type == TileType.Trees) TreesCleared(tile);
            Map.SetOwner(tile, Nobody);
            Map[tile] = TileType.Dock;
            var dock = new Dock(NearestTown(tile), Cargo.AddStation(tile, Settings.dockCatchmentTiles), berth.Value, Settings.dockCatchmentTiles) { Owner = acting.Id };
            docks.Add(dock);
            JoinNeighbours(dock, dock.Tiles);
            JoinCargo(dock.Cargo, dock.Owner, dock.Tiles);
            UpdateHousesInReach();
            return result;
        }

        public CommandResult BuildShipDepot(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Water || !Map.IsFlat(tile)) return CommandResult.Fail("A ship depot is built on water.");
            if (DockAt(tile) != null || buoys.Contains(tile) || Map.UnderBridge(tile)) return CommandResult.Fail("Something is in the way.");
            if (ships.Exists(s => s.State != CraftState.InDepot && s.Uses(tile))) return CommandResult.Fail("A ship is in the way.");
            // Not on another company's canal.
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            var result = Pay(Settings.shipDepotCost);
            if (!result.Ok) return result;
            Map[tile] = TileType.ShipDepot;
            Map.SetOwner(tile, acting.Id);
            shipDepots.Add(tile);
            return result;
        }

        /// <summary>A mark in the water that ships can be ordered past.</summary>
        public CommandResult BuildBuoy(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Water || !Map.IsFlat(tile)) return CommandResult.Fail("A buoy floats on water.");
            if (DockAt(tile) != null || buoys.Contains(tile)) return CommandResult.Fail("Something is in the way.");
            var result = Pay(Settings.buoyCost);
            if (result.Ok) buoys.Add(tile);
            return result;
        }

        /// <summary>Removes a canal, lock, dock, buoy or ship depot.</summary>
        public CommandResult RemoveWaterWork(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            if (ships.Exists(s => s.Uses(tile))) return CommandResult.Fail("A ship is in the way.");
            if (Map[tile] == TileType.Aqueduct) return RemoveAqueduct(Map.SpanAt(tile));

            var dock = DockAt(tile);
            var allowed = MayChange(dock != null ? dock.Owner : Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            if (dock != null)
            {
                if (dock.Tile.Equals(dock.Berth)) return CommandResult.Fail("That dock belongs to the oil rig.");
                if (ships.Exists(s => s.Uses(dock.Berth))) return CommandResult.Fail("A ship is in the way.");
                var paid = Pay(Settings.removeDockCost);
                if (!paid.Ok) return paid;
                docks.Remove(dock);
                Cargo.RemoveStation(dock.Cargo);
                Map[dock.Tile] = TileType.Grass;
                UpdateHousesInReach();
                return paid;
            }

            if (buoys.Contains(tile))
            {
                var paid = Pay(Settings.removeBuoyCost);
                if (paid.Ok) buoys.Remove(tile);
                return paid;
            }

            var type = Map[tile];
            if (type == TileType.ShipDepot)
            {
                var paid = Pay(Settings.removeShipDepotCost);
                if (!paid.Ok) return paid;
                shipDepots.Remove(tile);
                Map[tile] = TileType.Water;
                if (!Map.IsCanal(tile)) Map.SetOwner(tile, Nobody);
                return paid;
            }
            if (type == TileType.Lock)
            {
                var paid = Pay(Settings.removeLockCost);
                if (paid.Ok)
                {
                    Map[tile] = TileType.Grass;
                    Map.SetOwner(tile, Nobody);
                }
                return paid;
            }
            if (type == TileType.Water && Map.IsCanal(tile))
            {
                if (docks.Exists(d => d.Berth.Equals(tile))) return CommandResult.Fail("A dock needs that water.");
                var paid = Pay(Settings.removeCanalCost);
                if (!paid.Ok) return paid;
                Map[tile] = TileType.Grass;
                Map.SetCanal(tile, false);
                Map.SetOwner(tile, Nobody);
                return paid;
            }
            // As in OpenTTD a river can be demolished, and the ground then raised. The town minds.
            if (type == TileType.Water && !IsSea(tile))
            {
                var paid = Pay(Settings.clearWaterCost);
                if (!paid.Ok) return paid;
                Map[tile] = TileType.Grass;
                Map.SetOwner(tile, Nobody);
                AuthorityAt(tile)?.ChangeRating(acting.Id, -25, Town.LowestRating);
                return paid;
            }
            return CommandResult.Fail("There is nothing of yours on the water there.");
        }


        /// <summary>Buys a ship in a ship depot, fitted for passengers (no cargo id) or for one cargo.</summary>
        public CommandResult BuyShip(TileCoord depot, CraftType type, string cargoId = null)
        {
            if (!shipDepots.Contains(depot)) return CommandResult.Fail("Ships are bought in a ship depot.");
            var allowed = MayChange(Map.OwnerAt(depot));
            if (!allowed.Ok) return allowed;
            var check = CanFit(type, cargoId);
            if (check.Ok) check = RoomFor(VehicleKind.Ship);
            if (!check.Ok) return check;
            var result = Pay(type.price, FinanceCategory.Vehicles);
            if (result.Ok) ships.Add(new Ship(type, cargoId, depot, Price(type.price)) { Id = nextVehicleId++, Owner = acting.Id, Number = NextNumber(VehicleKind.Ship) });
            return result;
        }

        private CommandResult CanFit(CraftType type, string cargoId)
        {
            if (!CanBuy(type)) return CommandResult.Fail($"The {type.name.ToLowerInvariant()} is not available yet.");
            if (cargoId == null)
            {
                return type.Carries(null) ? CommandResult.Success : CommandResult.Fail("It does not carry passengers.");
            }
            if (!type.Carries(cargoId) || Cargo.Content.Cargo(cargoId) == null) return CommandResult.Fail("It does not carry that.");
            return CommandResult.Success;
        }

        /// <summary>Adds a dock, ship depot or buoy to a ship's orders.</summary>
        public CommandResult AddShipOrder(Ship ship, TileCoord tile)
        {
            var dock = DockAt(tile);
            var allowed = MayChange(dock != null ? dock.Owner : shipDepots.Contains(tile) ? Map.OwnerAt(tile) : Nobody);
            if (!allowed.Ok) return allowed;
            if (dock != null) ship.Orders.Add(new Order(dock.Tile));
            else if (shipDepots.Contains(tile)) ship.Orders.Add(new Order(tile, OrderKind.Depot));
            else if (buoys.Contains(tile)) ship.Orders.Add(new Order(tile, OrderKind.Waypoint));
            else return CommandResult.Fail("Click a dock, a buoy or a ship depot.");
            return CommandResult.Success;
        }

        public CommandResult StartStopShip(Ship ship)
        {
            if (ship.Started)
            {
                ship.Started = false;
                ship.Servicing = false;
                return CommandResult.Success;
            }
            ship.Orders.RestartClock();
            if (ship.Orders.All.Count == 0) return CommandResult.Fail("Give the ship orders first.");
            ship.Started = true;
            ship.Retry = 0f;
            return CommandResult.Success;
        }

        /// <summary>Sends a ship to the nearest ship depot it can reach, where it stops.</summary>
        public CommandResult SendShipToDepot(Ship ship)
        {
            if (ship.State == CraftState.InDepot) return CommandResult.Fail("It is already in a depot.");
            ship.GetSegment(out var from, out var to, out var fraction);
            var near = fraction > 0f ? to : from;
            List<TileCoord> best = null;
            foreach (var depot in shipDepots)
            {
                if (Map.OwnerAt(depot) != ship.Owner) continue;
                var path = FindWaterRoute(near, depot);
                if (path != null && (best == null || path.Count < best.Count)) best = path;
            }
            if (best == null) return CommandResult.Fail("No ship depot can be reached.");
            ship.Servicing = false;
            ship.HeadingToDepot = best[best.Count - 1];
            ship.Started = true;
            if (fraction > 0f) best.Insert(0, from);
            Sail(ship, best, fraction);
            return CommandResult.Success;
        }

        public CommandResult SellShip(Ship ship)
        {
            if (ship.State != CraftState.InDepot) return CommandResult.Fail("It has to be stopped in a depot to be sold.");
            if (ships.Remove(ship)) Company.Earn(ship.Value, FinanceCategory.Vehicles);
            return CommandResult.Success;
        }

        private static void Sail(Ship ship, List<TileCoord> path, float position)
        {
            ship.Path.Clear();
            ship.Path.AddRange(path);
            ship.Position = position;
            ship.State = CraftState.Moving;
        }

        /// <summary>Where a ship has to go for its current order, skipping orders to things since removed.</summary>
        private bool ShipTarget(Ship ship, out TileCoord target)
        {
            if (ship.HeadingToDepot.HasValue)
            {
                target = ship.HeadingToDepot.Value;
                if (shipDepots.Contains(target)) return true;
                ship.HeadingToDepot = null;
            }
            for (int i = 0; i < ship.Orders.All.Count; i++)
            {
                ship.Orders.Resolve(o => Holds(o, ship));
                if (ship.Orders.Current.Nearest && !shipDepots.Contains(ship.Orders.Current.Tile)) ship.Orders.Unsettle();
                if (!ship.Orders.Settle(() => NearestShipDepot(ship)))
                {
                    ship.Orders.Advance();
                    continue;
                }
                var order = ship.Orders.Current;
                target = order.Tile;
                if (order.Kind == OrderKind.Conditional) break;
                // A depot only wanted for a service that is not due is passed by.
                if (order.IsDepot && order.Depot == DepotChoice.ServiceIfNeeded && !ship.Upkeep.Due(Settings, Settings.shipServiceDays))
                {
                    ship.Orders.Advance();
                    continue;
                }
                var dock = DockAt(order.Tile);
                if (!order.IsDepot && dock != null)
                {
                    target = dock.Berth;
                    return true;
                }
                if (order.IsDepot ? shipDepots.Contains(target) : buoys.Contains(target)) return true;
                ship.Orders.Advance();
            }
            target = default;
            return false;
        }

        private void StepShips()
        {
            AddRigDocks();
            CrewRigs();
            foreach (var ship in ships)
            {
                acting = companies[ship.Owner];
                ship.Grow(StepSeconds);
                double cost = ship.Type.runningCostPerYear * RunningFactor * (StepSeconds / (Settings.daySeconds * 365.0));
                Company.SpendRunning(VehicleKind.Ship, cost);
                ship.ProfitThisYear -= cost;
                if (ship.Started && ship.State != CraftState.InDepot) ship.Orders.Clock(StepSeconds);
                if (ship.State != CraftState.InDepot)
                {
                    bool moving = ship.Started && ship.State == CraftState.Moving;
                    ship.Upkeep.Wear(StepSeconds, Settings, breakdownRandom, ship.State == CraftState.AtStation, !moving,
                        Upkeep.DeclineAt(ship.AgeDays, Settings.shipLifeYears), sturdy: true);
                }
                if (ship.BrokenDown) ship.Upkeep.Mend(StepSeconds);
                else StepShip(ship);
            }
        }

        private void StepShip(Ship ship)
        {
            if (ship.State == CraftState.AtStation)
            {
                if (!ship.Started) return;
                var order = ship.Orders.Current;
                var dock = order == null ? null : DockAt(order.Tile);
                double earned = 0;
                if (dock == null || !dock.Berth.Equals(ship.Tile)) ship.State = CraftState.Moving;
                else
                {
                    RefitCraft(ship, order, dock.Cargo);
                    var plan = ship.CargoId == null ? PassengerCall(ship, ship.Orders, dock) : CargoCall(ship, ship.Orders, dock.Cargo, ship.CargoId);
                    bool done = ship.Serve(StepSeconds, dock, Cargo, Settings, plan, ref earned);
                    CraftEarns(ship, earned);
                    // Early for its timetable, it waits.
                    if (!done || !ship.Orders.MayLeave(Settings.daySeconds)) return;
                    ship.Orders.Leaving(Settings.daySeconds);
                    ship.Orders.Advance();
                    ship.State = CraftState.Moving;
                    // Off to be serviced between calls, if there is a depot it can get to.
                    if (!ship.HeadingToDepot.HasValue && ship.Upkeep.Due(Settings, Settings.shipServiceDays) && SendShipToDepot(ship).Ok) ship.Servicing = true;
                }
            }
            if (!ship.Started) return;

            bool arrived = ship.Position >= ship.Path.Count - 1;
            if (ship.State != CraftState.Moving || arrived)
            {
                // A lost ship only looks again now and then, as finding a way is slow work.
                if (ship.State == CraftState.Lost && (ship.Retry -= StepSeconds) > 0f) return;
                if (!ShipTarget(ship, out var target))
                {
                    if (ship.State != CraftState.InDepot) ship.State = CraftState.Lost;
                    ship.Retry = 2f;
                    return;
                }
                var here = ship.Tile;
                if (here.Equals(target) && ship.State != CraftState.InDepot)
                {
                    ShipArrives(ship, here);
                    return;
                }
                var path = FindWaterRoute(here, target);
                if (path == null)
                {
                    ship.State = CraftState.Lost;
                    ship.Retry = 2f;
                    return;
                }
                if (path.Count == 1)
                {
                    Sail(ship, path, 0f);
                    ShipArrives(ship, here);
                    return;
                }
                Sail(ship, path, 0f);
            }

            ship.GetSegment(out var from, out var to, out _);
            // The way can be cut while the ship is on it.
            if (!ShipLink(from, to))
            {
                Sail(ship, new List<TileCoord> { ship.Tile }, 0f);
                return;
            }
            bool locking = Map[from] == TileType.Lock || Map[to] == TileType.Lock;
            float step = Math.Min(ship.Type.tilesPerSecond, OrderedSpeed(ship.Orders)) * (locking ? LockSpeed : 1f) * StepSeconds / PathFinder.StepLength(from, to);
            ship.Position = Math.Min((float)Math.Floor(ship.Position) + 1f, ship.Position + step);
        }

        private void ShipArrives(Ship ship, TileCoord here)
        {
            if (ship.HeadingToDepot.HasValue && ship.HeadingToDepot.Value.Equals(here))
            {
                ship.HeadingToDepot = null;
                // One called in to be replaced carries on; one the player sent in stops.
                ship.Started = ship.Servicing;
                ship.Upkeep.NewlyParked = !ship.Started;
                ship.Servicing = false;
                ship.Depot = here;
                ship.State = CraftState.InDepot;
                CraftInDepot(ship);
                return;
            }
            var order = ship.Orders.Current;
            var dock = order == null || order.IsDepot ? null : DockAt(order.Tile);
            // The orders may have changed on the way here.
            if (order == null || order.Kind == OrderKind.Conditional || !(dock != null ? dock.Berth : order.Tile).Equals(here))
            {
                ship.State = CraftState.Moving;
                return;
            }
            ship.Orders.Arrived(Settings.daySeconds);
            if (dock != null)
            {
                ship.Arrived();
                ship.State = CraftState.AtStation;
                return;
            }
            ship.Orders.Leaving(Settings.daySeconds);
            ship.Orders.Advance();
            ship.State = CraftState.Moving;
            if (!order.IsDepot) return;
            ship.Depot = here;
            RefitCraft(ship, order, null);
            if (order.Depot == DepotChoice.Stop)
            {
                ship.Started = false;
                ship.State = CraftState.InDepot;
                ship.Upkeep.NewlyParked = true;
            }
            else if (order.Depot == DepotChoice.Unbunch)
            {
                ship.Started = false;
                ship.State = CraftState.InDepot;
                ship.Orders.StartUnbunching();
            }
            CraftInDepot(ship);
        }

        /// <summary>As many people travel from an oil rig as from this many houses.</summary>
        private const int RigCrew = 12;

        /// <summary>As in OpenTTD, oil rigs have passengers: crews going ashore, once something calls for them.</summary>
        private void CrewRigs()
        {
            foreach (var dock in docks)
            {
                if (dock.Owner != Nobody || !dock.Served) continue;
                float crew = PassengersPerHouse * RigCrew * StepSeconds * dock.Rating / StationRating.Maximum;
                dock.Generate(crew, Settings.maxWaitingPassengers);
            }
        }

        /// <summary>Takes away the dock of a rig that is being pulled down. False if a ship is using it.</summary>
        private bool RemoveRigDock(Industry rig)
        {
            var dock = docks.Find(d => d.Tile.Equals(d.Berth) && rig.Within(d.Tile, 1));
            if (dock == null) return true;
            if (ships.Exists(s => s.Uses(dock.Berth))) return false;
            docks.Remove(dock);
            Cargo.RemoveStation(dock.Cargo);
            UpdateHousesInReach();
            return true;
        }

        /// <summary>An oil rig comes with a dock in the water beside it.</summary>
        private void AddRigDocks()
        {
            foreach (var industry in Cargo.Industries)
            {
                if (industry.Type.id != OilRig || docks.Exists(d => d.Tile.Equals(d.Berth) && industry.Within(d.Tile, 1))) continue;
                foreach (var cell in industry.Cells)
                {
                    TileCoord? water = null;
                    foreach (var next in Map.Neighbours(cell))
                    {
                        if (ShipCanEnter(next) && DockAt(next) == null) water = next;
                    }
                    if (water == null) continue;
                    var berth = water.Value;
                    docks.Add(new Dock(NearestTown(berth), Cargo.AddStation(berth, Settings.stopCatchmentTiles), berth, 0) { Owner = Nobody });
                    break;
                }
            }
        }
    }

    public partial class CargoNetwork
    {
        internal void RemoveStation(CargoStation station) => Remove(station);
    }
}
