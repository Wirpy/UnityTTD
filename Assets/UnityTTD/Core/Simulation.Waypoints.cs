using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Waypoints, one-way roads, and the kinds of rail.</summary>
    public partial class Simulation
    {
        private readonly List<TileCoord> railWaypoints = new List<TileCoord>();
        private readonly List<TileCoord> roadWaypoints = new List<TileCoord>();

        public IReadOnlyList<TileCoord> RailWaypoints => railWaypoints;
        public IReadOnlyList<TileCoord> RoadWaypoints => roadWaypoints;

        public bool IsRailWaypoint(TileCoord tile) => railWaypoints.Contains(tile);
        public bool IsRoadWaypoint(TileCoord tile) => roadWaypoints.Contains(tile);

        /// <summary>A point on straight track that trains can be ordered to pass.</summary>
        public CommandResult BuildRailWaypoint(TileCoord tile) => BuildRailWaypoint(tile, tile);

        /// <summary>
        /// A waypoint over several tracks side by side, dragged straight across them. As in
        /// OpenTTD, waypoints that touch side by side are one, and a train may pass any track of it.
        /// </summary>
        public CommandResult BuildRailWaypoint(TileCoord from, TileCoord to)
        {
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");
            if (from.X != to.X && from.Y != to.Y) return CommandResult.Fail("Drag straight across the tracks.");
            var fresh = new List<TileCoord>();
            var across = from.X != to.X ? TrackPieces.SouthNorth : TrackPieces.WestEast;
            foreach (var tile in Area(from, to))
            {
                if (IsRailWaypoint(tile) && !from.Equals(to)) continue;
                var may = MayBuildRailWaypoint(tile);
                if (!may.Ok) return may;
                if (!from.Equals(to) && Map.TrackAt(tile) != across) return CommandResult.Fail("Drag straight across the tracks.");
                fresh.Add(tile);
            }
            if (fresh.Count == 0) return CommandResult.Fail("There is already a waypoint there.");
            var result = Pay(Settings.waypointCost * fresh.Count);
            if (result.Ok) railWaypoints.AddRange(fresh);
            return result;
        }

        private CommandResult MayBuildRailWaypoint(TileCoord tile)
        {
            var pieces = Map.TrackAt(tile);
            if (Map[tile] != TileType.Rail || Map.HasTram(tile) || GroundStationAt(tile) != null || Map.SpanAt(tile) != null
                || (pieces != TrackPieces.WestEast && pieces != TrackPieces.SouthNorth) || OnCurve(tile))
            {
                return CommandResult.Fail("A rail waypoint goes on plain straight track.");
            }
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            if (IsRailWaypoint(tile)) return CommandResult.Fail("There is already a waypoint there.");
            if (signals.ContainsKey(tile)) return CommandResult.Fail("Remove the signal first.");
            return CommandResult.Success;
        }

        /// <summary>Every tile of the waypoint this tile is part of, or none if it is not one.</summary>
        public List<TileCoord> RailWaypointTiles(TileCoord tile)
        {
            var tiles = new List<TileCoord>();
            if (!IsRailWaypoint(tile)) return tiles;
            var axis = Map.TrackAt(tile);
            var across = axis == TrackPieces.WestEast ? Side.North : Side.East;
            tiles.Add(tile);
            foreach (var side in new[] { across, Track.Opposite(across) })
            {
                for (var next = Track.Next(tile, side); IsRailWaypoint(next) && Map.TrackAt(next) == axis
                    && Map.OwnerAt(next) == Map.OwnerAt(tile); next = Track.Next(next, side))
                {
                    tiles.Add(next);
                }
            }
            return tiles;
        }

        private CommandResult RemoveRailWaypoint(TileCoord tile)
        {
            var result = Pay(Settings.removeStationCost);
            if (!result.Ok) return result;
            var rest = RailWaypointTiles(tile);
            SpreadWaypointName(rest);
            rest.Remove(tile);
            railWaypoints.Remove(tile);
            waypointNameTiles.Remove(tile);
            // Orders to this part go on to what is left of the waypoint.
            if (rest.Count > 0) MoveOrders(OrderKind.Waypoint, tile, rest[0]);
            return result;
        }

        /// <summary>A point on straight road that buses and trucks can be ordered to pass.</summary>
        public CommandResult BuildRoadWaypoint(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Road || Map.TrackAt(tile) != TrackPieces.None || Map.SpanAt(tile) != null
                || StopAt(tile) != null || TruckStopAt(tile) != null || !Map.IsStraightRoad(tile) || !Map.IsFlat(tile))
            {
                return CommandResult.Fail("A road waypoint goes on flat straight road with nothing else on it.");
            }
            var allowed = MayChange(Map.RoadOwnerAt(tile));
            if (!allowed.Ok) return allowed;
            if (IsRoadWaypoint(tile)) return CommandResult.Fail("There is already a waypoint there.");
            var result = Pay(Settings.waypointCost);
            if (result.Ok)
            {
                roadWaypoints.Add(tile);
                // On a town street the road stays the town's, but the waypoint is the builder's.
                Map.SetOwner(tile, acting.Id);
            }
            return result;
        }

        private CommandResult RemoveRoadWaypoint(TileCoord tile)
        {
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            var result = Pay(Settings.removeStationCost);
            if (result.Ok)
            {
                roadWaypoints.Remove(tile);
                Map.SetOwner(tile, Nobody);
            }
            return result;
        }

        /// <summary>
        /// Makes a stretch of straight road one-way. Asking again turns it the other way, and then
        /// makes it two-way again.
        /// </summary>
        public CommandResult ToggleOneWay(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Road || Map.TrackAt(tile) != TrackPieces.None
                || Map.SpanAt(tile) != null || Map.IsBay(tile) || !Axis(tile, out var first))
            {
                return CommandResult.Fail("Only plain straight road can be one-way.");
            }
            var allowed = MayChange(Map.RoadOwnerAt(tile));
            if (!allowed.Ok) return allowed;

            var result = CommandResult.Success;
            if (!Map.OneWayRoads.TryGetValue(tile, out var way))
            {
                result = Pay(Settings.oneWayCost);
                if (!result.Ok) return result;
                Map.SetOneWay(tile, first);
            }
            else Map.SetOneWay(tile, way == first ? Track.Opposite(first) : (Side?)null);

            foreach (var vehicle in RoadVehicles) vehicle.OrdersChanged();
            return result;
        }

        /// <summary>Whether the road runs straight along the grid here, and one of the ways it runs.</summary>
        private bool Axis(TileCoord tile, out Side way)
        {
            way = Side.East;
            if (!Map.IsStraightRoad(tile)) return false;
            bool found = false;
            foreach (var next in Map.RoadLinks(tile))
            {
                if (next.X != tile.X && next.Y != tile.Y) return false;
                var side = Track.Toward(tile, next);
                way = side == Side.West ? Side.East : side == Side.South ? Side.North : side;
                found = true;
            }
            return found;
        }

        /// <summary>Road that has gained a bend or a junction cannot stay one-way.</summary>
        private void DropBentOneWays(TileCoord built)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var near = built.Offset(dx, dy);
                    if (Map.Contains(near) && Map.OneWayRoads.TryGetValue(near, out var way)
                        && (!Axis(near, out var axis) || (way != axis && way != Track.Opposite(axis))))
                    {
                        Map.SetOneWay(near, null);
                    }
                }
            }
        }

        /// <summary>A kind of rail can be built once there is an engine that runs on it.</summary>
        public bool Available(RailType type)
        {
            if (type == RailType.Rail) return true;
            foreach (var engine in Settings.engines)
            {
                if (engine.railType == type && Introduced(engine)) return true;
            }
            return false;
        }

        private static CommandResult NotYet() => CommandResult.Fail("That kind of rail is not available yet.");

        public int RailCost(RailType type) => Settings.railCost * RailTypes.CostEighths(type) / 8;

        /// <summary>
        /// Changes the rail, depots, stations and bridge ends in an area to another kind. Rail that
        /// trains can share, plain and electric, only pays the difference; anything else is relaid.
        /// </summary>
        public CommandResult ConvertRail(TileCoord from, TileCoord to, RailType type)
        {
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");
            if (!Available(type)) return NotYet();

            var tiles = new List<TileCoord>();
            int someoneElse = Nobody;
            void Take(TileCoord tile)
            {
                if ((Map.TrackAt(tile) == TrackPieces.None && !IsDepot(tile)) || Map.RailTypeAt(tile) == type || tiles.Contains(tile)) return;
                // Only the company's own rail is converted.
                if (!MayChange(Map.OwnerAt(tile)).Ok)
                {
                    someoneElse = Map.OwnerAt(tile);
                    return;
                }
                tiles.Add(tile);
                var span = Map.SpanAt(tile);
                if (span != null) Take(span.Other(tile));
            }
            for (int y = Math.Min(from.Y, to.Y); y <= Math.Max(from.Y, to.Y); y++)
            {
                for (int x = Math.Min(from.X, to.X); x <= Math.Max(from.X, to.X); x++) Take(new TileCoord(x, y));
            }
            var raised = new List<FreeTrack>();
            foreach (var free in Map.FreeTracks)
            {
                if (free.Tile.X < Math.Min(from.X, to.X) || free.Tile.X > Math.Max(from.X, to.X)
                    || free.Tile.Y < Math.Min(from.Y, to.Y) || free.Tile.Y > Math.Max(from.Y, to.Y) || free.RailType == type) continue;
                if (MayChange(free.Owner).Ok) raised.Add(free);
                else someoneElse = free.Owner;
            }
            if (tiles.Count == 0 && raised.Count == 0) return someoneElse != Nobody ? NotYours(someoneElse) : CommandResult.Fail("There is no other rail there.");

            foreach (var train in trains)
            {
                // A train's own rail must still carry it afterwards.
                if (RailTypes.Runs(train.RailType, type)) continue;
                bool there = train.State == TrainState.InDepot ? tiles.Contains(train.Depot)
                    : tiles.Exists(t => train.Uses(t)) || train.Path.Exists(leg => leg.Span != null && tiles.Contains(leg.Span.A));
                there |= train.State != TrainState.InDepot && train.Path.Exists(leg => leg.Free != null && raised.Contains(leg.Free));
                if (there) return CommandResult.Fail("A train is there that could not run on that rail.");
            }

            int cost = 0;
            foreach (var tile in tiles)
            {
                var old = Map.RailTypeAt(tile);
                bool shared = old <= RailType.Electric && type <= RailType.Electric;
                int pieces = Math.Max(1, Track.Count(Map.TrackAt(tile)));
                cost += pieces * (shared ? Math.Max(0, RailCost(type) - RailCost(old)) : RailCost(type));
            }
            foreach (var free in raised)
            {
                bool shared = free.RailType <= RailType.Electric && type <= RailType.Electric;
                cost += shared ? Math.Max(0, RailCost(type) - RailCost(free.RailType)) : RailCost(type);
            }
            var result = Pay(cost);
            if (!result.Ok) return result;
            foreach (var tile in tiles) Map.SetRailType(tile, type);
            foreach (var free in raised)
            {
                free.RailType = type;
                Map.Redraw(free.Tile);
            }
            return result;
        }
    }
}
