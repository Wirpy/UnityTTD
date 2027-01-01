using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Road roadDepots: where vehicles are bought, and where they go to be sold.</summary>
    public partial class Simulation
    {
        private readonly List<TileCoord> roadDepots = new List<TileCoord>();
        private readonly GameRandom breakdownRandom;

        public IReadOnlyList<TileCoord> RoadDepots => roadDepots;

        private readonly RoadVehicle.Traffic traffic = new RoadVehicle.Traffic();

        private IEnumerable<RoadVehicle> RoadVehicles
        {
            get
            {
                foreach (var bus in buses) yield return bus;
                foreach (var truck in trucks) yield return truck;
                foreach (var tram in trams) yield return tram;
            }
        }

        public CommandResult BuildRoadDepot(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (!OpenForCompany(tile)) return CommandResult.Fail("A depot needs open ground.");
            if (Map.UnderBridge(tile)) return CommandResult.Fail("A bridge is in the way.");
            bool founded = !Map.IsFlat(tile) && TryFound(tile);
            if (!Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);
            var result = !RoadDepotEntrance(tile, out var road) ? CommandResult.Fail("A depot has to be next to a road without a stop or level crossing.")
                : founded && !ReachesTop(tile, Track.Toward(tile, road)) ? CommandResult.Fail(WrongSlope)
                : Pay(Settings.roadDepotCost + (founded ? Settings.foundationCost : 0)
                    + (type == TileType.Trees ? Settings.clearTreesCost : GrassCost(tile)));
            if (!result.Ok)
            {
                if (founded) Map.SetFoundation(tile, false);
                return result;
            }
            if (type == TileType.Trees) TreesCleared(tile);
            AddRoadDepot(tile);
            return result;
        }

        private void AddRoadDepot(TileCoord tile)
        {
            Map[tile] = TileType.RoadDepot;
            Map.SetOwner(tile, acting.Id);
            roadDepots.Add(tile);
        }

        /// <summary>The road tile the depot opens onto: the first neighbouring road with no stop on it.</summary>
        public bool RoadDepotEntrance(TileCoord depot, out TileCoord road)
        {
            foreach (var next in Map.Neighbours(depot))
            {
                if (Map[next] != TileType.Road || !Map.Joins(depot, next) || Map.TrackAt(next) != TrackPieces.None || StopAt(next) != null || TruckStopAt(next) != null || Map.SpanAt(next) != null || IsRoadWaypoint(next)) continue;
                road = next;
                return true;
            }
            road = default;
            return false;
        }

        private CommandResult RemoveRoadDepot(TileCoord tile)
        {
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            foreach (var vehicle in RoadVehicles)
            {
                if (Needs(vehicle, tile)) return CommandResult.Fail("A vehicle is using that depot.");
            }
            var result = Pay(Settings.removeRoadCost);
            if (result.Ok)
            {
                Map.SetOwner(tile, Nobody);
                Map[tile] = TileType.Grass;
                roadDepots.Remove(tile);
            }
            return result;
        }

        /// <summary>Puts a depot beside the starting road, so there is one from the beginning.</summary>
        private void AddStartingRoadDepot(List<TileCoord> road)
        {
            foreach (var tile in road)
            {
                foreach (var next in Map.Neighbours(tile))
                {
                    if (Map[next] == TileType.Grass && RoadDepotEntrance(next, out var entrance) && entrance.Equals(tile))
                    {
                        AddRoadDepot(next);
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// As in OpenTTD, a bus or truck that finds its stop taken makes for another stop of the
        /// same station that nothing is using or making for. Null to carry on as it was.
        /// </summary>
        private TileCoord? FreeStopBeside(RoadVehicle vehicle, TileCoord tile)
        {
            bool truck = vehicle is Truck;
            bool Taken(TileCoord at) => truck ? trucks.Exists(t => t != vehicle && t.AtStop && at.Equals(t.HeadedFor))
                : buses.Exists(b => b != vehicle && b.AtStop && at.Equals(b.HeadedFor));
            if (!Taken(tile)) return null;
            if (truck)
            {
                var named = TruckStopAt(tile);
                if (named == null) return null;
                foreach (var other in truckStops)
                {
                    if (other != named && other.Owner == vehicle.Owner && other.Cargo.SameStationAs(named.Cargo) && !Taken(other.Tile)) return other.Tile;
                }
            }
            else
            {
                var named = StopAt(tile);
                if (named == null) return null;
                foreach (var other in stops)
                {
                    if (other != named && other.Owner == vehicle.Owner && other.SameStationAs(named) && !Taken(other.Tile)) return other.Tile;
                }
            }
            return null;
        }

        /// <summary>Tells a vehicle how to ask the game about the road.</summary>
        private void Connect(RoadVehicle vehicle)
        {
            Watch(vehicle);
            if (vehicle is Truck truck) vehicle.PlanCall = o => CargoCall(truck, truck.Orders, Cargo.StationAt(o.Tile), truck.CargoId);
            else vehicle.PlanCall = o => PassengerCall(vehicle, vehicle.Orders, StopAt(o.Tile));
            vehicle.Condition = o => Holds(o, vehicle);
            if (!(vehicle is Tram)) vehicle.FreeStop = tile => FreeStopBeside(vehicle, tile);
            vehicle.Route = (from, to) => WayFor(vehicle, from, to);
            var depot = vehicle is Tram ? TileType.TramDepot : TileType.RoadDepot;
            vehicle.IsRoadDepot = t => Map[t] == depot;
            vehicle.FindNearestDepot = from => NearestRoadDepot(vehicle, from);
            vehicle.CallsAt = t => vehicle is Truck ? TruckStopAt(t)?.Owner == vehicle.Owner
                : StopAt(t)?.Owner == vehicle.Owner && (!(vehicle is Tram) || Map.HasTram(t));
        }

        /// <summary>The way by road between two tiles, either of which may be a depot. Null if there is none.</summary>
        private List<TileCoord> WayFor(RoadVehicle vehicle, TileCoord from, TileCoord to) =>
            vehicle is Tram ? TramWay(from, to) : RoadWay(from, to);

        private List<TileCoord> RoadWay(TileCoord from, TileCoord to)
        {
            // As in OpenTTD, a way round is taken before one through other stops.
            Map.StopPenalty = tile => StopAt(tile) != null || TruckStopAt(tile) != null ? 8f : 0f;
            var start = from;
            var end = to;
            if (Map[from] == TileType.RoadDepot && !RoadDepotEntrance(from, out start)) return null;
            if (Map[to] == TileType.RoadDepot && !RoadDepotEntrance(to, out end)) return null;
            var way = PathFinder.FindRoad(Map, start, end);
            if (way == null) return null;
            if (!start.Equals(from)) way.Insert(0, from);
            if (!end.Equals(to)) way.Add(to);
            return way.Count < 2 ? null : way;
        }

        /// <summary>Whether a vehicle is on this tile, or has to cross it to work through its orders.</summary>
        private bool Needs(RoadVehicle vehicle, TileCoord tile)
        {
            if (vehicle.Uses(tile)) return true;
            if (vehicle.GoingToDepot) return false;
            var orders = vehicle.Orders.All;
            for (int i = 0; i < orders.Count; i++)
            {
                var from = LastPlace(vehicle.Orders, i + 1) ?? LastPlace(vehicle.Orders, orders.Count);
                int next = orders[i].Kind == OrderKind.Conditional ? orders[i].JumpTo : (i + 1) % orders.Count;
                if (from == null || orders[next].Kind == OrderKind.Conditional || orders[next].Nearest) continue;
                var way = WayFor(vehicle, from.Value, orders[next].Tile);
                if (way != null && way.Contains(tile)) return true;
            }
            return false;
        }

        /// <summary>The shortest way by road between a tile and the nearest depot, depot first.</summary>
        private List<TileCoord> PathFromDepot(TileCoord to)
        {
            List<TileCoord> best = null;
            float shortest = float.MaxValue;
            foreach (var depot in roadDepots)
            {
                if (Map.OwnerAt(depot) != acting.Id || !RoadDepotEntrance(depot, out var entrance)) continue;
                var path = PathFinder.FindRoad(Map, entrance, to);
                if (path == null) continue;
                float length = 0f;
                for (int i = 1; i < path.Count; i++) length += PathFinder.StepLength(Map, path[i - 1], path[i], false);
                if (length >= shortest) continue;
                shortest = length;
                path.Insert(0, depot);
                best = path;
            }
            return best;
        }

        /// <summary>Sends the newest vehicle that is not already going; it is sold when it gets there.</summary>
        private CommandResult SendNewestHome<T>(List<T> vehicles, string name) where T : RoadVehicle
        {
            for (int i = vehicles.Count - 1; i >= 0; i--)
            {
                var vehicle = vehicles[i];
                if (vehicle.GoingToDepot || vehicle.Owner != acting.Id) continue;
                if (vehicle.Parked)
                {
                    vehicle.SellParked();
                    return CommandResult.Success;
                }

                var home = WayToDepot(vehicle, out var fraction);
                if (home == null) return CommandResult.Fail($"No road depot is connected to that {name}.");
                vehicle.GoHome(home, fraction);
                return CommandResult.Success;
            }
            return CommandResult.Fail($"You have no {name} to sell.");
        }

        private void SendForService(RoadVehicle vehicle)
        {
            // Searching the roads is slow, and a vehicle cut off from every depot would do it on each step.
            if (vehicle.NoDepotDay == Today) return;
            var way = WayToDepot(vehicle, out var fraction);
            if (way != null) vehicle.GoForService(way, fraction);
            else vehicle.NoDepotDay = Today;
        }

        /// <summary>
        /// A path to the nearest depot that starts with the two tiles the vehicle is between,
        /// and how far along the first step it is. Null if no depot is connected.
        /// </summary>
        private List<TileCoord> WayToDepot(RoadVehicle vehicle, out float fraction)
        {
            vehicle.PathSegment(out var from, out var to, out fraction);
            var way = vehicle is Tram ? PathFromTramDepot(to) : PathFromDepot(to);
            if (Map[from] == TileType.RoadDepot || Map[from] == TileType.TramDepot)
            {
                // Still in the depot doorway: turn straight back.
                fraction = 1f - fraction;
                return new List<TileCoord> { to, from };
            }
            if (way == null) return null;

            way.Reverse();
            way.Insert(0, from);
            return way;
        }
    }
}
