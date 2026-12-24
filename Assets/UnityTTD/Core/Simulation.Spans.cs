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
        public CommandResult BuildBridge(TileCoord from, TileCoord to, bool road, RailType railType = RailType.Rail)
        {
            if (!road && !Available(railType)) return NotYet();
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");
            if (from.X != to.X && from.Y != to.Y) return CommandResult.Fail("A bridge has to run straight.");
            int length = from.ManhattanDistance(to);
            if (length < 2) return CommandResult.Fail("Drag from one end of the bridge to the other.");
            if (length > Settings.maxBridgeLength) return CommandResult.Fail($"A bridge can be {Settings.maxBridgeLength} tiles long at most.");

            var forward = Track.Toward(from, to);
            foreach (var (end, inward) in new[] { (from, forward), (to, Track.Opposite(forward)) })
            {
                if (!ClearForEnd(end)) return CommandResult.Fail("Both ends of a bridge need open ground.");
                int rise = Rise(end, inward);
                if (rise != 0 && rise != -1) return CommandResult.Fail("A bridge starts on flat ground or on a slope going down under it.");
            }
            int deck = Map.TileHeight(from) + 1;
            if (Map.TileHeight(to) + 1 != deck) return CommandResult.Fail("Both ends of a bridge have to be at the same height.");

            var span = new Span(from, to, false, road, deck);
            foreach (var tile in span.Between())
            {
                if (Map.SpanAt(tile) != null || !FitsUnderBridge(tile)) return CommandResult.Fail("Something there is too tall to bridge.");
                if (Highest(tile) >= deck) return CommandResult.Fail("The ground is too high for the bridge.");
                if (Overlaps(tile, span.Layer)) return CommandResult.Fail("Another bridge or tunnel is at that height.");
            }
            return Build(span, Settings.bridgeCostPerTile, railType);
        }

        /// <summary>
        /// Bores a tunnel for road, or else rail, into the slope on a tile. It comes out on the
        /// first slope facing the other way at the same height.
        /// </summary>
        public CommandResult BuildTunnel(TileCoord from, bool road, RailType railType = RailType.Rail)
        {
            if (!road && !Available(railType)) return NotYet();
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

            var span = new Span(from, tile, true, road, floor);
            foreach (var t in between)
            {
                if (Overlaps(t, span.Layer)) return CommandResult.Fail("Another bridge or tunnel is at that height.");
            }
            return Build(span, Settings.tunnelCostPerTile, railType);
        }

        private CommandResult Build(Span span, int costPerTile, RailType railType)
        {
            var result = Pay(costPerTile * (span.Length + 1));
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
                if (span.Road && BendsIntoCrossing(end, removed: end)) return CommandResult.Fail("That would bend the road into a level crossing.");
            }
            if (trains.Exists(t => t.Path.Exists(leg => leg.Span == span))) return CommandResult.Fail("A train uses it.");
            var allowed = MayChange(span.Road ? Map.RoadOwnerAt(span.A) : Map.OwnerAt(span.A));
            if (!allowed.Ok) return allowed;

            var result = Pay(Settings.removeRoadCost * (span.Length + 1));
            if (!result.Ok) return result;
            signalledSpans.RemoveAll(end => Map.SpanAt(end) == span);
            Map.RemoveSpan(span);
            foreach (var end in new[] { span.A, span.B })
            {
                Map.SetTrack(end, TrackPieces.None);
                Map.SetRailType(end, RailType.Rail);
                Map.SetOwner(end, Nobody);
                Map.SetRoadOwner(end, Nobody);
                Map[end] = TileType.Grass;
            }
            return result;
        }

        private bool ClearForEnd(TileCoord tile) =>
            (Map[tile] == TileType.Grass || Map[tile] == TileType.Trees) && Map.LayersAt(tile).Count == 0;

        /// <summary>Only low things can stand under a bridge.</summary>
        private bool FitsUnderBridge(TileCoord tile)
        {
            var type = Map[tile];
            bool low = type == TileType.Grass || type == TileType.Water || type == TileType.Trees
                || type == TileType.Road || type == TileType.Rail;
            return low && StopAt(tile) == null && TruckStopAt(tile) == null && RailStationAt(tile) == null;
        }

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
