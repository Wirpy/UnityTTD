using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Signals. Path signals reserve a way tile by tile. The block family looks at the whole block,
    /// all the track joined on behind the signal as far as the next signals, and presignals also
    /// look at the signals leading out of it. Bridges and tunnels can be given signals along them,
    /// which OpenTTD itself cannot do.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>The entrance end of each bridge or tunnel with signals along it.</summary>
        private readonly List<TileCoord> signalledSpans = new List<TileCoord>();

        public IReadOnlyList<TileCoord> SignalledSpans => signalledSpans;

        /// <summary>The entrances, among those above, whose signals are semaphores.</summary>
        private readonly List<TileCoord> semaphoreSpans = new List<TileCoord>();

        public bool IsSemaphoreSpan(TileCoord entrance) => semaphoreSpans.Contains(entrance);

        /// <summary>Whether a signal put up now would be a semaphore.</summary>
        public bool BuildsSemaphores => Calendar.Date.Year < Settings.semaphoreBuildBefore;

        public bool IsSignalled(Span span, out TileCoord entrance)
        {
            foreach (var end in signalledSpans)
            {
                if (Map.SpanAt(end) != span) continue;
                entrance = end;
                return true;
            }
            entrance = default;
            return false;
        }

        private bool SpanSignalBefore(RailLeg leg) =>
            IsSignalled(leg.Span, out var entrance) && entrance.ManhattanDistance(leg.Tile) % Settings.spanSignalSpacing == 0;

        /// <summary>
        /// Puts a signal on plain track, or changes the one there: to another type if a different
        /// one is asked for, else one-way in either direction, then two-way in either direction.
        /// On the end of a bridge or tunnel it signals the whole length, entered from that end.
        /// </summary>
        public CommandResult BuildSignal(TileCoord tile, SignalType type = SignalType.Path)
        {
            if (!Enum.IsDefined(typeof(SignalType), type)) return CommandResult.Fail("There is no such signal.");
            var span = Map.Contains(tile) ? Map.SpanAt(tile) : null;
            if (span != null && !span.Road && !span.Water) return SignalSpan(span, tile);
            if (!Map.Contains(tile) || !CanTakeSignal(tile))
            {
                return CommandResult.Fail("A signal goes on a plain piece of track.");
            }
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            if (trains.Exists(t => t.Uses(tile))) return CommandResult.Fail("A train uses that track.");

            Track.Ends(Map.TrackAt(tile), out var a, out var b);
            if (!signals.TryGetValue(tile, out var old))
            {
                var result = Pay(Settings.signalCost);
                if (result.Ok) signals[tile] = new Signal(a, true, type, BuildsSemaphores);
                return result;
            }
            if (old.Type != type) signals[tile] = new Signal(old.Facing, old.OneWay, type, old.Semaphore);
            else signals[tile] = old.Facing == a ? new Signal(b, old.OneWay, type, old.Semaphore) : new Signal(a, !old.OneWay, type, old.Semaphore);
            return CommandResult.Success;
        }

        private CommandResult SignalSpan(Span span, TileCoord entrance)
        {
            var allowed = MayChange(Map.OwnerAt(entrance));
            if (!allowed.Ok) return allowed;
            if (trains.Exists(t => t.Path.Exists(leg => leg.Span == span))) return CommandResult.Fail("A train uses it.");
            if (IsSignalled(span, out var old))
            {
                if (old.Equals(entrance)) return CommandResult.Fail("It already has signals this way.");
                signalledSpans[signalledSpans.IndexOf(old)] = entrance;
                if (semaphoreSpans.Remove(old)) semaphoreSpans.Add(entrance);
                return CommandResult.Success;
            }
            var result = Pay(Settings.signalCost * (1 + span.Length / Settings.spanSignalSpacing));
            if (result.Ok)
            {
                signalledSpans.Add(entrance);
                if (BuildsSemaphores) semaphoreSpans.Add(entrance);
            }
            return result;
        }

        private CommandResult RemoveSignal(TileCoord tile)
        {
            var result = Pay(Settings.removeSignalCost);
            if (result.Ok) signals.Remove(tile);
            return result;
        }

        private CommandResult RemoveSpanSignals(Span span, TileCoord entrance)
        {
            if (trains.Exists(t => t.Path.Exists(leg => leg.Span == span))) return CommandResult.Fail("A train uses it.");
            var result = Pay(Settings.removeSignalCost);
            if (result.Ok)
            {
                signalledSpans.Remove(entrance);
                semaphoreSpans.Remove(entrance);
            }
            return result;
        }

        /// <summary>
        /// Whether the block signal on a tile would let a train leaving by this side past now.
        /// For drawing its lamps; false where there is no block signal.
        /// </summary>
        public bool BlockSignalGreen(TileCoord tile, Side leaving) =>
            signals.TryGetValue(tile, out var signal) && signal.IsBlock
            && IsGreen(tile, leaving, signal.Type, null, new HashSet<(TileCoord, Side)>());

        /// <summary>Whether a train is on its way over or through a bridge or tunnel.</summary>
        public bool SpanTaken(Span span) => trains.Exists(t => t.Path.Exists(leg => leg.Span == span));

        /// <summary>Whether a block signal lets this train past.</summary>
        private bool IsGreen(RailLeg leg, Signal signal, Train train) =>
            IsGreen(leg.Tile, leg.Out, signal.Type, train, new HashSet<(TileCoord, Side)>());

        private bool IsGreen(TileCoord tile, Side leaving, SignalType type, Train train, HashSet<(TileCoord, Side)> seen)
        {
            // A ring of combo signals with no way out counts as red.
            if (!seen.Add((tile, leaving))) return false;
            var exits = new List<(TileCoord tile, Side leaving, SignalType type)>();
            var block = Block(tile, leaving, exits);
            foreach (var other in trains)
            {
                if (other == train || other.State == TrainState.InDepot) continue;
                foreach (var held in other.Path)
                {
                    if (block.Contains((held.Tile, held.Span, held.Free))) return false;
                }
            }
            if (type != SignalType.Entry && type != SignalType.Combo) return true;
            if (exits.Count == 0) return true;
            foreach (var exit in exits)
            {
                if (IsGreen(exit.tile, exit.leaving, exit.type, train, seen)) return true;
            }
            return false;
        }

        /// <summary>
        /// The tiles of the block that a signal guards, and the exit and combo signals that lead
        /// out of it. Signals are where blocks meet.
        /// </summary>
        private HashSet<(TileCoord, Span, FreeTrack)> Block(TileCoord start, Side leaving, List<(TileCoord, Side, SignalType)> exits)
        {
            var block = new HashSet<(TileCoord, Span, FreeTrack)> { (start, null, null) };
            var open = new Stack<(TileCoord tile, Side side, FreeTrack free)>();
            open.Push((start, leaving, null));
            var crossed = new HashSet<(TileCoord, Side, FreeTrack)>();

            while (open.Count > 0)
            {
                var (tile, side, free) = open.Pop();
                if (!crossed.Add((tile, side, free))) continue;

                // On along raised and sunken track, from either sort of track.
                if (Map.HasFreeTrack)
                {
                    var ahead = Track.Next(tile, side);
                    var into = Track.Opposite(side);
                    int twice = free != null ? 2 * free.HeightAt(side) : EdgeHeight2(tile, side);
                    foreach (var reached in Map.FreeTrackAt(ahead))
                    {
                        if (!reached.Has(into) || 2 * reached.HeightAt(into) != twice || reached.Owner != (free?.Owner ?? Map.OwnerAt(tile))) continue;
                        // With it go the pieces that cross or join it at that level.
                        foreach (var piece in Map.FreeTrackAt(ahead))
                        {
                            if (!piece.Layer.Overlaps(reached.Layer)) continue;
                            block.Add((ahead, null, piece));
                            open.Push((ahead, piece.A, piece));
                            open.Push((ahead, piece.B, piece));
                        }
                    }
                    // Ground track carries on only from a piece that comes down to it.
                    if (free != null && (!Map.Contains(ahead) || EdgeHeight2(ahead, into) != twice)) continue;
                }

                var span = free == null ? Map.SpanAt(tile) : null;
                if (span != null && !span.Road && !span.Water && span.Inward(tile) == side)
                {
                    // Signals along a span are where this block ends.
                    if (IsSignalled(span, out _)) continue;
                    foreach (var between in span.Between()) block.Add((between, span, null));
                    var far = span.Other(tile);
                    block.Add((far, null, null));
                    open.Push((far, span.Inward(tile) == Track.Toward(tile, far) ? Track.Opposite(span.Inward(far)) : side, null));
                    continue;
                }

                var next = Track.Next(tile, side);
                if (!Map.Contains(next)) continue;
                var entry = Track.Opposite(side);
                if (depots.TryGetValue(next, out var door))
                {
                    if (door == entry) block.Add((next, null, null));
                    continue;
                }
                // Another company's track is not joined on.
                if (Map.OwnerAt(next) != (free?.Owner ?? Map.OwnerAt(tile))) continue;
                var pieces = Map.TrackAt(next);
                if (!Track.Touches(pieces, entry)) continue;
                if (Map.SpanAt(next)?.Inward(next) == entry) continue;

                if (signals.TryGetValue(next, out var signal) && !next.Equals(start))
                {
                    Track.Ends(pieces, out var a, out var b);
                    var other = a == entry ? b : a;
                    bool isExit = signal.Type == SignalType.Exit || signal.Type == SignalType.Combo;
                    if (isExit && signal.Applies(other)) exits.Add((next, other, signal.Type));
                    // Facing on the way we are going, the tile belongs to the next block.
                    if (signal.Facing != other) block.Add((next, null, null));
                    continue;
                }

                block.Add((next, null, null));
                foreach (var exit in Track.Sides)
                {
                    if (exit != entry && (pieces & Track.Joining(entry, exit)) != 0) open.Push((next, exit, null));
                }
                // Other pieces on the tile that meet these, such as the other arm of a junction.
                foreach (var from in Track.Sides)
                {
                    if (from == entry || !Track.Touches(pieces, from)) continue;
                    bool meets = false;
                    foreach (var to in Track.Sides)
                    {
                        if (to != entry && to != from && (pieces & Track.Joining(from, to)) != 0 && (pieces & Track.Joining(entry, to)) != 0) meets = true;
                    }
                    if (meets) open.Push((next, from, null));
                }
            }
            return block;
        }
    }
}
