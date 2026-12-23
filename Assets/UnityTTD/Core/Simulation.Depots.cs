using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Road depots: where vehicles are bought, and where they go to be sold.</summary>
    public partial class Simulation
    {
        private readonly List<TileCoord> depots = new List<TileCoord>();
        private readonly Random breakdownRandom;

        public IReadOnlyList<TileCoord> Depots => depots;

        private IEnumerable<RoadVehicle> RoadVehicles
        {
            get
            {
                foreach (var bus in buses) yield return bus;
                foreach (var truck in trucks) yield return truck;
            }
        }

        public CommandResult BuildDepot(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (type != TileType.Grass && type != TileType.Trees) return CommandResult.Fail("A depot needs open ground.");
            if (!Entrance(tile, out _)) return CommandResult.Fail("A depot has to be next to a road without a stop.");
            var result = Pay(Settings.roadDepotCost + (type == TileType.Trees ? Settings.clearTreesCost : Settings.clearGrassCost));
            if (result.Ok) AddDepot(tile);
            return result;
        }

        private void AddDepot(TileCoord tile)
        {
            Map[tile] = TileType.Depot;
            depots.Add(tile);
        }

        /// <summary>The road tile the depot opens onto: the first neighbouring road with no stop on it.</summary>
        public bool Entrance(TileCoord depot, out TileCoord road)
        {
            foreach (var next in Map.Neighbours(depot))
            {
                if (Map[next] != TileType.Road || StopAt(next) != null || TruckStopAt(next) != null) continue;
                road = next;
                return true;
            }
            road = default;
            return false;
        }

        private CommandResult RemoveDepot(TileCoord tile)
        {
            foreach (var vehicle in RoadVehicles)
            {
                if (vehicle.Uses(tile)) return CommandResult.Fail("A vehicle is using that depot.");
            }
            var result = Pay(Settings.removeRoadCost);
            if (result.Ok)
            {
                Map[tile] = TileType.Grass;
                depots.Remove(tile);
            }
            return result;
        }

        /// <summary>Puts a depot beside the starting road, so there is one from the beginning.</summary>
        private void AddStartingDepot(List<TileCoord> road)
        {
            foreach (var tile in road)
            {
                foreach (var next in Map.Neighbours(tile))
                {
                    if (Map[next] == TileType.Grass && Entrance(next, out var entrance) && entrance.Equals(tile))
                    {
                        AddDepot(next);
                        return;
                    }
                }
            }
        }

        /// <summary>The shortest way by road between a tile and the nearest depot, depot first.</summary>
        private List<TileCoord> PathFromDepot(TileCoord to)
        {
            List<TileCoord> best = null;
            foreach (var depot in depots)
            {
                if (!Entrance(depot, out var entrance)) continue;
                var path = PathFinder.Find(Map, entrance, to, t => Map[t] == TileType.Road);
                if (path == null || (best != null && path.Count + 1 >= best.Count)) continue;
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
                if (vehicle.GoingToDepot) continue;

                var home = WayToDepot(vehicle, out var fraction);
                if (home == null) return CommandResult.Fail($"No road depot is connected to that {name}.");
                vehicle.GoHome(home, fraction);
                return CommandResult.Success;
            }
            return CommandResult.Fail($"You have no {name} to sell.");
        }

        private void SendForService(RoadVehicle vehicle)
        {
            var way = WayToDepot(vehicle, out var fraction);
            if (way != null) vehicle.GoForService(way, fraction);
        }

        /// <summary>
        /// A path to the nearest depot that starts with the two tiles the vehicle is between,
        /// and how far along the first step it is. Null if no depot is connected.
        /// </summary>
        private List<TileCoord> WayToDepot(RoadVehicle vehicle, out float fraction)
        {
            vehicle.GetSegment(out var from, out var to, out fraction);
            var way = PathFromDepot(to);
            if (Map[from] == TileType.Depot)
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
