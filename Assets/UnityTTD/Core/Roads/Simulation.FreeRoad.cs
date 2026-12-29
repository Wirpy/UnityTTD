using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Laying and lifting road at its own height (<see cref="FreeRoad"/>): road bridges and tunnels
    /// that bend, climb and branch, and the tramway on them.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>
        /// Lays road along a run of neighbouring tiles, as <see cref="BuildFreeTrack"/> does track:
        /// it starts at the height of whatever leads there, climbs or falls one level a tile, and
        /// stays level. Where that runs along the ground it is ordinary road.
        /// </summary>
        public CommandResult BuildFreeRoad(IReadOnlyList<TileCoord> tiles, int climb)
        {
            var path = new List<TileCoord>();
            foreach (var tile in tiles)
            {
                if (path.Count > 0 && path[path.Count - 1].Equals(tile)) continue;
                if (path.Count > 1 && path[path.Count - 2].Equals(tile)) path.RemoveAt(path.Count - 1);
                else if (path.Count > 0 && path[path.Count - 1].ManhattanDistance(tile) != 1) return CommandResult.Fail("Drag from tile to tile.");
                else path.Add(tile);
            }
            if (path.Count < 2) return CommandResult.Fail("Drag from where the road starts to where it ends.");
            foreach (var tile in path)
            {
                if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
                if (Map.SpanAt(tile) != null) return CommandResult.Fail("A bridge or tunnel ends there.");
            }

            var first = Track.Toward(path[0], path[1]);
            int height = GroundRoadAt(path[0], first) ? EdgeHeight(path[0], first) : RoadStartHeight(path[0], first);
            if (RoadWayAt(path[0], first, height)) path.RemoveAt(0);
            if (path.Count == 0) return CommandResult.Fail(RoadAlreadyThere);

            int end = height + climb;
            if (end < 0 || end > GameMap.MaxHeight) return CommandResult.Fail("Road cannot go that low or high.");
            var origin = tiles[0];

            int built = 0;
            for (int i = 0; i < path.Count; i++)
            {
                var tile = path[i];
                var previous = i > 0 ? path[i - 1] : origin;
                Side entry, exit;
                if (!previous.Equals(tile)) entry = Track.Toward(tile, previous);
                else entry = RoadLeadingIn(tile, Track.Toward(tile, path[i + 1]), height);
                if (i + 1 < path.Count) exit = Track.Toward(tile, path[i + 1]);
                else
                {
                    if (RoadWayAt(tile, entry, height)) break;
                    exit = RoadLeadingIn(tile, entry, height + Math.Sign(end - height));
                }
                if (exit == entry) return CommandResult.Fail("Road cannot double back.");

                var piece = Track.Joining(entry, exit);
                Track.Ends(piece, out var a, out _);
                int next = height + Math.Sign(end - height);
                var result = BuildRoadPieceAt(tile, piece, a == entry ? height : next, a == entry ? next : height);
                if (!result.Ok && result.Error != RoadAlreadyThere) return result;
                if (result.Ok) built++;
                height = next;
            }
            if (built == 0) return CommandResult.Fail(RoadAlreadyThere);
            return height == end ? CommandResult.Success : CommandResult.Fail("Drag further to climb that far.");
        }

        private const string RoadAlreadyThere = "There is already road there.";

        /// <summary>Whether ordinary road, or a road depot's door, reaches this side of a tile.</summary>
        private bool GroundRoadAt(TileCoord tile, Side side)
        {
            if (Map[tile] == TileType.Road) return true;
            return Map[tile] == TileType.RoadDepot && RoadDepotEntrance(tile, out var door) && door.Equals(Track.Next(tile, side));
        }

        private bool RoadWayAt(TileCoord tile, Side side, int height)
        {
            if (GroundRoadAt(tile, side)) return Map.EdgeHeight2(tile, side) == 2 * height;
            foreach (var free in Map.FreeRoadAt(tile))
            {
                if (free.Has(side) && free.HeightAt(side) == height) return true;
            }
            return false;
        }

        /// <summary>The height a drag from this tile towards a side starts at.</summary>
        private int RoadStartHeight(TileCoord tile, Side toward)
        {
            int best = -1;
            foreach (var free in Map.FreeRoadAt(tile))
            {
                if (free.Has(toward)) best = Math.Max(best, free.HeightAt(toward));
            }
            if (best >= 0) return best;
            // Road leading in from behind first, then from either side.
            var sides = new List<Side> { Track.Opposite(toward) };
            foreach (var side in Track.Sides)
            {
                if (side != toward && side != sides[0]) sides.Add(side);
            }
            foreach (var side in sides)
            {
                var near = Track.Next(tile, side);
                if (!Map.Contains(near)) continue;
                var facing = Track.Opposite(side);
                if (GroundRoadAt(near, facing)) return EdgeHeight(near, facing);
                foreach (var free in Map.FreeRoadAt(near))
                {
                    if (free.Has(facing)) best = Math.Max(best, free.HeightAt(facing));
                }
                if (best >= 0) return best;
            }
            int twice = Map.EdgeHeight2(tile, Track.Opposite(toward));
            return twice % 2 == 0 ? twice / 2 : Map.TileHeight(tile);
        }

        /// <summary>The side by which road at this height would best carry on from a tile.</summary>
        private Side RoadLeadingIn(TileCoord tile, Side other, int height)
        {
            var straight = Track.Opposite(other);
            if (RoadLeads(tile, straight, height)) return straight;
            foreach (var side in Track.Sides)
            {
                if (side != other && RoadLeads(tile, side, height)) return side;
            }
            return straight;
        }

        private bool RoadLeads(TileCoord tile, Side side, int height)
        {
            var near = Track.Next(tile, side);
            return Map.Contains(near) && RoadWayAt(near, Track.Opposite(side), height);
        }

        /// <summary>
        /// Lays one piece with these heights at its two sides (the lower-numbered <see cref="Side"/>
        /// first). One lying along the ground is laid as ordinary road.
        /// </summary>
        public CommandResult BuildRoadPieceAt(TileCoord tile, TrackPieces piece, int heightA, int heightB)
        {
            if (Track.Count(piece) != 1) return CommandResult.Fail("Lay one piece of road at a time.");
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            if (Math.Min(heightA, heightB) < 0 || Math.Max(heightA, heightB) > GameMap.MaxHeight || Math.Abs(heightA - heightB) > 1)
            {
                return CommandResult.Fail("Road cannot go that low or high, or climb that steeply.");
            }
            Track.Ends(piece, out var a, out var b);
            if (Map.EdgeHeight2(tile, a) == 2 * heightA && Map.EdgeHeight2(tile, b) == 2 * heightB
                && (!Map.IsFlat(tile) || heightA == heightB))
            {
                if (Map[tile] == TileType.Road) return CommandResult.Fail(RoadAlreadyThere);
                return BuildRoad(tile);
            }

            var free = new FreeRoad(tile, piece, heightA, heightB, acting.Id);
            if (Map.FreeRoadAt(tile, piece, heightA, heightB) is FreeRoad there)
            {
                return there.Owner == acting.Id ? CommandResult.Fail(RoadAlreadyThere) : CommandResult.Fail("Other road is already there.");
            }
            if (Map.SpanAt(tile) != null) return CommandResult.Fail("A bridge or tunnel ends there.");
            // Level road of one company at one height makes a junction; anything else there is in the way.
            int meeting = 0;
            if (!free.Sloped)
            {
                foreach (var other in Map.FreeRoadAt(tile))
                {
                    if (!other.Sloped && other.Low == free.Low && other.Owner == free.Owner) meeting++;
                }
            }
            int overlapping = 0;
            foreach (var layer in Map.LayersAt(tile))
            {
                if (layer.Overlaps(free.Layer)) overlapping++;
            }
            if (overlapping > meeting) return CommandResult.Fail("Something else is at that height.");

            bool raised = Map.IsRaised(free), buried = Map.IsBuried(free);
            long cost = Settings.roadCost;
            if (raised)
            {
                if (!FitsUnderBridge(tile) && Map[tile] != TileType.RoadRamp) return CommandResult.Fail("Something there is too tall to bridge.");
                cost += (long)Settings.bridgeBasePrice * (free.High - Map.TileHeight(tile));
            }
            else if (buried) cost += Settings.tunnelCostPerTile;
            else
            {
                if (Map[tile] != TileType.RoadRamp)
                {
                    if (!OpenForCompany(tile) || Map.HasTram(tile)) return CommandResult.Fail("The ramp or tunnel mouth there needs open ground.");
                    cost += Map[tile] == TileType.Trees ? Settings.clearTreesCost : GrassCost(tile);
                }
                cost += Settings.bridgeBasePrice / 2;
            }

            var result = Pay((int)cost);
            if (!result.Ok) return result;
            Map.AddFreeRoad(free);
            if (!raised && !buried && Map[tile] != TileType.RoadRamp)
            {
                if (Map[tile] == TileType.Trees) TreesCleared(tile);
                Map[tile] = TileType.RoadRamp;
            }
            return result;
        }

        /// <summary>The raised or sunken road the Remove tool takes: the highest on the tile.</summary>
        public FreeRoad TopFreeRoad(TileCoord tile)
        {
            FreeRoad top = null;
            foreach (var free in Map.FreeRoadAt(tile))
            {
                if (top == null || free.High > top.High) top = free;
            }
            return top;
        }

        private bool UsedByVehicle(FreeRoad free)
        {
            foreach (var vehicle in RoadVehicles)
            {
                if (vehicle.Crosses(free)) return true;
            }
            return false;
        }

        /// <summary>Lifts one piece of raised or sunken road, with any tramway on it.</summary>
        public CommandResult RemoveFreeRoad(TileCoord tile, TrackPieces piece, int heightA, int heightB)
        {
            var free = Map.Contains(tile) ? Map.FreeRoadAt(tile, piece, heightA, heightB) : null;
            if (free == null) return CommandResult.Fail("There is no road there.");
            var allowed = MayChange(free.Owner);
            if (allowed.Ok && free.Tram) allowed = MayChange(free.TramOwner);
            if (!allowed.Ok) return allowed;
            if (UsedByVehicle(free)) return CommandResult.Fail("A vehicle uses it.");
            var result = Pay(Settings.removeRoadCost);
            if (!result.Ok) return result;
            Map.RemoveFreeRoad(free);
            if (Map[tile] == TileType.RoadRamp)
            {
                foreach (var other in Map.FreeRoadAt(tile))
                {
                    if (!Map.IsRaised(other) && !Map.IsBuried(other)) return result;
                }
                Map[tile] = TileType.Grass;
            }
            return result;
        }

        /// <summary>All the raised and sunken road joined to the pieces on a tile.</summary>
        private List<FreeRoad> Structure(TileCoord tile)
        {
            var found = new List<FreeRoad>(Map.FreeRoadAt(tile));
            var seen = new HashSet<FreeRoad>(found);
            for (int i = 0; i < found.Count; i++)
            {
                var free = found[i];
                foreach (var side in new[] { free.A, free.B })
                {
                    var next = Track.Next(free.Tile, side);
                    if (!Map.Contains(next)) continue;
                    var facing = Track.Opposite(side);
                    foreach (var other in Map.FreeRoadAt(next))
                    {
                        if (other.Has(facing) && other.HeightAt(facing) == free.HeightAt(side) && seen.Add(other)) found.Add(other);
                    }
                }
                // Level pieces at one height on a tile are one junction.
                foreach (var other in Map.FreeRoadAt(free.Tile))
                {
                    if (!free.Sloped && !other.Sloped && other.Low == free.Low && seen.Add(other)) found.Add(other);
                }
            }
            return found;
        }

        /// <summary>Lays tramway over the whole of the raised and sunken road joined to a ramp.</summary>
        private CommandResult BuildTramOnFreeRoad(TileCoord tile)
        {
            var bare = Structure(tile).FindAll(free => !free.Tram);
            if (bare.Count == 0) return CommandResult.Fail("There is already tramway there.");
            foreach (var free in bare)
            {
                var allowed = MayChange(free.Owner);
                if (!allowed.Ok) return allowed;
            }
            var result = Pay(Settings.tramCost * bare.Count);
            if (!result.Ok) return result;
            foreach (var free in bare)
            {
                free.Tram = true;
                free.TramOwner = acting.Id;
                Map.FreeRoadChanged(free.Tile);
            }
            return result;
        }

        private CommandResult RemoveTramFromFreeRoad(TileCoord tile)
        {
            var laid = Structure(tile).FindAll(free => free.Tram);
            if (laid.Count == 0) return CommandResult.Fail("There is no tramway there.");
            foreach (var free in laid)
            {
                var allowed = MayChange(free.TramOwner);
                if (!allowed.Ok) return allowed;
                if (trams.Exists(t => t.Crosses(free))) return CommandResult.Fail("A tram uses that tramway.");
            }
            var result = Pay(Settings.removeTramCost * laid.Count);
            if (!result.Ok) return result;
            foreach (var free in laid)
            {
                free.Tram = false;
                free.TramOwner = Nobody;
                Map.FreeRoadChanged(free.Tile);
            }
            return result;
        }
    }
}
