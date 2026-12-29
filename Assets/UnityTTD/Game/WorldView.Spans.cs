using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Bridges and tunnels.</summary>
    public partial class WorldView
    {
        private static readonly Color Stone = new Color(0.55f, 0.53f, 0.5f);
        private static readonly Color Tarmac = new Color(0.3f, 0.3f, 0.32f);
        private static readonly Color Steel = new Color(0.72f, 0.72f, 0.76f);
        private static readonly Color Dark = new Color(0.08f, 0.07f, 0.07f);
        private static readonly Color Concrete = new Color(0.62f, 0.62f, 0.6f);
        private static readonly Color Magnet = new Color(0.2f, 0.5f, 0.95f);
        private static readonly Color Mast = new Color(0.22f, 0.24f, 0.26f);

        /// <summary>Posts along a bridge with signals, and at the mouth of a tunnel with them.</summary>
        private void DrawSpanSignal(TileCoord tile)
        {
            foreach (var span in simulation.Map.Spans)
            {
                if (!simulation.IsSignalled(span, out var entrance)) continue;
                bool here = tile.Equals(entrance);
                if (!here && !span.Tunnel)
                {
                    foreach (var between in span.Between()) here |= between.Equals(tile);
                    here &= entrance.ManhattanDistance(tile) % simulation.Settings.spanSignalSpacing == 0;
                }
                if (!here) continue;
                var at = Centre(tile) + Vector3.up * (tile.Equals(entrance) ? RoadHeight(tile) : span.Level * LevelHeight);
                var facing = Track.Toward(entrance, span.Other(entrance));
                if (!DrawSpanSignalModel(tile, span, at, facing)) DrawSignal(at, new Signal(facing, true));
            }
        }

        /// <summary>How high a road vehicle stands at the middle of a tile.</summary>
        private float RoadHeight(TileCoord tile)
        {
            var span = simulation.Map.SpanAt(tile);
            if (span == null) return GroundHeight(Centre(tile));
            if (span.Tunnel) return span.Level * LevelHeight;
            // Half way up a ramp on flat ground, or level with the deck at the top of a slope.
            float level = simulation.Map.IsFlat(tile) ? span.Level - 0.5f : span.Level;
            return level * LevelHeight;
        }

        /// <summary>Where a train is as it crosses one side of a tile on its route.</summary>
        private Vector3 RailPoint(RailLeg leg, Side side)
        {
            var point = Centre(leg.Tile) + Edge(side);
            var span = leg.Span;
            if (span == null)
            {
                var end = simulation.Map.SpanAt(leg.Tile);
                if (end != null && end.Inward(leg.Tile) == side) span = end;
            }
            if (span == null) return OnGround(point);
            return point + Vector3.up * (span.Level * LevelHeight);
        }

        /// <summary>A road vehicle between the two ends of a bridge or tunnel.</summary>
        private Vector3 AlongSpan(Span span, TileCoord from, TileCoord to, float fraction)
        {
            var point = Vector3.Lerp(Centre(from), Centre(to), fraction);
            float done = fraction * span.Length, deck = span.Level * LevelHeight;
            point.y = done < 0.5f ? Mathf.Lerp(RoadHeight(from), deck, done * 2f)
                : done > span.Length - 0.5f ? Mathf.Lerp(deck, RoadHeight(to), (done - span.Length + 0.5f) * 2f)
                : deck;
            return point;
        }

        /// <summary>A ramp up to a bridge, or the mouth of a tunnel.</summary>
        private void DrawSpanEnd(TileCoord tile, Span span)
        {
            var at = Centre(tile);
            var inward = Edge(span.Inward(tile));
            var across = new Vector3(inward.z, 0f, inward.x);
            float deck = span.Level * LevelHeight;

            if (simulation.Map.HasTram(tile))
            {
                var from = at - inward;
                from.y = span.Tunnel ? deck : GroundHeight(from);
                TramRails(from, at + inward + Vector3.up * deck);
            }
            if (span.Water && HasModel(AqueductEnd))
            {
                Put(AqueductEnd, at + Vector3.up * deck, inward);
                return;
            }
            if (span.Water)
            {
                Trough(at - inward + Vector3.up * deck, at + inward + Vector3.up * deck);
                float foot = GroundHeight(at);
                if (deck - foot > 0.05f) Shape(PrimitiveType.Cube, new Vector3(at.x, (foot + deck) / 2f - 0.05f, at.z), new Vector3(0.6f, deck - foot, 0.6f), Stone);
                return;
            }
            if (DrawSpanEndModel(tile, span, inward)) return;

            if (span.Tunnel)
            {
                var floor = at + Vector3.up * deck;
                Deck(floor - inward, floor + inward, span);
                var mouth = floor + inward;
                Bar(mouth + Vector3.up * 0.25f, inward, new Vector3(0.7f, 0.5f, 0.06f), Dark);
                foreach (float side in new[] { -0.8f, 0.8f })
                {
                    Bar(mouth + across * side + Vector3.up * 0.3f, inward, new Vector3(0.14f, 0.6f, 0.16f), Stone);
                }
                Bar(mouth + Vector3.up * 0.58f, inward, new Vector3(0.95f, 0.16f, 0.18f), Stone);
                return;
            }

            var low = at - inward;
            low.y = GroundHeight(low);
            var high = at + inward;
            high.y = deck;
            Deck(low, high, span);
        }

        /// <summary>The stretch of any bridge that passes over this tile.</summary>
        private void DrawSpansOver(TileCoord tile)
        {
            foreach (var span in simulation.Map.Spans)
            {
                if (span.Tunnel) continue;
                foreach (var between in span.Between())
                {
                    if (!between.Equals(tile)) continue;
                    var at = Centre(tile) + Vector3.up * (span.Level * LevelHeight);
                    var along = Edge(span.Inward(span.A));
                    if (simulation.Map.HasTram(span.A)) TramRails(at - along, at + along);
                    if (span.Water)
                    {
                        if (DrawAqueductModel(at, along)) break;
                        Trough(at - along, at + along);
                        var pillar = Centre(tile) + new Vector3(along.z, 0f, along.x) * 0.8f;
                        float from = GroundHeight(pillar), tall = span.Level * LevelHeight - from;
                        Shape(PrimitiveType.Cube, pillar + Vector3.up * (from + tall / 2f), new Vector3(0.14f, tall, 0.14f), Stone);
                        break;
                    }
                    if (DrawBridgeModel(tile, span, at)) break;
                    Deck(at - along, at + along, span);
                    // A pillar at one side, so that it does not block what is underneath.
                    var foot = Centre(tile) + new Vector3(along.z, 0f, along.x) * 0.8f;
                    float ground = GroundHeight(foot), height = span.Level * LevelHeight - ground;
                    Shape(PrimitiveType.Cube, foot + Vector3.up * (ground + height / 2f), new Vector3(0.1f, height, 0.1f), Stone);
                    break;
                }
            }
        }

        /// <summary>A stretch of an aqueduct: water between stone walls.</summary>
        private void Trough(Vector3 start, Vector3 end)
        {
            var along = end - start;
            var middle = Vector3.Lerp(start, end, 0.5f);
            var across = Vector3.Cross(Vector3.up, along.normalized);
            Bar(middle + Vector3.down * 0.08f, along, new Vector3(0.82f, 0.08f, along.magnitude), Stone);
            Bar(middle + Vector3.down * 0.03f, along, new Vector3(0.66f, 0.02f, along.magnitude), new Color(0.2f, 0.45f, 0.75f));
            foreach (float side in new[] { -0.38f, 0.38f })
                Bar(middle + across * side, along, new Vector3(0.1f, 0.12f, along.magnitude), Stone);
        }

        private void Deck(Vector3 start, Vector3 end, Span span) =>
            Deck(start, end, span.Road, span.Road ? RailType.Rail : simulation.Map.RailTypeAt(span.A));

        /// <summary>A slab carrying road or rails from one point to another.</summary>
        private void Deck(Vector3 start, Vector3 end, bool road, RailType kind)
        {
            var along = end - start;
            var middle = Vector3.Lerp(start, end, 0.5f);
            var across = Vector3.Cross(Vector3.up, along.normalized);
            Bar(middle + Vector3.down * 0.04f, along, new Vector3(0.75f, 0.08f, along.magnitude), Stone);
            if (road)
            {
                Bar(middle + Vector3.up * 0.01f, along, new Vector3(0.6f, 0.02f, along.magnitude), Tarmac);
                return;
            }
            if (kind == RailType.Monorail)
            {
                Bar(middle + Vector3.up * 0.035f, along, new Vector3(0.12f, 0.08f, along.magnitude), Concrete);
                return;
            }
            foreach (float offset in new[] { -RailOffset, RailOffset })
            {
                Bar(middle + across * offset + Vector3.up * 0.035f, along, new Vector3(0.025f, 0.04f, along.magnitude), kind == RailType.Maglev ? Magnet : Steel);
            }
            if (kind != RailType.Electric) return;
            int wired = parent.childCount;
            Bar(middle + Vector3.up * WireHeight, along, new Vector3(0.012f, 0.012f, along.magnitude), Mast);
            Mark(parent, wired, SeeKind.Wires);
        }
    }
}
