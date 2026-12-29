using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// How a computer company finds a way for a road or a railway. It goes round, climbs, bridges
    /// or tunnels, whichever comes cheapest. A railway that cannot get there so, or only by a long
    /// way round, also tries bridges and tunnels that bend and climb (<see cref="FreeTrack"/>).
    /// </summary>
    public partial class Simulation
    {
        private const int LongestPlannedSpan = 16;
        private const int MostPlanningSteps = 30000;
        /// <summary>A second look with shaped track comes on top of the first, so is kept short.</summary>
        private const int MostShapedSteps = 10000;

        // What each step counts for when ways are compared, roughly in proportion to price.
        private const int NewTileWeight = 10;
        private const int ExistingRoadWeight = 4;
        private const int BendWeight = 3;
        private const int SlopeWeight = 6;
        private const int CrossingWeight = 8;
        private const int SpanWeight = 20;
        private const int BridgeTileWeight = 22;
        private const int TunnelTileWeight = 30;

        /// <summary>How far above the ground a planned bend or climb may go, to keep it cheap.</summary>
        private const int HighestPlannedRise = 3;
        private const int FreeRampWeight = 22;
        private const int HeightWeight = 4;

        /// <summary>One step of a planned way: a tile of road or track, or a whole bridge or tunnel.</summary>
        private sealed class Stretch
        {
            public TileCoord Tile;
            /// <summary>The way the route is heading as it comes onto the tile, and as it leaves.</summary>
            public Side Heading;
            public Side Exit;
            /// <summary>The bridge or tunnel from this tile, or null.</summary>
            public Span Span;
            /// <summary>Raised or sunken track: its heights, in the order of its two sides, and what it costs.</summary>
            public bool Free;
            public int HeightA, HeightB, FreeCost;
        }

        /// <summary>The places still to look from: the lowest total first, then the first found.</summary>
        private sealed class PlanQueue
        {
            private readonly List<long> heap = new List<long>();
            public int Count => heap.Count;

            public void Clear() => heap.Clear();

            public void Add(int total, int order)
            {
                long item = (long)total << 32 | (uint)order;
                int i = heap.Count;
                heap.Add(item);
                for (; i > 0 && heap[(i - 1) / 2] > item; i = (i - 1) / 2) heap[i] = heap[(i - 1) / 2];
                heap[i] = item;
            }

            /// <summary>Removes the first and returns its order.</summary>
            public int Take()
            {
                long first = heap[0], last = heap[heap.Count - 1];
                heap.RemoveAt(heap.Count - 1);
                if (heap.Count > 0)
                {
                    int i = 0;
                    while (2 * i + 1 < heap.Count)
                    {
                        int child = 2 * i + 1;
                        if (child + 1 < heap.Count && heap[child + 1] < heap[child]) child++;
                        if (heap[child] >= last) break;
                        heap[i] = heap[child];
                        i = child;
                    }
                    heap[i] = last;
                }
                return (int)first;
            }
        }

        private struct PlanNode
        {
            public TileCoord Tile;
            public Side Heading;
            /// <summary>1 or 3 after a bend one way or the other, else 0.</summary>
            public int Bend;
            public int Cost;
            /// <summary>The node before this one, or -1 for a starting point.</summary>
            public int Back;
            /// <summary>The step that led here: its tile, how it was entered and left, and any bridge or tunnel.</summary>
            public TileCoord From;
            public Side Entered, Left;
            public Span Span;
            /// <summary>The height raised or sunken track has reached here, or -1 on the ground.</summary>
            public int Level;
            /// <summary>The raised or sunken piece that led here, if one did.</summary>
            public bool Free;
            public int HeightA, HeightB, FreeCost;
        }

        // Kept from one search to the next. A search looks at tens of thousands of places, and
        // making these afresh each time leaves the game pausing to clear them away.
        private readonly PlanQueue planOpen = new PlanQueue();
        private readonly List<PlanNode> planNodes = new List<PlanNode>();
        private readonly Dictionary<long, int> planBest = new Dictionary<long, int>();

        /// <summary>
        /// The cheapest way from one of the starting points, each a tile and the way it is entered,
        /// to a place where <paramref name="arrived"/> agrees. Null if none is found. No way may
        /// run on a <paramref name="taken"/> tile, only bridge or tunnel past it, and nothing at
        /// all may pass a <paramref name="closed"/> one.
        /// </summary>
        private List<Stretch> PlanWay(bool road, RailType railType, float speed,
            List<(TileCoord tile, Side heading)> starts, Func<TileCoord, Side, bool> arrived, List<TileCoord> targets,
            HashSet<TileCoord> taken = null, HashSet<TileCoord> closed = null)
        {
            var way = SearchWay(road, railType, speed, starts, arrived, targets, taken, closed, false, out int cost);
            if (road) return way;
            if (way != null)
            {
                // Looking again takes time, so only where the way found goes far round.
                int direct = int.MaxValue;
                foreach (var (tile, _) in starts)
                {
                    foreach (var target in targets) direct = Math.Min(direct, (NewTileWeight + 2) * tile.ManhattanDistance(target));
                }
                if (cost <= direct + direct / 2 + 5 * SpanWeight) return way;
            }
            var shaped = SearchWay(road, railType, speed, starts, arrived, targets, taken, closed, true, out int shapedCost);
            return shaped != null && (way == null || shapedCost < cost) ? shaped : way;
        }

        private List<Stretch> SearchWay(bool road, RailType railType, float speed,
            List<(TileCoord tile, Side heading)> starts, Func<TileCoord, Side, bool> arrived, List<TileCoord> targets,
            HashSet<TileCoord> taken, HashSet<TileCoord> closed, bool shaped, out int total)
        {
            total = 0;
            if (starts.Count == 0 || targets.Count == 0) return null;
            int lowX = int.MaxValue, lowY = int.MaxValue, highX = int.MinValue, highY = int.MinValue;
            foreach (var t in targets)
            {
                lowX = Math.Min(lowX, t.X);
                lowY = Math.Min(lowY, t.Y);
                highX = Math.Max(highX, t.X);
                highY = Math.Max(highY, t.Y);
            }
            int perTile = NewTileWeight + 2;
            int Ahead(TileCoord t) => perTile * (Math.Max(0, Math.Max(lowX - t.X, t.X - highX)) + Math.Max(0, Math.Max(lowY - t.Y, t.Y - highY)));

            // Ties go to whichever was found first, so every computer plans the same way.
            var open = planOpen;
            var nodes = planNodes;
            var best = planBest;
            open.Clear();
            nodes.Clear();
            best.Clear();
            // Four headings, four bends and a height to a tile.
            long Key(TileCoord t, Side heading, int bend, int level) => ((long)(t.Y * Map.Width + t.X) * 16 + (int)heading * 4 + bend) * (GameMap.MaxHeight + 2) + level + 1;

            void Add(PlanNode node)
            {
                if (!Map.Contains(node.Tile)) return;
                long key = Key(node.Tile, node.Heading, node.Bend, node.Level);
                if (best.TryGetValue(key, out var known) && known <= node.Cost) return;
                best[key] = node.Cost;
                open.Add(node.Cost + Ahead(node.Tile), nodes.Count);
                nodes.Add(node);
            }

            void Push(int back, TileCoord from, Side entered, Side left, Span span, TileCoord tile, Side heading, int bend, int cost) =>
                Add(new PlanNode { Tile = tile, Heading = heading, Bend = bend, Cost = cost, Back = back, From = from, Entered = entered, Left = left, Span = span, Level = -1 });

            bool Reached(TileCoord t, Side heading, int bend, int level, int cost) =>
                best.TryGetValue(Key(t, heading, bend, level), out var known) && known <= cost;

            // Pieces of raised or sunken track from a tile, entered at this height.
            void PushShaped(int at, PlanNode node, int level)
            {
                var tile = node.Tile;
                if (Map.SpanAt(tile) != null || taken != null && taken.Contains(tile) || closed != null && closed.Contains(tile)) return;
                var entry = Track.Opposite(node.Heading);
                foreach (var exit in Track.Sides)
                {
                    if (exit == entry) continue;
                    int bend = ((int)exit - (int)node.Heading + 4) % 4;
                    if (bend != 0 && bend == node.Bend) continue;
                    var next = Track.Next(tile, exit);
                    if (!Map.Contains(next)) continue;
                    var piece = Track.Joining(entry, exit);
                    Track.Ends(piece, out var a, out _);
                    for (int to = level - 1; to <= level + 1; to++)
                    {
                        if (to < 0 || to > GameMap.MaxHeight || Math.Min(level, to) > Map.TileHeight(tile) + HighestPlannedRise) continue;
                        // Along the ground it is ordinary track, which is looked at with the rest.
                        if (EdgeHeight2(tile, entry) == 2 * level && EdgeHeight2(tile, exit) == 2 * to && (level == to || !Map.IsFlat(tile))) continue;
                        // Somewhere already reached as cheaply is not worth checking again.
                        int least = node.Cost + BridgeTileWeight + (bend == 0 ? 0 : BendWeight) + (level == to ? 0 : SlopeWeight);
                        bool comesDown = EdgeHeight2(next, Track.Opposite(exit)) == 2 * to;
                        if (Reached(next, exit, bend, to, least) && (!comesDown || Reached(next, exit, bend, -1, least))) continue;
                        int heightA = a == entry ? level : to, heightB = a == entry ? to : level;
                        var free = new FreeTrack(tile, piece, heightA, heightB, railType, acting.Id);
                        if (!CheckPiece(free, out long price).Ok) continue;
                        int weight = Map.IsRaised(free) ? BridgeTileWeight + HeightWeight * (free.Low - Map.HighestCorner(tile) - 1)
                            : Map.IsBuried(free) ? TunnelTileWeight : FreeRampWeight;
                        var step = new PlanNode
                        {
                            Tile = next, Heading = exit, Bend = bend, Back = at, From = tile, Entered = node.Heading, Left = exit, Level = to,
                            Cost = node.Cost + weight + (bend == 0 ? 0 : BendWeight) + (level == to ? 0 : SlopeWeight),
                            Free = true, HeightA = heightA, HeightB = heightB, FreeCost = (int)price,
                        };
                        Add(step);
                        // Come down to the ground, it may carry on along it.
                        if (comesDown)
                        {
                            step.Level = -1;
                            Add(step);
                        }
                    }
                }
            }

            foreach (var (tile, heading) in starts) Push(-1, default, default, default, null, tile, heading, 0, 0);

            for (int steps = 0; open.Count > 0 && steps < (shaped ? MostShapedSteps : MostPlanningSteps); steps++)
            {
                int at = open.Take();
                var node = nodes[at];
                if (node.Cost > best[Key(node.Tile, node.Heading, node.Bend, node.Level)]) continue;
                if (node.Level >= 0)
                {
                    PushShaped(at, node, node.Level);
                    continue;
                }
                if (arrived(node.Tile, node.Heading))
                {
                    var way = new List<Stretch>();
                    for (var back = node; back.Back >= 0; back = nodes[back.Back])
                    {
                        way.Add(new Stretch
                        {
                            Tile = back.From, Heading = back.Entered, Exit = back.Left, Span = back.Span,
                            Free = back.Free, HeightA = back.HeightA, HeightB = back.HeightB, FreeCost = back.FreeCost,
                        });
                    }
                    way.Reverse();
                    if (CrossesItself(way)) continue;
                    total = node.Cost;
                    return way;
                }

                var tile = node.Tile;
                var heading = node.Heading;

                // Off the ground, where there is something next to it to get over or through.
                if (shaped && SomethingToPass(tile, heading, taken))
                {
                    var entry = Track.Opposite(heading);
                    var before = Track.Next(tile, entry);
                    int twice = EdgeHeight2(tile, entry);
                    if (twice % 2 == 0 && (!Map.Contains(before) || EdgeHeight2(before, heading) == twice)) PushShaped(at, node, twice / 2);
                }

                // Ground spoken for can only be bridged or tunnelled past.
                if (taken != null && taken.Contains(tile)) continue;

                // Along the ground: straight on, or a bend.
                foreach (var exit in Track.Sides)
                {
                    if (exit == Track.Opposite(heading)) continue;
                    int bend = ((int)exit - (int)heading + 4) % 4;
                    // Trains cannot turn 90 degrees, which two bends the same way would do.
                    if (!road && bend != 0 && bend == node.Bend) continue;
                    var next = Track.Next(tile, exit);
                    if (!Map.Contains(next) || !Map.Joins(tile, next)) continue;
                    int weight = GroundWeight(road, tile, heading, exit);
                    if (weight < 0) continue;
                    Push(at, tile, heading, exit, null, next, exit, road ? 0 : bend, node.Cost + weight);
                }

                // A road bridge or tunnel already there is free to use.
                var there = Map.SpanAt(tile);
                if (there != null)
                {
                    if (road && there.Road && there.Inward(tile) == heading)
                    {
                        Push(at, tile, heading, heading, there,
                            Track.Next(there.Other(tile), heading), heading, 0, node.Cost + ExistingRoadWeight * (there.Length + 1));
                    }
                    continue;
                }
                if (!ClearForEnd(tile)) continue;

                if (Rise(tile, heading) == 1)
                {
                    if (CheckTunnel(tile, road, out var tunnel).Ok && tunnel.Inward(tile) == heading && tunnel.Length <= LongestPlannedSpan
                        && (taken == null || !taken.Contains(tunnel.B)) && !PassesAny(tunnel, closed))
                    {
                        Push(at, tile, heading, heading, tunnel,
                            Track.Next(tunnel.B, heading), heading, 0, node.Cost + SpanWeight + TunnelTileWeight * tunnel.Length);
                    }
                }
                else if ((Rise(tile, heading) == 0 || Rise(tile, heading) == -1)
                    && (WorthBridging(tile, heading) || taken != null && taken.Contains(Track.Next(tile, heading))))
                {
                    var far = Track.Next(tile, heading);
                    int deck = Map.TileHeight(tile) + 1;
                    var level = new TileLayer(deck, deck + 1, road, TrackPieces.None);
                    for (int length = 2; length <= Math.Min(LongestPlannedSpan, Settings.maxBridgeLength); length++)
                    {
                        // What lies under the last stretch must be low enough, or no longer bridge will do.
                        if (!Map.Contains(far) || Highest(far) >= deck || !FitsUnderBridge(far)
                            || Map.SpanAt(far) != null || Overlaps(far, level) || closed != null && closed.Contains(far)) break;
                        far = Track.Next(far, heading);
                        if (!Map.Contains(far)) break;
                        if (taken != null && taken.Contains(far)) continue;
                        // Most lengths end in the water or at the wrong height, which is quick to see.
                        if (Map.TileHeight(far) + 1 != deck || !OpenForCompany(far)) continue;
                        // The tiles between were looked at one by one above, so are not looked at again.
                        if (!CheckBridge(tile, far, road, PlannedBridge(length - 1, speed), out var bridge, betweenChecked: true).Ok) continue;
                        Push(at, tile, heading, heading, bridge,
                            Track.Next(far, heading), heading, 0, node.Cost + SpanWeight + BridgeTileWeight * length);
                    }
                }
            }
            return null;
        }

        /// <summary>Whether anything but level open ground lies next to a tile, other than behind it.</summary>
        private bool SomethingToPass(TileCoord tile, Side heading, HashSet<TileCoord> taken)
        {
            foreach (var exit in Track.Sides)
            {
                if (exit == Track.Opposite(heading)) continue;
                var next = Track.Next(tile, exit);
                if (!Map.Contains(next)) continue;
                var type = Map[next];
                if (type != TileType.Grass && type != TileType.Trees || !Map.IsFlat(next) || Map.TileHeight(next) != Map.TileHeight(tile)
                    || Map.TrackAt(next) != TrackPieces.None || taken != null && taken.Contains(next)) return true;
            }
            return false;
        }

        private static bool PassesAny(Span span, HashSet<TileCoord> closed)
        {
            if (closed == null) return false;
            foreach (var tile in span.Between())
            {
                if (closed.Contains(tile)) return true;
            }
            return false;
        }

        /// <summary>
        /// Whether road here could become the way out of a depot beside it, in place of the road it
        /// opens onto now, which would cut its vehicles off.
        /// </summary>
        private bool WouldTurnADepot(TileCoord tile)
        {
            foreach (var next in Map.Neighbours(tile))
            {
                if (Map[next] == TileType.RoadDepot && RoadDepotEntrance(next, out _)) return true;
            }
            return false;
        }

        private bool IsDepotDoor(TileCoord tile)
        {
            foreach (var next in Map.Neighbours(tile))
            {
                if (Map[next] == TileType.RoadDepot && RoadDepotEntrance(next, out var door) && door.Equals(tile)) return true;
            }
            return false;
        }

        private bool BesideRoad(TileCoord tile)
        {
            foreach (var next in Map.Neighbours(tile))
            {
                if (Map[next] == TileType.Road) return true;
            }
            return false;
        }

        /// <summary>Whether there is something ahead to cross: water, road, track or lower ground.</summary>
        private bool WorthBridging(TileCoord tile, Side heading)
        {
            var next = Track.Next(tile, heading);
            if (!Map.Contains(next)) return false;
            var type = Map[next];
            return type == TileType.Water || type == TileType.Road || type == TileType.Rail || Map.TileHeight(next) < Map.TileHeight(tile);
        }

        /// <summary>
        /// What it counts to run road or track over a tile from one side to another, or -1 if it
        /// cannot be done.
        /// </summary>
        private int GroundWeight(bool road, TileCoord tile, Side heading, Side exit)
        {
            if (Map.SpanAt(tile) != null) return -1;
            var type = Map[tile];
            bool straight = heading == exit;
            var slope = Map.SlopeAt(tile);
            bool climbs = slope != Slope.Flat;
            // Only straight road and track can climb.
            if (climbs && (!straight || slope != (heading == Side.East || heading == Side.West ? Slope.AlongX : Slope.AlongY))) return -1;
            int extra = (climbs ? SlopeWeight : 0) + (straight ? 0 : BendWeight);
            bool open = type == TileType.Grass || type == TileType.Trees;

            if (road)
            {
                if (Map.IsBay(tile)) return -1;
                if (type == TileType.Road)
                {
                    // Over a level crossing only straight.
                    return Map.TrackAt(tile) != TrackPieces.None && !straight ? -1 : ExistingRoadWeight + extra;
                }
                // New road beside a stop would leave the stop on a bend.
                return open && Map.TrackAt(tile) == TrackPieces.None && !(BesideRoad(tile) && StopBends(added: tile))
                    && !WouldTurnADepot(tile) ? NewTileWeight + extra : -1;
            }

            if (open) return Map.TrackAt(tile) == TrackPieces.None ? NewTileWeight + extra : -1;
            bool crossing = type == TileType.Road && straight && !climbs && Map.TrackAt(tile) == TrackPieces.None
                && MayChange(Map.RoadOwnerAt(tile)).Ok && StopAt(tile) == null && TruckStopAt(tile) == null
                && !IsRoadWaypoint(tile) && !Map.HasTram(tile) && !IsDepotDoor(tile)
                && CanCross(tile, Track.Joining(Track.Opposite(heading), exit));
            return crossing ? NewTileWeight + CrossingWeight : -1;
        }

        /// <summary>The cheapest bridge no slower than the vehicle, or else the fastest there is.</summary>
        private BridgeKind PlannedBridge(int covered, float speed)
        {
            BridgeType choice = null;
            foreach (var type in BridgeType.All)
            {
                if (!CanBuild(type) || covered < type.Shortest || covered > type.Longest) continue;
                bool fast = type.TilesPerSecond >= speed;
                if (choice == null) choice = type;
                else if (choice.TilesPerSecond >= speed ? fast && type.PriceFactor < choice.PriceFactor : type.TilesPerSecond > choice.TilesPerSecond) choice = type;
            }
            return choice?.Kind ?? BridgeKind.Wooden;
        }

        /// <summary>Whether a way runs over a tile twice, or under or across its own bridges.</summary>
        private static bool CrossesItself(List<Stretch> way)
        {
            var used = new HashSet<TileCoord>();
            foreach (var stretch in way)
            {
                if (!used.Add(stretch.Tile)) return true;
                if (stretch.Span != null && !used.Add(stretch.Span.Other(stretch.Tile))) return true;
            }
            // Sunken track could run into a tunnel of the same line, which straight ones cannot.
            bool shaped = way.Exists(s => s.Free);
            foreach (var stretch in way)
            {
                if (stretch.Span == null || stretch.Span.Tunnel && !shaped) continue;
                foreach (var tile in stretch.Span.Between())
                {
                    if (!used.Add(tile)) return true;
                }
            }
            return false;
        }

        /// <summary>What the bridges and tunnels of a way will cost, before inflation.</summary>
        private int SpanCosts(List<Stretch> way, bool road, RailType railType)
        {
            int cost = 0;
            foreach (var stretch in way)
            {
                var span = stretch.Span;
                if (span == null || Map.SpanAt(stretch.Tile) != null) continue;
                cost += span.Tunnel ? TunnelPrice(span.Length + 1, road, railType)
                    : BridgePrice(BridgeType.Of(span.Bridge), span.Length + 1, road, railType);
            }
            return cost;
        }

        private CommandResult BuildPlannedSpan(Stretch stretch, bool road, RailType railType) => stretch.Span.Tunnel
            ? BuildTunnel(stretch.Tile, road, railType)
            : BuildBridge(stretch.Tile, stretch.Span.Other(stretch.Tile), road, railType, stretch.Span.Bridge);
    }
}
