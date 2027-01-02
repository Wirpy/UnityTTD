using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The line every length of track is drawn and driven along. One rule makes them meet: where
    /// pieces share a side of a tile they go through the same point there, heading the same way.
    /// A wide curve passing the side says where that is; without one it follows from the pieces.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>Where a wide curve crosses from one tile to the next, and which way it then heads.</summary>
        private readonly struct Node
        {
            public readonly float X, Y, IntoX, IntoY;

            public Node(float x, float y, float intoX, float intoY)
            {
                X = x;
                Y = y;
                IntoX = intoX;
                IntoY = intoY;
            }
        }

        /// <summary>Made from the curves when first asked for, and again after they change.</summary>
        private Dictionary<(TileCoord, Side), Node> curveNodes;

        /// <summary>How nearly two directions must agree for one to be taken for the other.</summary>
        private const float Crossing = 0.3f;

        private bool CurveNode(RailLeg leg, Side side, out Node node)
        {
            node = default;
            // Something else may have joined since, so that is looked at every time.
            if (leg.Free != null || leg.Span != null || curves.Count == 0 || TrackEndsApart(leg, side)) return false;
            if (curveNodes == null) FindCurveNodes();
            return curveNodes.TryGetValue((leg.Tile, side), out node);
        }

        /// <summary>
        /// Where each curve crosses the sides of its tiles. At a junction track meets on the grid,
        /// so there the curve gives way: it goes through the middle of the side, and the rest of it
        /// bends smoothly to get there. A curve by itself keeps its arc.
        /// </summary>
        private void FindCurveNodes()
        {
            curveNodes = new Dictionary<(TileCoord, Side), Node>();
            foreach (var curve in curves)
            {
                var legs = curve.Legs;
                int count = legs.Count;
                // The sides it crosses, from its start to its end: where each is on the arc, how
                // far that is from the middle of the side, and whether that much is wanted.
                var arc = new Node[count + 1];
                var offX = new float[count + 1];
                var offY = new float[count + 1];
                var pinned = new bool[count + 1];
                var junction = new bool[count + 1];
                var middle = new (float X, float Y)[count + 1];
                for (int k = 0; k <= count; k++)
                {
                    var leg = legs[Math.Min(k, count - 1)];
                    var side = k < count ? leg.In : leg.Out;
                    Track.Offset(side, out int sx, out int sy);
                    middle[k] = (leg.Tile.X + sx * 0.5f, leg.Tile.Y + sy * 0.5f);
                    arc[k] = OnArc(curve, middle[k].X, middle[k].Y, k < count ? -sx : sx, k < count ? -sy : sy);
                    junction[k] = IsJunction(curve, k);
                    pinned[k] = k == 0 || k == count;
                }
                for (int k = 0; k <= count; k++)
                {
                    if (!junction[k]) continue;
                    Pin(k);
                    // At its own ends the arc already lies along the grid.
                    if (k == 0 || k == count) continue;
                    // A line running straight on into the curve stays straight while the curve does.
                    for (int step = -1; step <= 1; step += 2)
                    {
                        for (int j = k; ; j += step)
                        {
                            int leg = step > 0 ? j : j - 1;
                            if (leg < 0 || leg >= count || legs[leg].Out != Track.Opposite(legs[leg].In)) break;
                            if (!RunsOn(curve, k, step)) break;
                            Pin(j + step);
                        }
                    }
                }

                void Pin(int k)
                {
                    pinned[k] = true;
                    offX[k] = middle[k].X - arc[k].X;
                    offY[k] = middle[k].Y - arc[k].Y;
                }

                // Between pinned sides the difference from the arc passes smoothly from one to the next.
                for (int from = 0, to = 1; to <= count; to++)
                {
                    if (!pinned[to]) continue;
                    for (int k = from + 1; k < to; k++)
                    {
                        float share = (k - from) / (float)(to - from);
                        share = share * share * (3f - 2f * share);
                        offX[k] = offX[from] + (offX[to] - offX[from]) * share;
                        offY[k] = offY[from] + (offY[to] - offY[from]) * share;
                    }
                    from = to;
                }

                for (int k = 0; k <= count; k++)
                {
                    // The pieces at a junction find their own way through the middle of the side.
                    if (junction[k]) continue;
                    float x = arc[k].X + offX[k], y = arc[k].Y + offY[k];
                    float alongX = arc[k].IntoX, alongY = arc[k].IntoY;
                    if (k > 0 && k < count && (offX[k - 1] != 0f || offY[k - 1] != 0f || offX[k + 1] != 0f
                        || offY[k + 1] != 0f || offX[k] != 0f || offY[k] != 0f))
                    {
                        alongX = arc[k + 1].X + offX[k + 1] - arc[k - 1].X - offX[k - 1];
                        alongY = arc[k + 1].Y + offY[k + 1] - arc[k - 1].Y - offY[k - 1];
                        float length = (float)Math.Sqrt(alongX * alongX + alongY * alongY);
                        alongX /= length;
                        alongY /= length;
                    }
                    if (k < count) Add(legs[k].Tile, legs[k].In, new Node(x, y, alongX, alongY));
                    else Add(legs[k - 1].Tile, legs[k - 1].Out, new Node(x, y, -alongX, -alongY));
                }
            }

            // Both tiles that share the side are told, so that their pieces cannot part there.
            void Add(TileCoord tile, Side side, Node node)
            {
                if (curveNodes.ContainsKey((tile, side))) return;
                curveNodes.Add((tile, side), node);
                curveNodes.Add((Track.Next(tile, side), Track.Opposite(side)), new Node(node.X, node.Y, -node.IntoX, -node.IntoY));
            }
        }

        /// <summary>Where a curve's arc passes nearest a point, heading the way the curve runs.</summary>
        private static Node OnArc(TrackCurve curve, float nearX, float nearY, int wayX, int wayY)
        {
            const int Steps = 256;
            float nearest = float.MaxValue;
            Node node = default;
            for (int i = 0; i <= Steps; i++)
            {
                curve.Point(i / (float)Steps, out float x, out float y, out float alongX, out float alongY);
                float away = (x - nearX) * (x - nearX) + (y - nearY) * (y - nearY);
                if (away >= nearest) continue;
                nearest = away;
                float turn = alongX * wayX + alongY * wayY < 0f ? -1f : 1f;
                node = new Node(x, y, alongX * turn, alongY * turn);
            }
            return node;
        }

        /// <summary>Whether track other than the curve's own reaches one of the sides it crosses.</summary>
        private bool IsJunction(TrackCurve curve, int k)
        {
            var legs = curve.Legs;
            var leg = legs[Math.Min(k, legs.Count - 1)];
            var side = k < legs.Count ? leg.In : leg.Out;
            var next = Track.Next(leg.Tile, side);
            // Beyond one of the curve's ends, one piece is only the line carrying on.
            int others = k == 0 || k == legs.Count ? -1 : 0;
            foreach (var (tile, from) in new[] { (next, Track.Opposite(side)), (leg.Tile, side) })
            {
                // Anything besides the curve on its own tile is a branch.
                if (tile.Equals(leg.Tile)) others = Math.Max(others, 0);
                if (!Map.Contains(tile)) continue;
                foreach (var exit in Track.Exits(Map.TrackAt(tile), from))
                {
                    var piece = Track.Joining(from, exit);
                    bool own = (k > 0 && legs[k - 1].Tile.Equals(tile) && legs[k - 1].Piece == piece)
                        || (k < legs.Count && legs[k].Tile.Equals(tile) && legs[k].Piece == piece);
                    if (!own && ++others > 0) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Whether the other track at a junction is the straight line that the curve's straight
        /// pieces on one side of it carry on.
        /// </summary>
        private bool RunsOn(TrackCurve curve, int k, int step)
        {
            var legs = curve.Legs;
            var own = legs[step > 0 ? k : k - 1];
            var far = step > 0 ? own.In : own.Out;
            var beyond = Track.Next(own.Tile, far);
            return Map.Contains(beyond) && (Map.TrackAt(beyond) & own.Piece) != 0;
        }

        /// <summary>
        /// The direction all the pieces at a junction take through it: that of the line running
        /// straight on if there is one, else of a diagonal running on, else the middle way. A
        /// branch then leaves the line smoothly. A piece too far from that keeps its own.
        /// </summary>
        private void Junction(RailLeg leg, Side side, ref float x, ref float y)
        {
            var tile = leg.Tile;
            var next = Track.Next(tile, side);
            var back = Track.Opposite(side);
            if (TrackEndsApart(leg, side)) return;

            Track.Offset(side, out int outX, out int outY);
            float squareX = -outX, squareY = -outY;
            bool through = false, straight = false;
            int here = 0, there = 0, diagonals = 0;
            float diagonalX = 0f, diagonalY = 0f, sumX = 0f, sumY = 0f;
            foreach (var exit in Track.Exits(Map.TrackAt(tile), side))
            {
                here++;
                Heading(side, exit, out float hx, out float hy);
                sumX += hx;
                sumY += hy;
                bool onward = (Map.TrackAt(next) & Track.Joining(back, Track.Opposite(exit))) != 0;
                if (exit == back)
                {
                    straight = true;
                    through |= (Map.TrackAt(next) & Track.Joining(back, side)) != 0;
                }
                else if (onward)
                {
                    diagonals++;
                    diagonalX = hx;
                    diagonalY = hy;
                }
            }
            foreach (var exit in Track.Exits(Map.TrackAt(next), back))
            {
                there++;
                Heading(exit, back, out float hx, out float hy);
                sumX += hx;
                sumY += hy;
                straight |= exit == side;
            }
            // Nothing beyond, or nothing to agree with.
            if (here == 0 || there == 0) return;

            float wayX, wayY;
            if (through) { wayX = squareX; wayY = squareY; }
            else if (diagonals == 1) { wayX = diagonalX; wayY = diagonalY; }
            else if (straight) { wayX = squareX; wayY = squareY; }
            else
            {
                float length = (float)Math.Sqrt(sumX * sumX + sumY * sumY);
                if (length < 0.1f) return;
                wayX = sumX / length;
                wayY = sumY / length;
            }
            if (wayX * x + wayY * y < 0.5f) return;
            x = wayX;
            y = wayY;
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
            float rx, ry, rdx, rdy;
            bool inFixed = CurveNode(leg, leg.In, out var node);
            if (inFixed)
            {
                x0 = node.X;
                y0 = node.Y;
                // A line that only crosses here keeps its own direction.
                if (node.IntoX * dx + node.IntoY * dy > Crossing) { ax = node.IntoX; ay = node.IntoY; }
            }
            bool outFixed = CurveNode(leg, leg.Out, out node);
            if (outFixed)
            {
                x1 = node.X;
                y1 = node.Y;
                if (node.IntoX * -dx + node.IntoY * -dy > Crossing) { bx = -node.IntoX; by = -node.IntoY; }
            }
            if (!inFixed && Rounded(leg, leg.In, out rx, out ry, out rdx, out rdy))
            {
                x0 += rx;
                y0 += ry;
                // Along the way of travel, which is into the tile here.
                if (rdx * -inX + rdy * -inY < 0f) { rdx = -rdx; rdy = -rdy; }
                ax = rdx;
                ay = rdy;
            }
            if (!outFixed && Rounded(leg, leg.Out, out rx, out ry, out rdx, out rdy))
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
            var tile = leg.Tile;
            var next = Track.Next(tile, side);
            if (!Map.Contains(next)) return;
            if (leg.Free == null && (!Only(tile, side, out _) || !Only(next, Track.Opposite(side), out _)))
            {
                Junction(leg, side, ref x, ref y);
                return;
            }
            if (leg.Out == Track.Opposite(leg.In)) return;
            Side far;
            if (leg.Free != null)
            {
                int height = leg.Free.HeightAt(side);
                if (!OnlyAt(tile, side, height, out _) || !OnlyAt(next, Track.Opposite(side), height, out far)) return;
            }
            else Only(next, Track.Opposite(side), out far);

            // Beside straight track, which crosses the side squarely, a bend starts off squarely too.
            if (far == side)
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
