using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// What is drawn where wide curves meet other track. A curve is drawn as an arc, which leaves
    /// the middles of its tiles and sides, so where track joins it the two need fitting together.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>
        /// Whether a piece a wide curve laid is also to be drawn where it lies. Where a line runs
        /// straight on into a curve's tiles and the arc bends away from it, trains going straight
        /// on use those pieces, which would otherwise not be seen.
        /// </summary>
        public bool CurveTrackShows(TileCoord tile, TrackPieces piece)
        {
            foreach (var curve in curves)
            {
                var legs = curve.Legs;
                for (int i = 0; i < legs.Count; i++)
                {
                    var leg = legs[i];
                    for (int end = 0; end < 2; end++)
                    {
                        var side = end == 0 ? leg.In : leg.Out;
                        int adjacent = end == 0 ? i - 1 : i + 1;
                        // At the curve's own two ends the line goes on along the arc.
                        if (adjacent < 0 || adjacent >= legs.Count) continue;
                        var next = Track.Next(leg.Tile, side);
                        if (!Map.Contains(next)) continue;
                        var onward = Track.Joining(Track.Opposite(side), Track.Opposite(end == 0 ? leg.Out : leg.In));
                        if ((Map.TrackAt(next) & onward) == 0) continue;
                        if (legs[adjacent].Tile.Equals(next) && legs[adjacent].Piece == onward) continue;

                        // Draw the curve's pieces that carry the same line on, away from the join.
                        int step = end == 0 ? 1 : -1;
                        for (int j = i; ; j += step)
                        {
                            if (legs[j].Tile.Equals(tile) && legs[j].Piece == piece) return true;
                            int further = j + step;
                            if (further < 0 || further >= legs.Count) break;
                            var a = legs[Math.Min(j, further)];
                            var b = legs[Math.Max(j, further)];
                            if (b.In != Track.Opposite(a.Out) || b.Out != Track.Opposite(a.In)) break;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>A line to be drawn: where it is, from 0 to 1.</summary>
        private delegate void DrawnLine(float t, out float x, out float y);

        /// <summary>
        /// How much of a curve's arc to draw, from 0 to 1. An end that runs into another curve stops
        /// where it meets it, so that its rails do not stick out of the far side.
        /// </summary>
        public void CurveSpan(TrackCurve curve, out float from, out float to)
        {
            void Arc(float t, out float x, out float y) => curve.Point(t, out x, out y, out _, out _);
            var first = curve.Legs[0];
            var last = curve.Legs[curve.Legs.Count - 1];
            from = Free(first.Tile, first.In, curve) ? 1f - Reach((float t, out float x, out float y) => Arc(1f - t, out x, out y), curve) : 0f;
            to = Free(last.Tile, last.Out, curve) ? Reach(Arc, curve) : 1f;
        }

        /// <summary>The same for a piece of track on a tile, whose end runs into a wide curve.</summary>
        public void PieceSpan(RailLeg leg, out float from, out float to)
        {
            from = 0f;
            to = 1f;
            if (curves.Count == 0) return;
            void Along(float t, out float x, out float y) => TrackPoint(leg, t, out x, out y, out _, out _);
            if (RunsIntoCurve(leg.Tile, leg.In))
                from = 1f - Reach((float t, out float x, out float y) => Along(1f - t, out x, out y), null);
            if (RunsIntoCurve(leg.Tile, leg.Out)) to = Reach(Along, null);
        }

        /// <summary>Whether no track drawn on the tile beyond carries a line on from this side.</summary>
        private bool Free(TileCoord tile, Side side, TrackCurve self)
        {
            var next = Track.Next(tile, side);
            if (!Map.Contains(next)) return true;
            foreach (var exit in Track.Exits(Map.TrackAt(next), Track.Opposite(side)))
            {
                var piece = Track.Joining(Track.Opposite(side), exit);
                if (!IsCurveTrack(next, piece) || CurveTrackShows(next, piece)) return false;
            }
            // Another curve may start or end just here.
            Track.Offset(side, out int dx, out int dy);
            float x = tile.X + dx * 0.5f, y = tile.Y + dy * 0.5f;
            foreach (var other in curves)
            {
                if (other == self) continue;
                for (int end = 0; end <= 1; end++)
                {
                    other.Point(end, out float ox, out float oy, out _, out _);
                    if (Math.Abs(ox - x) < 0.05f && Math.Abs(oy - y) < 0.05f) return false;
                }
            }
            return true;
        }

        private bool RunsIntoCurve(TileCoord tile, Side side)
        {
            var next = Track.Next(tile, side);
            if (!Map.Contains(next) || !Free(tile, side, null)) return false;
            foreach (var exit in Track.Exits(Map.TrackAt(next), Track.Opposite(side))) return true;
            return false;
        }

        /// <summary>The farthest from its end, in tiles, a line is cut back to where it meets a curve.</summary>
        private const float LongestOverrun = 1.2f;

        /// <summary>
        /// Where to stop drawing a line near its far end: at the first place within reach where it
        /// crosses another curve at a slant. Crossings nearer square are meant to go over.
        /// </summary>
        private float Reach(DrawnLine line, TrackCurve self)
        {
            const int Steps = 64;
            float stop = 1f, walked = 0f;
            line(1f, out float bx, out float by);
            float endX = bx, endY = by;
            for (int i = Steps - 1; i >= 0 && walked < LongestOverrun; i--)
            {
                float t = i / (float)Steps;
                line(t, out float ax, out float ay);
                foreach (var other in curves)
                {
                    if (other == self || !Near(other, endX, endY)) continue;
                    other.Point(0f, out float cx, out float cy, out _, out _);
                    for (int k = 1; k <= Steps; k++)
                    {
                        other.Point(k / (float)Steps, out float dx, out float dy, out _, out _);
                        if (Crosses(ax, ay, bx, by, cx, cy, dx, dy, out float share))
                        {
                            float past = walked + (1f - share) * Length(bx - ax, by - ay);
                            // Touching just at the end is a join, with nothing to cut.
                            if (past > 0.04f && past <= LongestOverrun) stop = t + share / Steps;
                        }
                        cx = dx;
                        cy = dy;
                    }
                }
                walked += Length(bx - ax, by - ay);
                bx = ax;
                by = ay;
            }
            return stop;
        }

        private static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        private static bool Near(TrackCurve curve, float x, float y)
        {
            foreach (var leg in curve.Legs)
            {
                if (Math.Abs(leg.Tile.X - x) <= 2f && Math.Abs(leg.Tile.Y - y) <= 2f) return true;
            }
            return false;
        }

        /// <summary>Whether two short lengths cross at a slant, and how far along the first they do.</summary>
        private static bool Crosses(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy, out float share)
        {
            share = 0f;
            float px = bx - ax, py = by - ay, qx = dx - cx, qy = dy - cy;
            float turn = px * qy - py * qx;
            float lengths = Length(px, py) * Length(qx, qy);
            // Between about 3 and 50 degrees apart.
            if (lengths <= 0f || Math.Abs(turn) < 0.05f * lengths || Math.Abs(turn) > 0.77f * lengths) return false;
            share = ((cx - ax) * qy - (cy - ay) * qx) / turn;
            float other = ((cx - ax) * py - (cy - ay) * px) / turn;
            return share >= 0f && share < 1f && other >= 0f && other < 1f;
        }
    }
}
