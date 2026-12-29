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
        public CommandResult BuildSignal(TileCoord tile, SignalType type = SignalType.Path, Side? toward = null, SignalLook look = SignalLook.ByYear)
        {
            if (!Enum.IsDefined(typeof(SignalType), type)) return CommandResult.Fail("There is no such signal.");
            var span = Map.Contains(tile) ? Map.SpanAt(tile) : null;
            if (span != null && !span.Road && !span.Water) return SignalSpan(span, tile);
            // Raised track is what shows from above, so a signal goes on it before the ground.
            var top = Map.Contains(tile) ? TopFreeTrack(tile) : null;
            if (top != null && (Map.IsRaised(top) || !CanTakeSignal(tile))) return SignalFree(top, type, look);
            if (!Map.Contains(tile) || !CanTakeSignal(tile))
            {
                return CommandResult.Fail("A signal goes on a plain piece of track.");
            }
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            if (trains.Exists(t => t.Uses(tile))) return CommandResult.Fail("A train uses that track.");

            var piece = SignalPiece(tile, toward);
            Track.Ends(piece, out var a, out var b);
            if (!SignalFor(tile, a, out var old))
            {
                var result = Pay(Settings.signalCost);
                if (result.Ok) PutSignal(tile, new Signal(a, true, type, IsSemaphore(look)));
                return result;
            }
            var turned = Turned(old, type, a, b);
            // Asking for the other look only changes the look.
            if (look != SignalLook.ByYear && old.Semaphore != IsSemaphore(look) && old.Type == type)
            {
                turned = new Signal(old.Facing, old.OneWay, type, IsSemaphore(look));
            }
            PutSignal(tile, turned);
            return CommandResult.Success;
        }

        private bool IsSemaphore(SignalLook look) => look == SignalLook.ByYear ? BuildsSemaphores : look == SignalLook.Semaphore;

        /// <summary>The signals of the second of two parallel diagonal tracks on a tile that has two.</summary>
        private readonly SortedDictionary<TileCoord, Signal> secondSignals = new SortedDictionary<TileCoord, Signal>(TileOrder.ByRow);

        public IReadOnlyDictionary<TileCoord, Signal> SecondSignals => secondSignals;

        private static bool Parallel(TrackPieces pieces) =>
            pieces == (TrackPieces.NorthEast | TrackPieces.SouthWest) || pieces == (TrackPieces.NorthWest | TrackPieces.SouthEast);

        /// <summary>
        /// The piece a signal is meant for: the only one, or of two parallel ones the one that goes
        /// to this side, or else the first without a signal.
        /// </summary>
        private TrackPieces SignalPiece(TileCoord tile, Side? toward)
        {
            var pieces = Map.TrackAt(tile);
            if (!Parallel(pieces)) return pieces;
            var first = (TrackPieces)((int)pieces & -(int)pieces);
            var second = pieces & ~first;
            if (toward.HasValue) return Track.Touches(first, toward.Value) ? first : second;
            Track.Ends(first, out var a, out _);
            return !SignalFor(tile, a, out _) ? first : second;
        }

        /// <summary>The signal on the track of a tile that goes to this side.</summary>
        private bool SignalFor(TileCoord tile, Side side, out Signal signal)
        {
            if (!signals.TryGetValue(tile, out signal)) return false;
            var pieces = Map.TrackAt(tile);
            if (!Parallel(pieces) || SamePiece(pieces, signal.Facing, side)) return true;
            return secondSignals.TryGetValue(tile, out signal) && SamePiece(pieces, signal.Facing, side);
        }

        private static bool SamePiece(TrackPieces pieces, Side a, Side b)
        {
            var first = (TrackPieces)((int)pieces & -(int)pieces);
            return Track.Touches(first, a) == Track.Touches(first, b);
        }

        private void PutSignal(TileCoord tile, Signal signal)
        {
            var pieces = Map.TrackAt(tile);
            if (!signals.TryGetValue(tile, out var there) || !Parallel(pieces) || SamePiece(pieces, there.Facing, signal.Facing)) signals[tile] = signal;
            else secondSignals[tile] = signal;
            Map.Redraw(tile);
        }

        /// <summary>The next of a signal's settings, on a piece between these two sides.</summary>
        private static Signal Turned(Signal old, SignalType type, Side a, Side b)
        {
            if (old.Type != type) return new Signal(old.Facing, old.OneWay, type, old.Semaphore);
            return old.Facing == a ? new Signal(b, old.OneWay, type, old.Semaphore) : new Signal(a, !old.OneWay, type, old.Semaphore);
        }

        /// <summary>Whether a raised or sunken piece is plain track: no junction, crossing or platform.</summary>
        private bool CanTakeSignal(FreeTrack free)
        {
            if (StationOn(free) != null) return false;
            foreach (var other in Map.FreeTrackAt(free.Tile))
            {
                if (other != free && other.Layer.Overlaps(free.Layer)) return false;
            }
            return true;
        }

        private CommandResult SignalFree(FreeTrack free, SignalType type, SignalLook look)
        {
            if (!CanTakeSignal(free)) return CommandResult.Fail("A signal goes on a plain piece of track.");
            var allowed = MayChange(free.Owner);
            if (!allowed.Ok) return allowed;
            if (trains.Exists(t => t.Path.Exists(leg => leg.Free == free))) return CommandResult.Fail("A train uses that track.");
            if (free.Signal is Signal old)
            {
                free.Signal = look != SignalLook.ByYear && old.Semaphore != IsSemaphore(look) && old.Type == type
                    ? new Signal(old.Facing, old.OneWay, type, IsSemaphore(look)) : Turned(old, type, free.A, free.B);
            }
            else
            {
                var result = Pay(Settings.signalCost);
                if (!result.Ok) return result;
                free.Signal = new Signal(free.A, true, type, IsSemaphore(look));
            }
            Map.Redraw(free.Tile);
            return CommandResult.Success;
        }

        /// <summary>The signal on the track a leg runs on. Those along bridges and tunnels are apart.</summary>
        private bool SignalOn(RailLeg leg, out Signal signal)
        {
            signal = default;
            if (leg.Span != null) return false;
            if (leg.Free == null) return SignalFor(leg.Tile, leg.Out, out signal);
            if (!(leg.Free.Signal is Signal there)) return false;
            signal = there;
            return true;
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
            if (result.Ok && !secondSignals.Remove(tile)) signals.Remove(tile);
            if (result.Ok) Map.Redraw(tile);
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
            SignalFor(tile, leaving, out var signal) && signal.IsBlock
            && IsGreen(tile, leaving, null, signal.Type, null, new HashSet<(TileCoord, Side, FreeTrack)>());

        /// <summary>The same for a signal on raised or sunken track.</summary>
        public bool BlockSignalGreen(FreeTrack free, Side leaving) =>
            free.Signal is Signal signal && signal.IsBlock
            && IsGreen(free.Tile, leaving, free, signal.Type, null, new HashSet<(TileCoord, Side, FreeTrack)>());

        /// <summary>Whether a train is on its way over or through a bridge or tunnel.</summary>
        public bool SpanTaken(Span span) => trains.Exists(t => t.Path.Exists(leg => leg.Span == span));

        /// <summary>Whether a block signal lets this train past.</summary>
        private bool IsGreen(RailLeg leg, Signal signal, Train train) =>
            IsGreen(leg.Tile, leg.Out, leg.Free, signal.Type, train, new HashSet<(TileCoord, Side, FreeTrack)>());

        private bool IsGreen(TileCoord tile, Side leaving, FreeTrack on, SignalType type, Train train, HashSet<(TileCoord, Side, FreeTrack)> seen)
        {
            // A ring of combo signals with no way out counts as red.
            if (!seen.Add((tile, leaving, on))) return false;
            var exits = new List<(TileCoord tile, Side leaving, FreeTrack free, SignalType type)>();
            var block = Block(tile, leaving, on, exits);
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
                if (IsGreen(exit.tile, exit.leaving, exit.free, exit.type, train, seen)) return true;
            }
            return false;
        }

        /// <summary>
        /// The tiles of the block that a signal guards, and the exit and combo signals that lead
        /// out of it. Signals are where blocks meet.
        /// </summary>
        private HashSet<(TileCoord, Span, FreeTrack)> Block(TileCoord start, Side leaving, FreeTrack on,
            List<(TileCoord, Side, FreeTrack, SignalType)> exits)
        {
            var block = new HashSet<(TileCoord, Span, FreeTrack)> { (start, null, on) };
            var open = new Stack<(TileCoord tile, Side side, FreeTrack free)>();
            open.Push((start, leaving, on));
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
                        if (reached.Signal is Signal there && reached != on)
                        {
                            var beyond = reached.Other(into);
                            bool exit = there.Type == SignalType.Exit || there.Type == SignalType.Combo;
                            if (exit && there.Applies(beyond)) exits.Add((ahead, beyond, reached, there.Type));
                            if (there.Facing != beyond) block.Add((ahead, null, reached));
                            continue;
                        }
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

                if (SignalFor(next, entry, out var signal) && !(on == null && next.Equals(start)))
                {
                    Track.Ends(Parallel(pieces) ? SignalPiece(next, entry) : pieces, out var a, out var b);
                    var other = a == entry ? b : a;
                    bool isExit = signal.Type == SignalType.Exit || signal.Type == SignalType.Combo;
                    if (isExit && signal.Applies(other)) exits.Add((next, other, null, signal.Type));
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
