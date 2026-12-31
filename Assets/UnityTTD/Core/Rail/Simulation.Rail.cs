using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Track and stations. Depots, signals and trains are in Simulation.Trains.cs.
    /// </summary>
    public partial class Simulation
    {
        private readonly List<RailStation> railStations = new List<RailStation>();

        public IReadOnlyList<RailStation> RailStations => railStations;

        /// <summary>The station with a platform on a tile, at whatever height. A tile has one at most.</summary>
        public RailStation RailStationAt(TileCoord tile) => railStations.Find(s => s.Covers(tile));

        /// <summary>The station with a platform on the ground of a tile, not above or below it.</summary>
        public RailStation GroundStationAt(TileCoord tile)
        {
            var station = RailStationAt(tile);
            return station != null && station.LevelAt(tile) == null ? station : null;
        }

        private RailStation StationOn(FreeTrack free)
        {
            var station = RailStationAt(free.Tile);
            return station != null && station.Holds(free) ? station : null;
        }

        /// <summary>The station whose platform a leg of a train's way runs along.</summary>
        private RailStation StationOn(RailLeg leg)
        {
            var station = RailStationAt(leg.Tile);
            return station != null && station.Holds(leg) ? station : null;
        }

        /// <summary>Lays one piece of track.</summary>
        public CommandResult BuildRail(TileCoord tile, TrackPieces piece, RailType railType = RailType.Rail)
        {
            if (!Available(railType)) return NotYet();
            if (Track.Count(piece) != 1) return CommandResult.Fail("Lay one piece of track at a time.");
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            var existing = Map.TrackAt(tile);
            int cost = RailCost(railType);
            if (Map.SpanAt(tile) != null) return CommandResult.Fail("A bridge or tunnel ends there.");
            if (IsRailWaypoint(tile)) return CommandResult.Fail("A waypoint is in the way.");

            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            bool crossing = type == TileType.Road || type == TileType.Tramway;
            if (crossing)
            {
                allowed = MayCross(type == TileType.Road ? Map.RoadOwnerAt(tile) : Map.TramOwnerAt(tile));
                if (!allowed.Ok) return allowed;
                if (existing != TrackPieces.None || StopAt(tile) != null || Map.IsBay(tile) || IsRoadWaypoint(tile)
                    || (type == TileType.Road && !CanCross(tile, piece)) || (Map.HasTram(tile) && !TramCanCross(tile, piece)))
                {
                    return CommandResult.Fail("Track can only cross a straight road or tramway at a right angle.");
                }
            }
            else if (type == TileType.Rail)
            {
                if ((existing & piece) != 0) return CommandResult.Fail("There is already track there.");
                if (Map.RailTypeAt(tile) != railType) return CommandResult.Fail("That tile has another kind of rail. Convert it first.");
                if (GroundStationAt(tile) != null) return CommandResult.Fail("A station is in the way.");
                if (signals.ContainsKey(tile)) return CommandResult.Fail("Remove the signal first.");
                if (Map.HasTram(tile)) return CommandResult.Fail("A tramway crosses there.");
            }
            else if (type == TileType.Trees) cost += Settings.clearTreesCost;
            else if (OpenForCompany(tile)) cost += GrassCost(tile);
            else return CommandResult.Fail("You can only lay track on open ground.");

            if (crossing && !Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);
            bool founded = false;
            var ramp = Map.RampAt(tile);
            var reshaped = new List<(TileCoord tile, Side? ramp)>();
            if (!TrackFitsSlope(tile, piece))
            {
                // A ramp where that fits and meets the track beside it, and otherwise level.
                if (!(existing == TrackPieces.None && RampTrack(tile, piece)))
                {
                    if (OnCurve(tile) || !TryFound(tile)) return CommandResult.Fail(WrongSlope);
                }
                founded = true;
                cost += Settings.foundationCost;
            }
            // Track beside it on a foundation may be met by one here.
            else if (existing == TrackPieces.None && !crossing && !Map.IsFlat(tile) && TrackMeetsCliff(tile, piece) && TryFound(tile))
            {
                if (TrackMeetsCliff(tile, piece)) Map.SetFoundation(tile, false);
                else
                {
                    founded = true;
                    cost += Settings.foundationCost;
                }
            }
            if (TrackMeetsCliff(tile, piece)) RampNeighbours(tile, piece, reshaped);
            // Sooner than refuse, the piece lies on the ground as it is, tilted if need be.
            if (founded && !ramp.HasValue && existing == TrackPieces.None && TrackMeetsCliff(tile, piece) && LiesOnGround(tile))
            {
                Map.SetFoundation(tile, false);
                founded = false;
                cost -= Settings.foundationCost;
                if (TrackMeetsCliff(tile, piece)) RampNeighbours(tile, piece, reshaped);
            }
            var result = TrackMeetsCliff(tile, piece) ? CommandResult.Fail(Cliff) : Pay(cost);
            if (!result.Ok)
            {
                if (ramp.HasValue) Map.SetRamp(tile, ramp.Value);
                else if (founded) Map.SetFoundation(tile, false);
                Unramp(reshaped);
                return result;
            }
            changedTiles.AddRange(reshaped.ConvertAll(r => r.tile));
            if (type == TileType.Trees) TreesCleared(tile);
            Map.SetTrack(tile, existing | piece);
            Map.SetRailType(tile, railType);
            Map.SetOwner(tile, acting.Id);
            if (type != TileType.Road) Map[tile] = TileType.Rail;
            return result;
        }

        /// <summary>
        /// Lays track along a run of neighbouring tiles, as dragging the mouse does, joining it to
        /// track already at either end. Stops at the first tile it cannot build on.
        /// </summary>
        public CommandResult BuildRailLine(IReadOnlyList<TileCoord> tiles, RailType railType = RailType.Rail)
        {
            var path = new List<TileCoord>();
            foreach (var tile in tiles)
            {
                if (path.Count > 0 && path[path.Count - 1].Equals(tile)) continue;
                if (path.Count > 1 && path[path.Count - 2].Equals(tile)) path.RemoveAt(path.Count - 1);
                else if (path.Count > 0 && path[path.Count - 1].ManhattanDistance(tile) != 1) return CommandResult.Fail("Drag from tile to tile.");
                else path.Add(tile);
            }
            if (path.Count == 0) return CommandResult.Fail("Nothing to build.");
            if (path.Count == 1) return IsDepot(path[0]) ? CommandResult.Success : BuildRail(path[0], AxisAt(path[0]), railType);

            for (int i = 0; i < path.Count; i++)
            {
                if (!Map.Contains(path[i])) return CommandResult.Fail("That is outside the map.");
                // A drag may start or end on a depot, which already has its track.
                if (IsDepot(path[i]) && (i == 0 || i == path.Count - 1)) continue;
                var piece = LinePiece(path, i);
                if (piece == TrackPieces.None || (Map.TrackAt(path[i]) & piece) != 0) continue;
                var result = BuildRail(path[i], piece, railType);
                if (!result.Ok) return result.Where(path[i]);
            }
            return CommandResult.Success;
        }

        /// <summary>
        /// The piece a dragged line lays on one of its tiles, or None where track already there
        /// carries it on.
        /// </summary>
        private TrackPieces LinePiece(IReadOnlyList<TileCoord> path, int i)
        {
            if (i > 0 && i < path.Count - 1)
            {
                return Track.Joining(Track.Toward(path[i], path[i - 1]), Track.Toward(path[i], path[i + 1]));
            }
            var inward = Track.Toward(path[i], path[i == 0 ? 1 : i - 1]);
            return Track.Touches(Map.TrackAt(path[i]), inward) ? TrackPieces.None : EndPiece(path[i], inward);
        }

        /// <summary>
        /// Removes what is on a tile, one thing at a time: a depot, a signal, or otherwise the
        /// track. A station goes as a whole, together with its track.
        /// </summary>
        public CommandResult RemoveRail(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("There is no track there.");
            if (IsDepot(tile)) return RemoveDepot(tile);
            if (Map.TrackAt(tile) == TrackPieces.None)
            {
                var top = TopFreeTrack(tile);
                if (top != null) return RemoveFreeTrack(tile, top.Piece, top.HeightA, top.HeightB);
                return CommandResult.Fail("There is no track there.");
            }
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            var span = Map.SpanAt(tile);
            if (span != null)
            {
                return IsSignalled(span, out var entrance) ? RemoveSpanSignals(span, entrance) : RemoveSpan(span);
            }
            if (IsRailWaypoint(tile)) return RemoveRailWaypoint(tile);

            var station = GroundStationAt(tile);
            var tiles = station == null ? new List<TileCoord> { tile } : new List<TileCoord>(station.Tiles);
            // The whole station goes, so a train on a platform above or below the ground holds it too.
            if (trains.Exists(t => tiles.Exists(t.Uses)
                || station != null && t.Path.Exists(leg => leg.Free != null && station.Holds(leg.Free))))
            {
                return CommandResult.Fail("A train uses that track.");
            }
            if (station == null && signals.ContainsKey(tile)) return RemoveSignal(tile);
            // A wide curve comes up as a whole, the newest first.
            var curve = curves.FindLast(c => Covers(c, tile));
            if (curve != null) return RemoveCurve(curve);

            // Lifting track gives some of its cost back, as in OpenTTD.
            int cost = 0;
            foreach (var t in tiles) cost -= (station?.LevelAt(t) != null ? 1 : Track.Count(Map.TrackAt(t))) * Settings.railRefund;
            if (station != null) cost += tiles.Count * Settings.removeStationCost;
            cost = Price(cost);
            if (cost > 0 && Company.Money < cost) return CommandResult.Fail($"You need {cost} money for that.");
            Company.Spend(cost);

            foreach (var t in tiles)
            {
                // Platforms of the same station above or below the ground go with it.
                if (station?.LevelAt(t) != null)
                {
                    foreach (var free in new List<FreeTrack>(Map.FreeTrackAt(t)))
                    {
                        if (station.Holds(free)) TakeUp(free);
                    }
                    continue;
                }
                Map.SetTrack(t, TrackPieces.None);
                Map.SetRailType(t, RailType.Rail);
                Map.SetOwner(t, Nobody);
                if (Map[t] == TileType.Rail) Map[t] = Map.HasTram(t) ? TileType.Tramway : TileType.Grass;
            }
            if (station != null)
            {
                Cargo.Remove(station.Cargo);
                railStations.Remove(station);
                UpdateHousesInReach();
            }
            return CommandResult.Success;
        }

        /// <summary>
        /// Builds platforms over a rectangle, on open ground or straight track running the same
        /// way. The longer side is the platform. Platforms touching a station become part of it.
        /// Where level raised track runs that way over the whole rectangle, the platforms go on it,
        /// and so they do in a tunnel if <paramref name="tunnel"/> asks for that.
        /// </summary>
        public CommandResult BuildRailStation(TileCoord from, TileCoord to, RailType railType = RailType.Rail, bool tunnel = false,
            TrackPieces wanted = TrackPieces.None)
        {
            if (!Available(railType)) return NotYet();
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");

            int left = Math.Min(from.X, to.X), bottom = Math.Min(from.Y, to.Y);
            int width = Math.Abs(from.X - to.X) + 1, height = Math.Abs(from.Y - to.Y) + 1;
            var axis = wanted == TrackPieces.WestEast || wanted == TrackPieces.SouthNorth ? wanted
                : width > height ? TrackPieces.WestEast : height > width ? TrackPieces.SouthNorth : AxisAt(from);
            bool alongX = axis == TrackPieces.WestEast;
            int length = alongX ? width : height, count = alongX ? height : width;
            if (length > Settings.maxPlatformLength) return CommandResult.Fail($"A platform can be {Settings.maxPlatformLength} tiles long at most.");

            var platforms = new List<List<TileCoord>>();
            var all = new List<TileCoord>();
            for (int n = 0; n < count; n++)
            {
                var platform = new List<TileCoord>();
                for (int i = 0; i < length; i++)
                {
                    platform.Add(alongX ? new TileCoord(left + i, bottom + n) : new TileCoord(left + n, bottom + i));
                }
                platforms.Add(platform);
                all.AddRange(platform);
            }

            if (FindPlatformTrack(platforms, all, ref axis, tunnel, out int height_))
            {
                // A single tile takes its direction from the track that is there.
                return BuildFreeStation(platforms, all, axis, height_, railType);
            }

            int cost = count * Settings.platformCost;
            var sloping = new List<TileCoord>();
            int level = Map.IsFlat(all[0]) ? Map.TileHeight(all[0]) : Map.HighestCorner(all[0]);
            foreach (var tile in all)
            {
                var type = Map[tile];
                if ((Map.IsFlat(tile) ? Map.TileHeight(tile) : Map.HighestCorner(tile)) != level) return CommandResult.Fail(NeedsFlat);
                if (!Map.IsFlat(tile)) sloping.Add(tile);
                cost += Settings.stationCost;
                var allowed = MayChange(Map.OwnerAt(tile));
                if (!allowed.Ok) return allowed;
                if (Map.SpanAt(tile) != null || !ClearsBridges(tile)) return CommandResult.Fail("A bridge or tunnel is in the way.");
                if (RailStationAt(tile) is RailStation other && other.LevelAt(tile) != null) return CommandResult.Fail("A station is in the way.");
                if (type == TileType.Rail && Map.TrackAt(tile) == axis && !OnCurve(tile) && RailStationAt(tile) == null && !signals.ContainsKey(tile)
                    && Map.RailTypeAt(tile) == railType && !IsRailWaypoint(tile))
                {
                    if (trains.Exists(t => t.Uses(tile))) return CommandResult.Fail("A train uses that track.");
                    continue;
                }
                if (!OpenForCompany(tile)) return CommandResult.Fail("A station needs open ground, or straight track running the same way.");
                cost += RailCost(railType) + (type == TileType.Trees ? Settings.clearTreesCost : GrassCost(tile));
            }

            var ready = StationFor(all, out var station, out var joined);
            if (!ready.Ok) return ready;
            var founded = new List<TileCoord>();
            foreach (var tile in sloping)
            {
                if (!TryFound(tile))
                {
                    Unfound(founded);
                    return CommandResult.Fail("Track already runs up that slope.");
                }
                founded.Add(tile);
            }
            var result = Pay(cost + founded.Count * Settings.foundationCost);
            if (!result.Ok)
            {
                Unfound(founded);
                return result;
            }
            foreach (var tile in all)
            {
                if (Map[tile] == TileType.Trees) TreesCleared(tile);
                Map.SetTrack(tile, axis);
                Map.SetRailType(tile, railType);
                Map.SetOwner(tile, acting.Id);
                Map[tile] = TileType.Rail;
            }
            FinishStation(station, joined, platforms, all, null);
            return result;
        }

        /// <summary>The station new platforms belong to: one beside them, or else a new one.</summary>
        private CommandResult StationFor(List<TileCoord> all, out RailStation station, out RailStation joined)
        {
            station = null;
            foreach (var tile in all)
            {
                foreach (var next in Map.Neighbours(tile))
                {
                    var beside = RailStationAt(next);
                    if (beside != null && beside.Owner == acting.Id) station = station ?? beside;
                }
            }
            joined = station ?? new RailStation(NearestTown(all[0]), all[0]) { Owner = acting.Id };
            if (!joined.FitsWithin(all, Settings.stationSpread)) return CommandResult.Fail($"A station can spread over {Settings.stationSpread} tiles at most.");
            return station == null ? AllowsNewStation(all[0]) : CommandResult.Success;
        }

        private void FinishStation(RailStation station, RailStation joined, List<List<TileCoord>> platforms, List<TileCoord> all, int? level)
        {
            if (joined.Cargo == null) joined.Cargo = Cargo.AddStation(all[0], Settings.stationCatchmentTiles);
            foreach (var platform in platforms) joined.AddPlatform(platform, level);
            if (station == null)
            {
                railStations.Add(joined);
                JoinNeighbours(joined, all);
            }
            // A longer platform may have reached a truck stop or a dock it did not before.
            JoinCargo(joined.Cargo, joined.Owner, all);
            foreach (var tile in all) Map.Redraw(tile);
            UpdateHousesInReach();
        }

        /// <summary>
        /// Whether level raised or sunken track runs the platforms' way over every tile of them,
        /// at one height. The highest such track counts.
        /// </summary>
        private bool FindPlatformTrack(List<List<TileCoord>> platforms, List<TileCoord> all, ref TrackPieces axis, bool tunnel, out int level)
        {
            level = -1;
            if (!Map.HasFreeTrack) return false;
            foreach (var first in Map.FreeTrackAt(all[0]))
            {
                if (first.Sloped || first.Low <= level || Map.IsBuried(first) && !tunnel) continue;
                if (first.Piece != TrackPieces.WestEast && first.Piece != TrackPieces.SouthNorth) continue;
                if (first.Piece != axis && all.Count > 1) continue;
                int at = first.Low;
                var piece = first.Piece;
                if (!all.TrueForAll(tile => Map.FreeTrackAt(tile, piece, at, at) != null)) continue;
                level = at;
                axis = piece;
            }
            return level >= 0;
        }

        private CommandResult BuildFreeStation(List<List<TileCoord>> platforms, List<TileCoord> all, TrackPieces axis, int level, RailType railType)
        {
            foreach (var tile in all)
            {
                var free = Map.FreeTrackAt(tile, axis, level, level);
                var allowed = MayChange(free.Owner);
                if (!allowed.Ok) return allowed;
                if (free.RailType != railType) return CommandResult.Fail("That tile has another kind of rail. Convert it first.");
                if (RailStationAt(tile) != null) return CommandResult.Fail("A station is in the way.");
                if (free.Signal.HasValue) return CommandResult.Fail("Remove the signal first.");
                if (!CanTakeSignal(free)) return CommandResult.Fail("A station needs plain straight track.");
                if (trains.Exists(t => t.Path.Exists(leg => leg.Free == free))) return CommandResult.Fail("A train uses that track.");
            }
            var ready = StationFor(all, out var station, out var joined);
            if (!ready.Ok) return ready;
            var result = Pay(platforms.Count * Settings.platformCost + all.Count * Settings.stationCost);
            if (!result.Ok) return result;
            FinishStation(station, joined, platforms, all, level);
            return result;
        }

        /// <summary>A road can take a crossing if it runs straight across the track.</summary>
        private bool CanCross(TileCoord road, TrackPieces piece)
        {
            if (piece != TrackPieces.WestEast && piece != TrackPieces.SouthNorth) return false;
            if (OnCurve(road)) return false;
            Track.Ends(piece, out var a, out var b);
            foreach (var side in new[] { a, b })
            {
                var next = Track.Next(road, side);
                if (Map.Contains(next) && Map[next] == TileType.Road) return false;
            }
            foreach (var next in Map.RoadLinks(road, added: road))
            {
                if (next.X != road.X && next.Y != road.Y) return false;
            }
            return true;
        }

        /// <summary>
        /// Whether changing the road on one tile would leave a level crossing on or beside it
        /// with road leading off diagonally.
        /// </summary>
        private bool BendsIntoCrossing(TileCoord changed, TileCoord? added = null, TileCoord? removed = null)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var crossing = changed.Offset(dx, dy);
                    if (!Map.Contains(crossing) || crossing.Equals(removed) || Map.TrackAt(crossing) == TrackPieces.None) continue;
                    if (Map[crossing] != TileType.Road && !crossing.Equals(added)) continue;
                    foreach (var next in Map.RoadLinks(crossing, added, removed))
                    {
                        if (next.X != crossing.X && next.Y != crossing.Y) return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Whether a new road tile would run along the track of a level crossing beside it.</summary>
        private bool JoinsCrossingAlongTrack(TileCoord road)
        {
            foreach (var next in Map.Neighbours(road))
            {
                if (Map[next] == TileType.Road && Track.Touches(Map.TrackAt(next), Track.Toward(next, road))) return true;
            }
            return false;
        }

        /// <summary>The straight piece that suits a single click: along whatever track leads here.</summary>
        private TrackPieces AxisAt(TileCoord tile)
        {
            if (Map.Contains(tile))
            {
                var here = Map.TrackAt(tile);
                if (here == TrackPieces.WestEast || here == TrackPieces.SouthNorth) return here;
                if (LeadsInto(tile, Side.North) || LeadsInto(tile, Side.South)) return TrackPieces.SouthNorth;
            }
            return TrackPieces.WestEast;
        }

        private bool LeadsInto(TileCoord tile, Side side)
        {
            var next = Track.Next(tile, side);
            if (!Map.Contains(next) || !Map.Joins(tile, next)) return false;
            if (depots.TryGetValue(next, out var exit)) return exit == Track.Opposite(side);
            return Track.Touches(Map.TrackAt(next), Track.Opposite(side));
        }

        private TrackPieces EndPiece(TileCoord tile, Side inward)
        {
            var straight = Track.Opposite(inward);
            if (!LeadsInto(tile, straight))
            {
                foreach (var side in Track.Sides)
                {
                    if (side != inward && LeadsInto(tile, side)) return Track.Joining(side, inward);
                }
            }
            return Track.Joining(straight, inward);
        }
    }
}
