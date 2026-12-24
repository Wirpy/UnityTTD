using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Aqueducts: bridges that carry water. As in OpenTTD, both ends go on a slope falling away
    /// under the aqueduct, and ships sail on and off them at the height of the ground behind.
    /// </summary>
    public partial class Simulation
    {
        public CommandResult BuildAqueduct(TileCoord from, TileCoord to)
        {
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");
            if (from.X != to.X && from.Y != to.Y) return CommandResult.Fail("An aqueduct has to run straight.");
            int length = from.ManhattanDistance(to);
            if (length < 2) return CommandResult.Fail("Drag from one end of the aqueduct to the other.");
            if (length > Settings.maxBridgeLength) return CommandResult.Fail($"An aqueduct can be {Settings.maxBridgeLength} tiles long at most.");

            var forward = Track.Toward(from, to);
            foreach (var (end, inward) in new[] { (from, forward), (to, Track.Opposite(forward)) })
            {
                if (!ClearForEnd(end)) return CommandResult.Fail("Both ends of an aqueduct need open ground.");
                if (Rise(end, inward) != -1) return CommandResult.Fail("An aqueduct starts on a slope going down under it.");
            }
            int deck = Map.TileHeight(from) + 1;
            if (Map.TileHeight(to) + 1 != deck) return CommandResult.Fail("Both ends of an aqueduct have to be at the same height.");

            var span = new Span(from, to, false, false, deck, water: true);
            foreach (var tile in span.Between())
            {
                if (Map.SpanAt(tile) != null || !FitsUnderBridge(tile)) return CommandResult.Fail("Something there is too tall to bridge.");
                if (Highest(tile) >= deck) return CommandResult.Fail("The ground is too high for the aqueduct.");
                if (Overlaps(tile, span.Layer)) return CommandResult.Fail("Another bridge or tunnel is at that height.");
            }
            var result = Pay(Settings.aqueductTileCost * (length + 1));
            if (!result.Ok) return result;
            Map.AddSpan(span);
            foreach (var end in new[] { from, to })
            {
                if (Map[end] == TileType.Trees) TreesCleared(end);
                Map[end] = TileType.Aqueduct;
                Map.SetOwner(end, acting.Id);
            }
            return result;
        }

        private CommandResult RemoveAqueduct(Span span)
        {
            var allowed = MayChange(Map.OwnerAt(span.A));
            if (!allowed.Ok) return allowed;
            if (ships.Exists(s => s.Uses(span.A) || s.Uses(span.B))) return CommandResult.Fail("A ship is in the way.");
            var result = Pay(Settings.removeAqueductTileCost * (span.Length + 1));
            if (!result.Ok) return result;
            Map.RemoveSpan(span);
            foreach (var end in new[] { span.A, span.B })
            {
                Map.SetOwner(end, Nobody);
                Map[end] = TileType.Grass;
            }
            return result;
        }

        /// <summary>
        /// Whether a ship can pass between an aqueduct end and another tile: the other end, or
        /// water at its level straight behind it.
        /// </summary>
        private bool AqueductLink(TileCoord a, TileCoord b)
        {
            if (Map[a] != TileType.Aqueduct) (a, b) = (b, a);
            var span = Map.SpanAt(a);
            if (span == null) return false;
            if (span.Other(a).Equals(b)) return true;
            return Track.Next(a, Track.Opposite(span.Inward(a))).Equals(b) && Map[b] != TileType.Aqueduct
                && Map[b] != TileType.Lock && Map.TileHeight(b) == span.Level;
        }
    }
}
