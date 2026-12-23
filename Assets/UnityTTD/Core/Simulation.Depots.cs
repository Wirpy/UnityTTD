using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Road depots: where vehicles are bought, and where they go to be sold.</summary>
    public partial class Simulation
    {
        private readonly List<TileCoord> depots = new List<TileCoord>();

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
            var result = Pay(Settings.roadDepotCost + (type == TileType.Trees ? Settings.clearTreesCost : 0));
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

                vehicle.GetSegment(out var from, out var to, out var fraction);
                var home = PathFromDepot(to);
                if (home == null) return CommandResult.Fail($"No road depot is connected to that {name}.");
                home.Reverse();
                // A vehicle still in the depot doorway has nowhere to drive.
                if (Map[from] != TileType.Depot) home.Insert(0, from);
                else home = new List<TileCoord> { to, from };
                vehicle.GoHome(home, Map[from] != TileType.Depot ? fraction : 1f - fraction);
                return CommandResult.Success;
            }
            return CommandResult.Fail($"You have no {name} to sell.");
        }
    }
}
