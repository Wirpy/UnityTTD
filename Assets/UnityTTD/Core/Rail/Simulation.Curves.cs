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

        /// <summary>One way a leg of a curve can be bedded, and the heights it crosses its sides at.</summary>
        private struct Footing
        {
            public Bed Bed;
            public int In, Out;
        }

        /// <summary>
        /// The ways one leg can lie: on the ground where it can follow it, and on the ramp or
        /// foundation that track there would get. A tile with track keeps the bed it has.
        /// </summary>
        private List<Footing> Footings(RailLeg leg)
        {
            var found = new List<Footing>();
            var was = BedAt(leg.Tile);
            var existing = Map.TrackAt(leg.Tile);
            void Offer(Bed bed)
            {
                Lay(leg.Tile, bed);
                // Nothing tilts sideways, except a corner piece climbing a hillside.
                bool fits = OnHillside(leg.Tile) ? (leg.Piece & StraightPieces) == 0
                        || Map.SlopeAt(leg.Tile) == (leg.Piece == TrackPieces.WestEast ? Slope.AlongX : Slope.AlongY)
                    : Map.SlopeAt(leg.Tile) != Slope.AlongX && Map.SlopeAt(leg.Tile) != Slope.AlongY
                        ? LevelAsBuilt(leg.Tile, leg.In) && LevelAsBuilt(leg.Tile, leg.Out)
                        // A ramp.
                        : Map.SlopeAt(leg.Tile) == (leg.Piece == TrackPieces.WestEast ? Slope.AlongX : Slope.AlongY);
                if (fits) found.Add(new Footing { Bed = bed, In = Map.EdgeHeight2(leg.Tile, leg.In), Out = Map.EdgeHeight2(leg.Tile, leg.Out) });
                Lay(leg.Tile, was);
            }
            if (existing != TrackPieces.None)
            {
                Offer(was);
                return found;
            }
            Offer(new Bed(false));
            if (TrackBed(leg.Tile, leg.Piece, false) is Bed built && built.Founded) Offer(built);
            return found;
        }

        /// <summary>How much worse a step where a curve meets other track is than a foundation.</summary>
        private const int StepAtEnd = 100;

        private int Steps(RailLeg leg, Side side, int height)
        {
            var next = Track.Next(leg.Tile, side);
            var facing = Track.Opposite(side);
            return Map.Contains(next) && HasTrackFacing(next, facing) && Map.EdgeHeight2(next, facing) != height ? StepAtEnd : 0;
        }

        /// <summary>
        /// The bed for each leg of a curve that leaves no step along it, with as few foundations as
        /// will do. Null if there is none, and then <paramref name="broken"/> is where it gives out.
        /// </summary>
        private Bed[] BedCurve(TrackCurve curve, out TileCoord broken)
        {
            int count = curve.Legs.Count;
            var options = new List<Footing>[count];
            var cost = new int[count][];
            var from = new int[count][];
            broken = curve.Legs[0].Tile;
            for (int i = 0; i < count; i++)
            {
                var leg = curve.Legs[i];
                broken = leg.Tile;
                options[i] = Footings(leg);
                cost[i] = new int[options[i].Count];
                from[i] = new int[options[i].Count];
                bool reached = false;
                for (int j = 0; j < options[i].Count; j++)
                {
                    var option = options[i][j];
                    int best = i == 0 ? Steps(leg, leg.In, option.In) : int.MaxValue;
                    for (int k = 0; i > 0 && k < options[i - 1].Count; k++)
                    {
                        if (cost[i - 1][k] >= best || options[i - 1][k].Out != option.In) continue;
                        best = cost[i - 1][k];
                        from[i][j] = k;
                    }
                    if (best != int.MaxValue)
                    {
                        reached = true;
                        best += option.Bed.Founded ? 1 : 0;
                        if (i == count - 1) best += Steps(leg, leg.Out, option.Out);
                    }
                    cost[i][j] = best;
                }
                if (!reached) return null;
            }

            int at = 0;
            for (int j = 1; j < options[count - 1].Count; j++)
            {
                if (cost[count - 1][j] < cost[count - 1][at]) at = j;
            }
            var beds = new Bed[count];
            for (int i = count - 1; i >= 0; i--)
            {
                beds[i] = options[i][at].Bed;
                at = from[i][at];
            }
            return beds;
        }

        /// <summary>Why one tile cannot take a leg of a curve, whatever the ground does.</summary>
        private CommandResult TakesCurve(RailLeg leg, RailType railType)
        {
            if (!Map.Contains(leg.Tile)) return CommandResult.Fail("The curve would leave the map.");
            if (!OpenForCompany(leg.Tile) && Map[leg.Tile] != TileType.Rail)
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
            return CommandResult.Success;
        }

        /// <summary>The tiles that keep a drag of the curve tool from being built.</summary>
        internal List<TileCoord> CurveTrouble(IReadOnlyList<TileCoord> drag, bool flip, RailType railType)
        {
            var bad = new List<TileCoord>();
            var curve = PlanCurveByDrag(drag, out _, flip);
            if (curve == null) return bad;
            foreach (var leg in curve.Legs)
            {
                if (Map.Contains(leg.Tile) && (!TakesCurve(leg, railType).Ok || Footings(leg).Count == 0)) bad.Add(leg.Tile);
            }
            if (bad.Count > 0) return bad;
            if (BedCurve(curve, out var broken) == null) bad.Add(broken);
            return bad;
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
                var takes = TakesCurve(leg, railType);
                if (!takes.Ok) return takes.Where(leg.Tile);
                if ((Map.TrackAt(leg.Tile) & leg.Piece) != 0) continue;

                fresh++;
                cost += RailCost(railType);
                var type = Map[leg.Tile];
                if (type == TileType.Trees) cost += Settings.clearTreesCost;
                else if (OpenForCompany(leg.Tile)) cost += GrassCost(leg.Tile);
            }
            var beds = BedCurve(curve, out var broken);
            if (beds == null) return CommandResult.Fail("A curve cannot follow the ground there.").Where(broken);
            if (fresh == 0) return CommandResult.Fail("There is already track there.");
            for (int i = 0; i < beds.Length; i++)
            {
                if (beds[i].Founded && !BedAt(curve.Legs[i].Tile).Same(beds[i])) cost += Settings.foundationCost;
            }

            var result = Pay(cost);
            if (!result.Ok) return result;
            for (int i = 0; i < beds.Length; i++)
            {
                var leg = curve.Legs[i];
                if ((Map.TrackAt(leg.Tile) & leg.Piece) != 0) continue;
                if (Map[leg.Tile] == TileType.Trees) TreesCleared(leg.Tile);
                Lay(leg.Tile, beds[i]);
                changedTiles.Add(leg.Tile);
                Map.SetTrack(leg.Tile, Map.TrackAt(leg.Tile) | leg.Piece);
                Map.SetRailType(leg.Tile, railType);
                Map[leg.Tile] = TileType.Rail;
                Map.SetOwner(leg.Tile, acting.Id);
                curve.Added.Add((leg.Tile, leg.Piece));
            }
            // A straight run is ordinary track, taken up a piece at a time.
            if (!curve.Straight) curves.Add(curve);
            return result;
        }

        /// <summary>
        /// Lays the curve that a drag across the grid describes: it starts where the drag starts,
        /// goes on from track already leading there or else the way the drag first moved, and
        /// turns towards where the drag ends. The further the drag, the wider the curve.
        /// <paramref name="flip"/> bends it the other way round.
        /// </summary>
        public CommandResult BuildCurveByDrag(IReadOnlyList<TileCoord> drag, RailType railType = RailType.Rail, bool flip = false)
        {
            var curve = PlanCurveByDrag(drag, out var error, flip);
            if (curve == null) return CommandResult.Fail(error);
            return Available(railType) ? Lay(curve, railType) : NotYet();
        }

        /// <summary>
        /// The curve, S-bend or straight a drag describes, without laying it; null, with why, only
        /// for a drag that has not left its first tile.
        /// </summary>
        public TrackCurve PlanCurveByDrag(IReadOnlyList<TileCoord> drag, out string error, bool flip = false)
        {
            error = null;
            if (drag.Count < 2 || drag[0].Equals(drag[drag.Count - 1]))
            {
                error = "Drag from the start of the curve towards its end.";
                return null;
            }
            var start = drag[0];
            var end = drag[drag.Count - 1];
            int dx = end.X - start.X, dy = end.Y - start.Y;
            int Ahead(Side way)
            {
                Track.Offset(way, out int x, out int y);
                return dx * x + dy * y;
            }

            var heading = Track.Toward(start, drag[1]);
            bool joined = false;
            foreach (var side in Track.Sides)
            {
                var way = Track.Opposite(side);
                if (!Map.Contains(start) || !LeadsInto(start, side) || Ahead(way) <= 0) continue;
                heading = way;
                joined = true;
            }
            var alongX = dx >= 0 ? Side.East : Side.West;
            var alongY = dy >= 0 ? Side.North : Side.South;
            // A drag that doubled back heads off the longer way.
            if (!joined && Ahead(heading) <= 0) heading = Math.Abs(dx) >= Math.Abs(dy) ? alongX : alongY;
            if (flip && dx != 0 && dy != 0) heading = heading == alongX || heading == Track.Opposite(alongX) ? alongY : alongX;

            Track.Offset(heading, out int ux, out int uy);
            int ahead = Ahead(heading);
            int aside = dy * ux - dx * uy;
            if (aside == 0) return TrackCurve.PlanStraight(start, heading, Math.Min(ahead + 1, BuildPlan.Longest));
            // Ending just one tile to the side, well ahead, asks for an S-bend.
            if (Math.Abs(aside) == 1 && ahead >= 2)
            {
                int length = ahead % 2 == 0 ? ahead + 1 : ahead;
                return TrackCurve.PlanSBend(start, heading, aside > 0, Math.Min(length, TrackCurve.SBendLengths[TrackCurve.SBendLengths.Length - 1]));
            }

            int reach = Math.Max(ahead, Math.Abs(aside)) + 1;
            int size = Math.Max(TrackCurve.Sizes[0], Math.Min(reach, TrackCurve.Sizes[TrackCurve.Sizes.Length - 1]));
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
