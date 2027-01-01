using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Wide curves, speed in bends, and the smooth shape trains and track follow.</summary>
    public partial class Simulation
    {
        private readonly List<TrackCurve> curves = new List<TrackCurve>();

        public IReadOnlyList<TrackCurve> Curves => curves;

        public bool OnCurve(TileCoord tile) => curves.Exists(c => Covers(c, tile));

        /// <summary>Whether a piece of track is only there as part of a wide curve.</summary>
        public bool IsCurveTrack(TileCoord tile, TrackPieces piece) => curves.Exists(c => c.Added.Contains((tile, piece)));

        private static bool Covers(TrackCurve curve, TileCoord tile)
        {
            foreach (var leg in curve.Legs)
            {
                if (leg.Tile.Equals(tile)) return true;
            }
            return false;
        }

        /// <summary>
        /// Lays a wide curve that starts on a tile, heading one way, and turns a quarter circle to
        /// the left or right. All of it is built, or none.
        /// </summary>
        public CommandResult BuildCurve(TileCoord start, Side heading, bool left, int size, RailType railType = RailType.Rail)
        {
            if (!Available(railType)) return NotYet();
            if (Array.IndexOf(TrackCurve.Sizes, size) < 0) return CommandResult.Fail("There is no curve of that size.");
            return Lay(TrackCurve.Plan(start, heading, left, size), railType);
        }

        /// <summary>
        /// Lays an S-bend that starts on a tile, heading one way, and carries the line one tile to
        /// the left or right. All of it is built, or none.
        /// </summary>
        public CommandResult BuildSBend(TileCoord start, Side heading, bool left, int length, RailType railType = RailType.Rail)
        {
            if (!Available(railType)) return NotYet();
            if (Array.IndexOf(TrackCurve.SBendLengths, length) < 0) return CommandResult.Fail("There is no S-bend of that length.");
            return Lay(TrackCurve.PlanSBend(start, heading, left, length), railType);
        }

        /// <summary>Whether a curve's track lies on the ground without a break, climbing or falling with it.</summary>
        private bool FollowsGround(TrackCurve curve)
        {
            for (int i = 0; i < curve.Legs.Count; i++)
            {
                var leg = curve.Legs[i];
                if (!Map.IsFlat(leg.Tile) && (Map.SlopeAt(leg.Tile) == Slope.Other
                    || (leg.Piece == TrackPieces.WestEast && Map.SlopeAt(leg.Tile) != Slope.AlongX)
                    || (leg.Piece == TrackPieces.SouthNorth && Map.SlopeAt(leg.Tile) != Slope.AlongY))) return false;
                if (i > 0 && EdgeHeight2(curve.Legs[i - 1].Tile, curve.Legs[i - 1].Out) != EdgeHeight2(leg.Tile, leg.In)) return false;
            }
            return true;
        }

        private CommandResult Lay(TrackCurve curve, RailType railType)
        {
            foreach (var leg in curve.Legs)
            {
                if (!Map.Contains(leg.Tile)) return CommandResult.Fail("The curve would leave the map.");
            }

            int cost = 0, fresh = 0;
            foreach (var leg in curve.Legs)
            {
                var type = Map[leg.Tile];
                if (!OpenForCompany(leg.Tile) && type != TileType.Rail)
                {
                    return CommandResult.Fail("A curve needs open ground all the way round.");
                }
                if (Map.SpanAt(leg.Tile) != null) return CommandResult.Fail("A bridge or tunnel ends there.");
                var allowed = MayChange(Map.OwnerAt(leg.Tile));
                if (!allowed.Ok) return allowed;
                if (GroundStationAt(leg.Tile) != null) return CommandResult.Fail("A station is in the way.");
                if (signals.ContainsKey(leg.Tile)) return CommandResult.Fail("Remove the signal first.");
                if (IsRailWaypoint(leg.Tile)) return CommandResult.Fail("A waypoint is in the way.");
                if (Map.HasTram(leg.Tile)) return CommandResult.Fail("A tramway is in the way.");
                if (Map.TrackAt(leg.Tile) != TrackPieces.None && Map.RailTypeAt(leg.Tile) != railType)
                {
                    return CommandResult.Fail("That tile has another kind of rail. Convert it first.");
                }
                if ((Map.TrackAt(leg.Tile) & leg.Piece) != 0) continue;

                fresh++;
                cost += RailCost(railType);
                if (type == TileType.Trees) cost += Settings.clearTreesCost;
                else if (OpenForCompany(leg.Tile)) cost += GrassCost(leg.Tile);
            }
            if (!FollowsGround(curve)) return CommandResult.Fail("A curve cannot follow the ground there.");
            if (fresh == 0) return CommandResult.Fail("There is already track there.");

            var result = Pay(cost);
            if (!result.Ok) return result;
            foreach (var leg in curve.Legs)
            {
                if ((Map.TrackAt(leg.Tile) & leg.Piece) != 0) continue;
                if (Map[leg.Tile] == TileType.Trees) TreesCleared(leg.Tile);
                Map.SetTrack(leg.Tile, Map.TrackAt(leg.Tile) | leg.Piece);
                Map.SetRailType(leg.Tile, railType);
                Map[leg.Tile] = TileType.Rail;
                Map.SetOwner(leg.Tile, acting.Id);
                curve.Added.Add((leg.Tile, leg.Piece));
            }
            curves.Add(curve);
            return result;
        }

        /// <summary>
        /// Lays the curve that a drag across the grid describes: it starts where the drag starts,
        /// goes on from track already leading there or else the way the drag first moved, and
        /// turns towards where the drag ends. The further the drag, the wider the curve.
        /// </summary>
        public CommandResult BuildCurveByDrag(IReadOnlyList<TileCoord> drag, RailType railType = RailType.Rail)
        {
            var curve = PlanCurveByDrag(drag, out var error);
            if (curve == null) return CommandResult.Fail(error);
            return Available(railType) ? Lay(curve, railType) : NotYet();
        }

        /// <summary>The curve or S-bend a drag describes, without laying it; null with why not.</summary>
        public TrackCurve PlanCurveByDrag(IReadOnlyList<TileCoord> drag, out string error)
        {
            error = null;
            if (drag.Count < 2)
            {
                error = "Drag from the start of the curve towards its end.";
                return null;
            }
            var start = drag[0];
            var end = drag[drag.Count - 1];
            var heading = Track.Toward(start, drag[1]);
            foreach (var side in Track.Sides)
            {
                if (Map.Contains(start) && LeadsInto(start, side)) heading = Track.Opposite(side);
            }

            Track.Offset(heading, out int ux, out int uy);
            int dx = end.X - start.X, dy = end.Y - start.Y;
            int ahead = dx * ux + dy * uy;
            int aside = dy * ux - dx * uy;
            if (ahead <= 0 || aside == 0)
            {
                error = "Drag ahead and to one side to make a curve.";
                return null;
            }
            // Ending just one tile to the side, well ahead, asks for an S-bend.
            if (Math.Abs(aside) == 1 && ahead >= 2) return TrackCurve.PlanSBend(start, heading, aside > 0, ahead >= 4 ? 5 : 3);

            int reach = Math.Max(ahead, Math.Abs(aside)) + 1;
            int size = reach <= 2 ? 2 : reach <= 3 ? 3 : 5;
            return TrackCurve.Plan(start, heading, aside > 0, size);
        }

        /// <summary>Lifts a whole curve. Track another curve shares stays.</summary>
        private CommandResult RemoveCurve(TrackCurve curve)
        {
            foreach (var leg in curve.Legs)
            {
                if (trains.Exists(t => t.Uses(leg.Tile))) return CommandResult.Fail("A train uses that track.");
                if (signals.ContainsKey(leg.Tile)) return CommandResult.Fail("Remove the signal first.");
            }

            curves.Remove(curve);
            int lifted = 0;
            foreach (var (tile, piece) in curve.Added)
            {
                var other = curves.Find(c => Uses(c, tile, piece));
                if (other != null)
                {
                    other.Added.Add((tile, piece));
                    continue;
                }
                Map.SetTrack(tile, Map.TrackAt(tile) & ~piece);
                if (Map.TrackAt(tile) == TrackPieces.None)
                {
                    Map[tile] = TileType.Grass;
                    Map.SetRailType(tile, RailType.Rail);
                    Map.SetOwner(tile, Nobody);
                }
                lifted++;
            }
            Company.Spend(Price(-lifted * Settings.railRefund));
            return CommandResult.Success;
        }

        private static bool Uses(TrackCurve curve, TileCoord tile, TrackPieces piece)
        {
            foreach (var leg in curve.Legs)
            {
                if (leg.Tile.Equals(tile) && leg.Piece == piece) return true;
            }
            return false;
        }

        /// <summary>
        /// The curve a train is following at one leg of its path, and where along the curve that
        /// leg is. A train only follows a curve if its path goes on along it.
        /// </summary>
        private bool Follows(IReadOnlyList<RailLeg> path, int index, out TrackCurve curve, out int step, out bool forward)
        {
            var leg = path[index];
            // Bridges and tunnels are straight and only pass over or under curves.
            var onSpan = !leg.OnGround;
            foreach (var candidate in onSpan ? new List<TrackCurve>() : curves)
            {
                var legs = candidate.Legs;
                for (int i = 0; i < legs.Count; i++)
                {
                    if (!legs[i].Tile.Equals(leg.Tile) || legs[i].Piece != leg.Piece) continue;

                    bool ahead = leg.In == legs[i].In;
                    int inward = i == 0 ? 1 : i - 1;
                    // The neighbouring leg of the curve has to be next to this one on the path.
                    // Where the path has been let go behind the train, look the other way.
                    int beside = index + ((inward > i) == ahead ? 1 : -1);
                    int other = inward;
                    if (beside < 0 || beside >= path.Count)
                    {
                        beside = index - (beside - index);
                        other = i - (inward - i);
                    }
                    if (beside >= 0 && beside < path.Count && other >= 0 && other < legs.Count
                        && (!path[beside].OnGround || !path[beside].Tile.Equals(legs[other].Tile) || path[beside].Piece != legs[other].Piece)) continue;

                    curve = candidate;
                    step = i;
                    forward = ahead;
                    return true;
                }
            }

            curve = null;
            step = 0;
            forward = true;
            return false;
        }

        /// <summary>The fastest a train can go with every part of it on the bends it is on now.</summary>
        public float BendSpeedLimit(Train train)
        {
            var path = train.Path;
            float limit = float.MaxValue;
            if (path.Count == 0) return limit;

            int rear = Math.Max(0, (int)(train.Head - train.Length));
            int front = Math.Min(path.Count - 1, (int)train.Head);
            for (int i = rear; i <= front; i++)
            {
                if (Follows(path, i, out var curve, out _, out _))
                {
                    limit = Math.Min(limit, curve.Size >= 5 ? Settings.wideCurveSpeed
                        : curve.Size >= 3 ? Settings.mediumCurveSpeed : Settings.smallCurveSpeed);
                    continue;
                }

                int turn = Turn(path, i);
                if (turn == 0) continue;
                // Two bends the same way close together make a tight corner.
                bool tight = Turn(path, i - 1) == turn || Turn(path, i + 1) == turn
                    || Turn(path, i - 2) == turn || Turn(path, i + 2) == turn;
                limit = Math.Min(limit, tight ? Settings.tightBendSpeed : Settings.shortBendSpeed);
            }
            return limit;
        }

        /// <summary>Whether the path bends left (1), right (-1) or not at all on entering a leg.</summary>
        private int Turn(IReadOnlyList<RailLeg> path, int index)
        {
            if (index < 1 || index >= path.Count || Follows(path, index, out _, out _, out _)) return 0;
            Heading(path[index - 1].In, path[index - 1].Out, out float ax, out float ay);
            Heading(path[index].In, path[index].Out, out float bx, out float by);
            float cross = ax * by - ay * bx;
            return cross > 0.1f ? 1 : cross < -0.1f ? -1 : 0;
        }

        /// <summary>
        /// Where the middle of a train's car is and which way it points, in tiles, with whole
        /// numbers at tile centres. False while the car is in a depot.
        /// </summary>
        public bool CarPosition(Train train, int car, out float x, out float y, out float alongX, out float alongY)
        {
            x = y = alongX = alongY = 0f;
            if (!train.GetCar(car, out var leg, out var fraction)) return false;

            int index = train.Path.IndexOf(leg);
            if (index >= 0 && Follows(train.Path, index, out var curve, out int step, out bool forward))
            {
                float t = (step + (forward ? fraction : 1f - fraction)) / curve.Legs.Count;
                curve.Point(t, out x, out y, out alongX, out alongY);
                if (!forward)
                {
                    alongX = -alongX;
                    alongY = -alongY;
                }
                return true;
            }

            if (leg.Span != null)
            {
                Heading(leg.In, leg.Out, out alongX, out alongY);
                x = leg.Tile.X + alongX * (fraction - 0.5f);
                y = leg.Tile.Y + alongY * (fraction - 0.5f);
                return true;
            }
            TrackPoint(leg, fraction, out x, out y, out alongX, out alongY);
            return true;
        }

        /// <summary>
        /// A point on one leg of track, bent so that it runs smoothly into the track on either
        /// side. Short bends next to each other then look like one curve.
        /// </summary>
        public void TrackPoint(RailLeg leg, float t, out float x, out float y, out float alongX, out float alongY)
        {
            Heading(leg.In, leg.Out, out float dx, out float dy);
            Tangent(leg, leg.In, dx, dy, out float ax, out float ay);
            // Seen from the far end the track runs the other way.
            Tangent(leg, leg.Out, -dx, -dy, out float bx, out float by);
            bx = -bx;
            by = -by;

            Track.Offset(leg.In, out int inX, out int inY);
            Track.Offset(leg.Out, out int outX, out int outY);
            float x0 = leg.Tile.X + inX * 0.5f, y0 = leg.Tile.Y + inY * 0.5f;
            float x1 = leg.Tile.X + outX * 0.5f, y1 = leg.Tile.Y + outY * 0.5f;
            if (Rounded(leg, leg.In, out float rx, out float ry, out float rdx, out float rdy))
            {
                x0 += rx;
                y0 += ry;
                // Along the way of travel, which is into the tile here.
                if (rdx * -inX + rdy * -inY < 0f) { rdx = -rdx; rdy = -rdy; }
                ax = rdx;
                ay = rdy;
            }
            if (Rounded(leg, leg.Out, out rx, out ry, out rdx, out rdy))
            {
                x1 += rx;
                y1 += ry;
                if (rdx * outX + rdy * outY < 0f) { rdx = -rdx; rdy = -rdy; }
                bx = rdx;
                by = rdy;
            }
            float chord = (float)Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));

            float t2 = t * t, t3 = t2 * t;
            float h0 = 2 * t3 - 3 * t2 + 1, m0 = (t3 - 2 * t2 + t) * chord;
            float h1 = -2 * t3 + 3 * t2, m1 = (t3 - t2) * chord;
            x = h0 * x0 + m0 * ax + h1 * x1 + m1 * bx;
            y = h0 * y0 + m0 * ay + h1 * y1 + m1 * by;

            float d0 = 6 * t2 - 6 * t, n0 = (3 * t2 - 4 * t + 1) * chord;
            float d1 = -d0, n1 = (3 * t2 - 2 * t) * chord;
            alongX = d0 * x0 + n0 * ax + d1 * x1 + n1 * bx;
            alongY = d0 * y0 + n0 * ay + d1 * y1 + n1 * by;
        }

        private static void Heading(Side entry, Side exit, out float x, out float y)
        {
            Track.Offset(entry, out int inX, out int inY);
            Track.Offset(exit, out int outX, out int outY);
            float dx = outX - inX, dy = outY - inY;
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            x = dx / length;
            y = dy / length;
        }

        /// <summary>How far a line cuts inside the corner where a diagonal turns into a straight, in tiles.</summary>
        private const float CornerCut = 0.16f;

        /// <summary>
        /// Whether a straight and a diagonal meet at this side of a leg. An eighth of a turn cannot
        /// be taken there through the middle of the side without swaying, so the line cuts the
        /// corner: it crosses a little to the inside, pointing halfway between the two.
        /// </summary>
        private bool Rounded(RailLeg leg, Side side, out float x, out float y, out float alongX, out float alongY)
        {
            x = y = alongX = alongY = 0f;
            if (leg.Free != null || leg.Span != null) return false;
            var next = Track.Next(leg.Tile, side);
            if (!Map.Contains(next) || !Only(leg.Tile, side, out var near) || !Only(next, Track.Opposite(side), out var far)) return false;

            // One piece runs straight across, the other turns the corner.
            bool straight = near == Track.Opposite(side);
            if (straight == (far == side)) return false;
            var corner = straight ? next : leg.Tile;
            var shared = straight ? Track.Opposite(side) : side;
            var turn = straight ? far : near;

            // The corner has to be a step of a diagonal: the piece after it turns back again.
            var beyond = Track.Next(corner, turn);
            if (!Map.Contains(beyond) || !Only(corner, turn, out _) || !Only(beyond, Track.Opposite(turn), out var after)
                || after != Track.Opposite(shared)) return false;

            Track.Offset(turn, out int tx, out int ty);
            Track.Offset(shared, out int sx, out int sy);
            x = tx * CornerCut;
            y = ty * CornerCut;
            // Twenty-two and a half degrees off the straight, towards the diagonal.
            alongX = sx * 0.9239f - tx * 0.3827f;
            alongY = sy * 0.9239f - ty * 0.3827f;
            return true;
        }

        /// <summary>
        /// The way track should point where it crosses a side of a tile: halfway between the two
        /// pieces that meet there. At a junction each piece keeps its own direction.
        /// </summary>
        private void Tangent(RailLeg leg, Side side, float inwardX, float inwardY, out float x, out float y)
        {
            x = inwardX;
            y = inwardY;
            // Straight track stays straight, and it is the bend beside it that gives way.
            // Leaning a straight piece into a bend made it sway the other way first.
            if (leg.Out == Track.Opposite(leg.In)) return;
            var tile = leg.Tile;
            var next = Track.Next(tile, side);
            if (!Map.Contains(next)) return;
            Side far;
            if (leg.Free != null)
            {
                int height = leg.Free.HeightAt(side);
                if (!OnlyAt(tile, side, height, out _) || !OnlyAt(next, Track.Opposite(side), height, out far)) return;
            }
            else if (!Only(tile, side, out _) || !Only(next, Track.Opposite(side), out far)) return;

            // Beside straight track, or the end of a wide curve, which both cross the side squarely,
            // a bend starts off squarely too.
            if (far == side || leg.Free == null && IsCurveTrack(next, Track.Joining(Track.Opposite(side), far)))
            {
                Track.Offset(side, out int outX, out int outY);
                x = -outX;
                y = -outY;
                return;
            }

            // The neighbour's track, followed towards this tile.
            Heading(far, Track.Opposite(side), out float nx, out float ny);
            if (nx * inwardX + ny * inwardY <= 0.1f) return;
            float sx = nx + inwardX, sy = ny + inwardY;
            float length = (float)Math.Sqrt(sx * sx + sy * sy);
            x = sx / length;
            y = sy / length;
        }

        /// <summary>
        /// Whether track on the next tile reaches this end of a piece, but only by turning a right
        /// angle, which no train can. The two are drawn apart, so that they do not look joined.
        /// </summary>
        public bool TrackEndsApart(RailLeg leg, Side side)
        {
            var next = Track.Next(leg.Tile, side);
            if (leg.Free != null || !Map.Contains(next)) return false;
            var from = side == leg.Out ? leg.In : leg.Out;
            bool met = false;
            foreach (var exit in Track.Exits(Map.TrackAt(next), Track.Opposite(side)))
            {
                if (!Track.IsRightAngle(new RailLeg(leg.Tile, from, side), new RailLeg(next, Track.Opposite(side), exit))) return false;
                met = true;
            }
            return met;
        }

        /// <summary>The same for track at one height, on the ground or off it.</summary>
        private bool OnlyAt(TileCoord tile, Side side, int height, out Side other)
        {
            int found = 0;
            other = side;
            foreach (var free in Map.FreeTrackAt(tile))
            {
                if (!free.Has(side) || free.HeightAt(side) != height) continue;
                found++;
                other = free.Other(side);
            }
            if (EdgeHeight2(tile, side) == 2 * height)
            {
                foreach (var exit in Track.Exits(Map.TrackAt(tile), side))
                {
                    found++;
                    other = exit;
                }
            }
            return found == 1;
        }

        /// <summary>Whether just one piece on a tile reaches a side, and where that piece leads.</summary>
        private bool Only(TileCoord tile, Side side, out Side other)
        {
            int found = 0;
            other = side;
            foreach (var exit in Track.Exits(Map.TrackAt(tile), side))
            {
                found++;
                other = exit;
            }
            return found == 1;
        }
    }
}
