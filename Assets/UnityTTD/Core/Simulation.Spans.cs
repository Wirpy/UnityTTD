using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Bridges and tunnels. As in OpenTTD they run straight, a bridge lands on flat ground or on
    /// a slope falling away under it, and a tunnel goes into a hillside and comes out at the same
    /// height. Unlike OpenTTD, bridges may cross each other at different heights.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>Builds a bridge for road, or else rail, from one end tile to the other.</summary>
        /// <summary>A bridge of the given kind for road, or for plain rail.</summary>
        public CommandResult BuildBridge(TileCoord from, TileCoord to, bool road, BridgeKind kind) =>
            BuildBridge(from, to, road, RailType.Rail, kind);

        public CommandResult BuildBridge(TileCoord from, TileCoord to, bool road, RailType railType = RailType.Rail, BridgeKind kind = BridgeKind.Wooden)
        {
            if (Map.Contains(from) && Map.Contains(to) && Map.SpanAt(from) is Span old && !old.Tunnel && !old.Water
                && old.Road == road && old.Other(from).Equals(to)) return ChangeBridge(old, kind);
            if (!road && !Available(railType)) return NotYet();
            var founded = new List<TileCoord>();
            var allowed = CheckBridge(from, to, road, kind, out var span, founded: founded);
            if (!allowed.Ok) return allowed;
            var result = Build(span, BridgePrice(BridgeType.Of(kind), span.Length + 1, road, railType)
                + founded.Count * Settings.foundationCost, railType);
            if (!result.Ok) return result;
            foreach (var end in founded)
            {
                Map.SetFoundation(end, true);
                changedTiles.Add(end);
            }
            return result;
        }

        /// <summary>Whether a bridge may be built there now, and if so what it would be.</summary>
        private CommandResult CheckBridge(TileCoord from, TileCoord to, bool road, BridgeKind kind, out Span span, TileCoord? fromRoad = null,
            bool betweenChecked = false, List<TileCoord> founded = null)
        {
            span = null;
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");
            if (from.X != to.X && from.Y != to.Y) return CommandResult.Fail("A bridge has to run straight.");
            int length = from.ManhattanDistance(to);
            if (length < 2) return CommandResult.Fail("Drag from one end of the bridge to the other.");
            if (length > Settings.maxBridgeLength) return CommandResult.Fail($"A bridge can be {Settings.maxBridgeLength} tiles long at most.");

            // Not Enum.IsDefined, which is slow and computer companies ask this thousands of times at once.
            if ((uint)kind >= (uint)BridgeType.All.Length) return CommandResult.Fail("There is no such bridge.");
            var type = BridgeType.Of(kind);
            if (!CanBuild(type)) return CommandResult.Fail($"{type.Name} bridges appear in {type.Year}.");
            if (length - 1 < type.Shortest) return CommandResult.Fail($"A {type.Name.ToLowerInvariant()} bridge has to cross at least {type.Shortest} tiles.");
            if (length - 1 > type.Longest) return CommandResult.Fail($"A {type.Name.ToLowerInvariant()} bridge can cross {type.Longest} tiles at most.");

            var forward = Track.Toward(from, to);
            foreach (var end in new[] { from, to })
            {
                if (!ClearForEnd(end) && !end.Equals(fromRoad)) return CommandResult.Fail("Both ends of a bridge need open ground.");
            }
            // Each end meets the deck as it lies, if it is flat or falls away under the bridge, or
            // on a foundation that makes it level, where the caller is one that may add it.
            bool foundations = founded != null;
            int rise = Rise(from, forward), farRise = Rise(to, Track.Opposite(forward));
            int lies = rise == 0 || rise == -1 ? Map.TileHeight(from) + 1 : -1;
            int farLies = farRise == 0 || farRise == -1 ? Map.TileHeight(to) + 1 : -1;
            int raised = foundations && !Map.IsFlat(from) ? Highest(from) + 1 : -1;
            int farRaised = foundations && !Map.IsFlat(to) ? Highest(to) + 1 : -1;
            if (lies < 0 && raised < 0 || farLies < 0 && farRaised < 0)
            {
                return CommandResult.Fail("A bridge starts on flat ground or on a slope going down under it.");
            }
            // As few foundations as will bring the two ends to one height.
            int deck = -1, fewest = 3;
            foreach (var (height, needs) in new[] { (lies, 0), (raised, 1) })
            {
                foreach (var (farHeight, farNeeds) in new[] { (farLies, 0), (farRaised, 1) })
                {
                    if (height < 0 || height != farHeight || needs + farNeeds >= fewest) continue;
                    deck = height;
                    fewest = needs + farNeeds;
                }
            }
            if (deck < 0) return CommandResult.Fail("Both ends of a bridge have to be at the same height.");
            if (deck > GameMap.MaxHeight) return CommandResult.Fail("The bridge would be too high.");
            if (founded != null)
            {
                if (lies != deck) founded.Add(from);
                if (farLies != deck) founded.Add(to);
            }

            span = new Span(from, to, false, road, deck, kind);
            if (betweenChecked) return CommandResult.Success;
            foreach (var tile in span.Between())
            {
                if (Map.SpanAt(tile) != null || !FitsUnderBridge(tile) && !StationFitsUnder(tile, deck)) return CommandResult.Fail("Something there is too tall to bridge.");
                if (Highest(tile) >= deck) return CommandResult.Fail("The ground is too high for the bridge.");
                if (Overlaps(tile, span.Layer)) return CommandResult.Fail("Another bridge or tunnel is at that height.");
            }
            return CommandResult.Success;
        }

        /// <summary>As in OpenTTD, building another kind of bridge over one replaces it where it stands.</summary>
        private CommandResult ChangeBridge(Span span, BridgeKind kind)
        {
            if ((uint)kind >= (uint)BridgeType.All.Length) return CommandResult.Fail("There is no such bridge.");
            var type = BridgeType.Of(kind);
            if (kind == span.Bridge) return CommandResult.Fail("That bridge is there already.");
            if (!CanBuild(type)) return CommandResult.Fail($"{type.Name} bridges appear in {type.Year}.");
            if (span.Length - 1 < type.Shortest || span.Length - 1 > type.Longest) return CommandResult.Fail($"A {type.Name.ToLowerInvariant()} bridge cannot be that long.");
            var allowed = MayChange(span.Road ? Map.RoadOwnerAt(span.A) : Map.OwnerAt(span.A));
            if (!allowed.Ok) return allowed;
            if (span.Road && townRoads.TryGetValue(span.A, out var builder) && builder != null && CouncilsObject
                && builder.RatingOf(acting.Id) < RatingNeededForBridge) return Refused(builder);
            var result = Pay(BridgePrice(type, span.Length + 1, span.Road, span.Road ? RailType.Rail : Map.RailTypeAt(span.A)));
            if (!result.Ok) return result;
            span.Bridge = kind;
            foreach (var tile in span.Between()) Map.Redraw(tile);
            Map.Redraw(span.A);
            Map.Redraw(span.B);
            return result;
        }

        public bool CanBuild(BridgeType type) => Settings.allVehicles || Calendar.Date.Year >= type.Year;

        /// <summary>
        /// The price of a bridge covering so many tiles, ends included: the road or track on it,
        /// and the structure, whose tiles cost more the longer the bridge is, as in OpenTTD.
        /// </summary>
        public int BridgePrice(BridgeType type, int tiles, bool road, RailType railType = RailType.Rail)
        {
            // The first two tiles count 1 each, the next one 1, the next two 2 each, three 3 each, and so on.
            long weight = Math.Min(tiles, 2);
            for (int i = 2, step = 1, left = 1; i < tiles; i++)
            {
                weight += step;
                if (--left > 0) continue;
                step++;
                left = step;
            }
            long structure = weight * Settings.bridgeBasePrice * type.PriceFactor >> 8;
            return (int)structure + tiles * (road ? Settings.roadCost : RailCost(railType));
        }

        /// <summary>
        /// Bores a tunnel for road, or else rail, into the slope on a tile. It comes out on the
        /// first slope facing the other way at the same height.
        /// </summary>
        public CommandResult BuildTunnel(TileCoord from, bool road, RailType railType = RailType.Rail)
        {
            if (!road && !Available(railType)) return NotYet();
            var allowed = CheckTunnel(from, road, out var span);
            if (!allowed.Ok) return allowed;
            return Build(span, TunnelPrice(span.Length + 1, road, railType), railType);
        }

        /// <summary>
        /// The price of a tunnel covering so many tiles, ends included: the road or track in it,
        /// both mouths, and the boring. Each tile bored adds a share of what was bored before it,
        /// as in OpenTTD; the share halves at 25 tiles, 50, 100 and so on, so that it stays payable.
        /// </summary>
        public int TunnelPrice(int tiles, bool road, RailType railType = RailType.Rail)
        {
            long bored = 0;
            for (int i = 1, shift = 3, halveAt = 25; i <= tiles - 2 && bored < int.MaxValue; i++)
            {
                if (i == halveAt)
                {
                    shift++;
                    halveAt *= 2;
                }
                bored += Settings.tunnelCostPerTile;
                bored += bored >> shift;
            }
            long total = bored + 2L * Settings.tunnelCostPerTile + (long)tiles * (road ? Settings.roadCost : RailCost(railType));
            return (int)Math.Min(int.MaxValue / 4, total);
        }

        /// <summary>Whether a tunnel may be bored from there, and if so where it would come out.</summary>
        private CommandResult CheckTunnel(TileCoord from, bool road, out Span span)
        {
            span = null;
            if (!Map.Contains(from)) return CommandResult.Fail("That is outside the map.");
            if (!ClearForEnd(from)) return CommandResult.Fail("A tunnel starts on open ground.");
            var sides = new List<Side>();
            foreach (var side in Track.Sides)
            {
                if (Rise(from, side) == 1) sides.Add(side);
            }
            if (sides.Count != 1) return CommandResult.Fail("A tunnel starts on a slope going up into a hill.");

            var inward = sides[0];
            int floor = Map.TileHeight(from);
            var between = new List<TileCoord>();
            var tile = Track.Next(from, inward);
            while (true)
            {
                if (!Map.Contains(tile)) return CommandResult.Fail("The tunnel would come out nowhere.");
                if (between.Count > 0 && Map.TileHeight(tile) == floor && Rise(tile, Track.Opposite(inward)) == 1) break;
                if (Highest(tile) <= floor) return CommandResult.Fail("The hill runs out before the tunnel can.");
                if (Map.SpanAt(tile) != null && Map.TileHeight(tile) == floor) return CommandResult.Fail("Another bridge or tunnel is in the way.");
                between.Add(tile);
                if (between.Count >= Settings.maxTunnelLength) return CommandResult.Fail($"A tunnel can be {Settings.maxTunnelLength} tiles long at most.");
                tile = Track.Next(tile, inward);
            }
            if (!ClearForEnd(tile)) return CommandResult.Fail("The far end of the tunnel is not clear.");

            span = new Span(from, tile, true, road, floor);
            foreach (var t in between)
            {
                if (Overlaps(t, span.Layer)) return CommandResult.Fail("Another bridge or tunnel is at that height.");
            }
            return CommandResult.Success;
        }

        private CommandResult Build(Span span, int cost, RailType railType)
        {
            var result = Pay(cost);
            if (!result.Ok) return result;
            Map.AddSpan(span);
            foreach (var end in new[] { span.A, span.B })
            {
                if (Map[end] == TileType.Trees) TreesCleared(end);
                if (span.Road) Map.SetRoadOwner(end, acting.Id);
                else Map.SetOwner(end, acting.Id);
                Map[end] = span.Road ? TileType.Road : TileType.Rail;
                if (!span.Road)
                {
                    Map.SetTrack(end, span.Piece);
                    Map.SetRailType(end, railType);
                }
            }
            return result;
        }

        /// <summary>Takes down a bridge or fills in a tunnel.</summary>
        private CommandResult RemoveSpan(Span span)
        {
            foreach (var end in new[] { span.A, span.B })
            {
                if (buses.Exists(b => b.Uses(end)) || trucks.Exists(t => t.Uses(end))) return CommandResult.Fail("A vehicle uses it.");
                if (trains.Exists(t => t.Uses(end))) return CommandResult.Fail("A train uses it.");
                if (trams.Exists(t => t.Uses(end))) return CommandResult.Fail("A tram uses it.");
                if (span.Road && BendsIntoCrossing(end, removed: end)) return CommandResult.Fail("That would bend the road into a level crossing.");
            }
            if (trains.Exists(t => t.Path.Exists(leg => leg.Span == span))) return CommandResult.Fail("A train uses it.");
            var allowed = MayChange(span.Road ? Map.RoadOwnerAt(span.A) : Map.OwnerAt(span.A));
            if (!allowed.Ok) return allowed;
            if (Map.HasTram(span.A))
            {
                allowed = MayChange(Map.TramOwnerAt(span.A));
                if (!allowed.Ok) return allowed;
            }

            var result = Pay(Settings.removeRoadCost * (span.Length + 1));
            if (!result.Ok) return result;
            signalledSpans.RemoveAll(end => Map.SpanAt(end) == span);
            semaphoreSpans.RemoveAll(end => Map.SpanAt(end) == span);
            if (Map.HasTram(span.A)) ClearTramFromSpan(span);
            Map.RemoveSpan(span);
            foreach (var end in new[] { span.A, span.B })
            {
                Map.SetTrack(end, TrackPieces.None);
                Map.SetRailType(end, RailType.Rail);
                Map.SetOwner(end, Nobody);
                Map.SetRoadOwner(end, Nobody);
                Map.SetFoundation(end, false);
                Map[end] = TileType.Grass;
            }
            return result;
        }

        private bool ClearForEnd(TileCoord tile) =>
            OpenForCompany(tile) && Map.LayersAt(tile).Count == 0;

        /// <summary>Only low things can stand under a bridge.</summary>
        private bool FitsUnderBridge(TileCoord tile)
        {
            var type = Map[tile];
            bool low = type == TileType.Grass || type == TileType.Water || type == TileType.Trees
                || type == TileType.Road || type == TileType.Rail || type == TileType.OwnedLand || type == TileType.Tramway;
            return low && StopAt(tile) == null && TruckStopAt(tile) == null && GroundStationAt(tile) == null;
        }

        /// <summary>How far above the ground a bridge has to be to pass over a station.</summary>
        private const int StationClearance = 2;

        /// <summary>Whether a stop or platform stands there and a bridge at this height clears it.</summary>
        private bool StationFitsUnder(TileCoord tile, int deck) =>
            (StopAt(tile) != null || TruckStopAt(tile) != null || GroundStationAt(tile) != null)
            && deck - Highest(tile) >= StationClearance;

        private bool ClearsBridges(TileCoord tile) => Map.RoomUnderBridges(tile, Highest(tile), StationClearance);

        private bool Overlaps(TileCoord tile, TileLayer layer)
        {
            foreach (var other in Map.LayersAt(tile))
            {
                if (other.Overlaps(layer)) return true;
            }
            return false;
        }

        private int Highest(TileCoord tile) => Math.Max(
            Math.Max(Map.CornerHeight(tile.X, tile.Y), Map.CornerHeight(tile.X + 1, tile.Y)),
            Math.Max(Map.CornerHeight(tile.X, tile.Y + 1), Map.CornerHeight(tile.X + 1, tile.Y + 1)));

        /// <summary>
        /// How far the ground climbs across a tile towards one side: 1, 0 or -1. Any other shape
        /// gives a number that is none of those.
        /// </summary>
        private int Rise(TileCoord tile, Side side)
        {
            const int awkward = 100;
            var slope = Map.SlopeAt(tile);
            if (slope == Slope.Flat) return 0;
            if (slope == Slope.Other) return awkward;
            bool alongX = side == Side.East || side == Side.West;
            if (alongX != (slope == Slope.AlongX)) return awkward;
            int rise = alongX
                ? Map.CornerHeight(tile.X + 1, tile.Y) - Map.CornerHeight(tile.X, tile.Y)
                : Map.CornerHeight(tile.X, tile.Y + 1) - Map.CornerHeight(tile.X, tile.Y);
            return side == Side.East || side == Side.North ? rise : -rise;
        }
    }
}
