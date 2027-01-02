using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The tiles of a line of track or road through points picked on the map. A stretch of road is
    /// a straight run and a diagonal one. Track is routed as a whole, so that it only ever bends an
    /// eighth of a turn at a time, through the points as well as between them.
    /// </summary>
    public static class RoutePlan
    {
        /// <summary>
        /// The tiles through the points in order. For track each tile is beside the one before, as a
        /// drag of rail is; road steps cornerwise, as a drag of road does.
        /// </summary>
        public static List<TileCoord> Through(IReadOnlyList<TileCoord> points, bool road)
        {
            var tiles = new List<TileCoord>();
            if (points.Count == 0) return tiles;
            if (!road && Smooth(points, out var smooth, out _)) tiles = smooth;
            else
            {
                tiles.Add(points[0]);
                for (int i = 1; i < points.Count && tiles.Count < BuildPlan.Longest; i++) Stretch(tiles, points[i], road);
            }
            if (tiles.Count > BuildPlan.Longest) tiles.RemoveRange(BuildPlan.Longest, tiles.Count - BuildPlan.Longest);
            return tiles;
        }

        /// <summary>Whether a stretch is partly straight and partly diagonal, so has two ways round.</summary>
        public static bool HasElbow(TileCoord from, TileCoord to)
        {
            int wide = Math.Abs(to.X - from.X), tall = Math.Abs(to.Y - from.Y);
            return wide != 0 && tall != 0 && wide != tall;
        }

        /// <summary>
        /// The points with the corner added to each stretch that has been turned: a value of 1 for
        /// its end point takes the diagonal first, 2 the straight. <paramref name="source"/> gives,
        /// for each point returned, the number of the given point it leads to.
        /// </summary>
        public static List<TileCoord> Bent(IReadOnlyList<TileCoord> points, IReadOnlyDictionary<TileCoord, int> bends, List<int> source = null)
        {
            var through = new List<TileCoord>();
            for (int i = 0; i < points.Count; i++)
            {
                if (i > 0 && bends.TryGetValue(points[i], out int way) && way != 0 && HasElbow(points[i - 1], points[i]))
                {
                    TileCoord from = points[i - 1], to = points[i];
                    int slant = Math.Min(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y));
                    int x = Math.Sign(to.X - from.X) * slant, y = Math.Sign(to.Y - from.Y) * slant;
                    through.Add(way == 1 ? from.Offset(x, y) : to.Offset(-x, -y));
                    source?.Add(i);
                }
                through.Add(points[i]);
                source?.Add(i);
            }
            return through;
        }

        /// <summary>
        /// The number of the point before which a new one belongs, to lie on the stretch that
        /// passes over this tile, or -1 if the line does not pass over it.
        /// </summary>
        public static int StretchAt(IReadOnlyList<TileCoord> points, TileCoord tile, bool road)
        {
            var tiles = new List<TileCoord>();
            if (points.Count == 0) return -1;
            if (!road && Smooth(points, out var smooth, out var stretches))
            {
                for (int t = 1; t < smooth.Count; t++)
                {
                    if (smooth[t].Equals(tile) && !tile.Equals(points[stretches[t]])) return stretches[t];
                }
                return -1;
            }
            tiles.Add(points[0]);
            for (int i = 1; i < points.Count; i++)
            {
                int before = tiles.Count;
                Stretch(tiles, points[i], road);
                for (int t = before; t < tiles.Count; t++)
                {
                    if (tiles[t].Equals(tile) && !tile.Equals(points[i])) return i;
                }
            }
            return -1;
        }

        /// <summary>How far outside the points a line may swing to come round to one of them.</summary>
        private const int Swing = 8;
        /// <summary>The search gives up after this many states, and the plain line is used instead.</summary>
        private const int MostStates = 400000;
        /// <summary>What a bend costs beside a tile of length, so that a line has no more than it needs.</summary>
        private const float BendCost = 0.1f;
        /// <summary>The steps that must follow a bend before the next.</summary>
        private const int BetweenBends = 2;

        /// <summary>East, then each eighth of a turn to the left.</summary>
        private static readonly (int x, int y)[] Ways = { (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) };

        private struct State : IEquatable<State>
        {
            public int X, Y, Way, Run, Next;
            /// <summary>On a diagonal, whether the next step is along x.</summary>
            public bool AlongX;

            public bool Equals(State other) => X == other.X && Y == other.Y && Way == other.Way && Run == other.Run
                && Next == other.Next && AlongX == other.AlongX;

            public override bool Equals(object other) => other is State state && Equals(state);

            public override int GetHashCode() => unchecked(((((X * 4099 + Y) * 8 + Way) * 3 + Run) * 2 + (AlongX ? 1 : 0)) * 31 + Next);
        }

        private static List<TileCoord> lastPoints;
        private static List<TileCoord> lastTiles;
        private static List<int> lastStretches;

        /// <summary>
        /// The shortest track through the points that never bends more than an eighth of a turn at
        /// once. <paramref name="stretches"/> gives, for each tile, the number of the point it leads to.
        /// The last answer is kept, as the preview asks again for every frame.
        /// </summary>
        private static bool Smooth(IReadOnlyList<TileCoord> points, out List<TileCoord> tiles, out List<int> stretches)
        {
            if (!Same(points, lastPoints))
            {
                Search(points, out lastTiles, out lastStretches);
                lastPoints = new List<TileCoord>(points);
            }
            tiles = lastTiles == null ? null : new List<TileCoord>(lastTiles);
            stretches = lastStretches;
            return tiles != null;
        }

        private static bool Same(IReadOnlyList<TileCoord> a, List<TileCoord> b)
        {
            if (b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (!a[i].Equals(b[i])) return false;
            }
            return true;
        }

        private static void Search(IReadOnlyList<TileCoord> points, out List<TileCoord> tiles, out List<int> stretches)
        {
            tiles = null;
            stretches = null;
            // A point given twice over is one point.
            var at = new List<int> { 0 };
            for (int i = 1; i < points.Count; i++)
            {
                if (!points[i].Equals(points[at[at.Count - 1]])) at.Add(i);
            }
            if (at.Count < 2) return;

            int left = points[0].X, right = left, low = points[0].Y, high = low;
            foreach (var point in points)
            {
                left = Math.Min(left, point.X);
                right = Math.Max(right, point.X);
                low = Math.Min(low, point.Y);
                high = Math.Max(high, point.Y);
            }
            // Never further below nought than the points themselves are.
            left = Math.Max(Math.Min(left, 0), left - Swing);
            low = Math.Max(Math.Min(low, 0), low - Swing);
            right += Swing;
            high += Swing;

            // What is left to go from each point to the last.
            var after = new float[at.Count];
            for (int i = at.Count - 2; i > 0; i--) after[i] = after[i + 1] + Distance(points[at[i]], points[at[i + 1]]);

            var open = new SortedSet<(float total, int order, int node)>();
            var nodes = new List<(State state, float cost, int from)>();
            var best = new Dictionary<State, float>();
            void Offer(State state, float cost, int from)
            {
                if (best.TryGetValue(state, out var had) && had <= cost) return;
                best[state] = cost;
                float to = state.Next < at.Count ? Distance(new TileCoord(state.X, state.Y), points[at[state.Next]]) + after[state.Next] : 0f;
                nodes.Add((state, cost, from));
                // Leaning towards what is nearer the end saves looking at every line of the same length.
                open.Add((cost + to * 1.02f, -nodes.Count, nodes.Count - 1));
            }

            for (int way = 0; way < 8; way++)
            {
                var start = new State { X = points[0].X, Y = points[0].Y, Way = way, Run = BetweenBends, Next = 1 };
                bool slanted = (way & 1) != 0;
                start.AlongX = true;
                Offer(start, 0f, -1);
                if (!slanted) continue;
                start.AlongX = false;
                Offer(start, 0f, -1);
            }

            while (open.Count > 0 && nodes.Count < MostStates)
            {
                var first = open.Min;
                open.Remove(first);
                var (state, cost, _) = nodes[first.node];
                if (best[state] < cost) continue;
                if (state.Next >= at.Count)
                {
                    Trace(nodes, first.node, at, out tiles, out stretches);
                    return;
                }
                for (int turn = -1; turn <= 1; turn++)
                {
                    if (turn != 0 && state.Run < BetweenBends) continue;
                    int way = (state.Way + turn + 8) % 8;
                    var (x, y) = Ways[way];
                    bool slanted = x != 0 && y != 0;
                    // Coming off a straight, a diagonal starts with the step across it.
                    bool alongX = !slanted ? x != 0 : turn == 0 ? state.AlongX : Ways[state.Way].x == 0;
                    var next = new State
                    {
                        X = state.X + (alongX ? x : 0),
                        Y = state.Y + (alongX ? 0 : y),
                        Way = way,
                        Run = turn == 0 ? Math.Min(BetweenBends, state.Run + 1) : 1,
                        Next = state.Next,
                        AlongX = slanted ? !alongX : true,
                    };
                    if (next.X < left || next.X > right || next.Y < low || next.Y > high) continue;
                    float length = slanted ? 0.7071f : 1f;
                    if (next.X == points[at[next.Next]].X && next.Y == points[at[next.Next]].Y) next.Next++;
                    Offer(next, cost + length + (turn == 0 ? 0f : BendCost), first.node);
                }
            }
        }

        /// <summary>The length of the shortest run of straights and diagonals between two tiles.</summary>
        private static float Distance(TileCoord a, TileCoord b)
        {
            int wide = Math.Abs(a.X - b.X), tall = Math.Abs(a.Y - b.Y);
            return Math.Abs(wide - tall) + Math.Min(wide, tall) * 1.4142f;
        }

        private static void Trace(List<(State state, float cost, int from)> nodes, int end, List<int> at,
            out List<TileCoord> tiles, out List<int> stretches)
        {
            tiles = new List<TileCoord>();
            stretches = new List<int>();
            for (int node = end; node >= 0; node = nodes[node].from)
            {
                var state = nodes[node].state;
                tiles.Add(new TileCoord(state.X, state.Y));
                int from = nodes[node].from;
                // The point this step was on its way to, which is the one it may have just reached.
                stretches.Add(at[from < 0 ? 0 : nodes[from].state.Next]);
            }
            tiles.Reverse();
            stretches.Reverse();
        }

        private static void Stretch(List<TileCoord> tiles, TileCoord to, bool road)
        {
            var from = tiles[tiles.Count - 1];
            int dx = to.X - from.X, dy = to.Y - from.Y, sx = Math.Sign(dx), sy = Math.Sign(dy);
            int wide = Math.Abs(dx), tall = Math.Abs(dy), slant = Math.Min(wide, tall), straight = Math.Abs(wide - tall);
            bool alongX = wide >= tall;
            // Going on cornerwise if the line so far ends that way, so that there is one bend fewer.
            bool slantFirst = EndsSlanted(tiles, sx, sy);

            void Step(int x, int y) => tiles.Add(tiles[tiles.Count - 1].Offset(x, y));
            void Straight()
            {
                for (int i = 0; i < straight; i++) Step(alongX ? sx : 0, alongX ? 0 : sy);
            }
            void Slant()
            {
                for (int i = 0; i < slant; i++)
                {
                    if (road) Step(sx, sy);
                    else
                    {
                        // Turn about, starting across the way the straight run goes.
                        bool xFirst = slantFirst ? alongX : !alongX;
                        Step(xFirst ? sx : 0, xFirst ? 0 : sy);
                        Step(xFirst ? 0 : sx, xFirst ? sy : 0);
                    }
                }
            }

            if (slantFirst)
            {
                Slant();
                Straight();
            }
            else
            {
                Straight();
                Slant();
            }
        }

        private static bool EndsSlanted(List<TileCoord> tiles, int sx, int sy)
        {
            int n = tiles.Count;
            if (n < 2) return false;
            TileCoord a = tiles[n - 2], b = tiles[n - 1];
            int x = b.X - a.X, y = b.Y - a.Y;
            if (x != 0 && y != 0) return x == sx && y == sy;
            if (n < 3) return false;
            var c = tiles[n - 3];
            int wx = b.X - c.X, wy = b.Y - c.Y;
            return Math.Abs(wx) == 1 && Math.Abs(wy) == 1 && wx == sx && wy == sy;
        }
    }
}
