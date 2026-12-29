using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Signals by the line, as dragging along track places them.</summary>
    public partial class Simulation
    {
        private bool CanTakeSignal(TileCoord tile) =>
            Map[tile] == TileType.Rail && !Map.HasTram(tile) && GroundStationAt(tile) == null && !IsRailWaypoint(tile)
            && Map.SpanAt(tile) == null && (Track.Count(Map.TrackAt(tile)) == 1 || Parallel(Map.TrackAt(tile))) && !OnCurve(tile);

        /// <summary>
        /// The raised or sunken piece a drag runs on over a tile, coming in by a side at twice this
        /// height, or starting there. Null where it runs on the ground.
        /// </summary>
        private FreeTrack DragPiece(TileCoord tile, Side? entry, Side? ahead, int twice)
        {
            if (entry == null)
            {
                var top = TopFreeTrack(tile);
                bool ground = ahead.HasValue && Track.Touches(Map.TrackAt(tile), ahead.Value);
                return top != null && ahead.HasValue && top.Has(ahead.Value) && (Map.IsRaised(top) || !ground) ? top : null;
            }
            FreeTrack found = null;
            foreach (var free in Map.FreeTrackAt(tile))
            {
                if (!free.Has(entry.Value) || 2 * free.HeightAt(entry.Value) != twice) continue;
                if (found == null || ahead.HasValue && free.Has(ahead.Value)) found = free;
            }
            return found;
        }

        /// <summary>
        /// Puts signals along a dragged stretch of track, one every few tiles. They copy a signal
        /// already on the first tile; otherwise path signals face the way of the drag, and the
        /// others work both ways. Where one is due on a tile that cannot have it, it goes on the
        /// next that can. It succeeds if any signal went up or was changed.
        /// </summary>
        public CommandResult BuildSignalLine(IReadOnlyList<TileCoord> tiles, SignalType type = SignalType.Path,
            SignalLook look = SignalLook.ByYear, int spacing = 0)
        {
            if (!Enum.IsDefined(typeof(SignalType), type)) return CommandResult.Fail("There is no such signal.");
            if (tiles.Count < 2) return CommandResult.Fail("Drag along the track.");
            bool oneWay = type == SignalType.Path, forward = true, semaphore = IsSemaphore(look);
            int every = spacing > 0 ? Math.Min(spacing, 20) : Settings.dragSignalSpacing;
            var opening = Map.Contains(tiles[0]) && Map.Contains(tiles[1]) && tiles[0].ManhattanDistance(tiles[1]) == 1
                ? DragPiece(tiles[0], null, Track.Toward(tiles[0], tiles[1]), 0) : null;
            Signal first = default;
            if (opening != null ? opening.Signal.HasValue : SignalFor(tiles[0], Track.Toward(tiles[0], tiles[1]), out first))
            {
                if (opening != null) first = opening.Signal.Value;
                // As in OpenTTD, an entry or exit signal is carried on as a plain block signal.
                type = first.Type == SignalType.Entry || first.Type == SignalType.Exit ? SignalType.Block : first.Type;
                oneWay = first.OneWay;
                forward = first.Facing == Track.Toward(tiles[0], tiles[1]);
                semaphore = first.Semaphore;
            }

            var problem = CommandResult.Fail("There is no place for a signal along there.");
            bool done = false;
            int since = Math.Max(1, every);
            Span over = null;
            // Twice the height at which the drag left the tile before.
            int twice = 0;
            for (int i = 0; i < tiles.Count; i++, since++)
            {
                var tile = tiles[i];
                if (!Map.Contains(tile)) break;
                if (i > 0 && tiles[i - 1].ManhattanDistance(tile) != 1) return CommandResult.Fail("Drag from tile to tile.");
                // The tiles under or over a bridge or tunnel have none of its track.
                var span = Map.SpanAt(tile);
                if (span != null && !span.Road && !span.Water) over = over == span ? null : span;
                if (over != null) continue;
                Side? entry = i > 0 ? Track.Toward(tile, tiles[i - 1]) : (Side?)null;
                Side? onward = i + 1 < tiles.Count && tiles[i + 1].ManhattanDistance(tile) == 1 ? Track.Toward(tile, tiles[i + 1])
                    : entry.HasValue ? Track.Opposite(entry.Value) : (Side?)null;
                var free = DragPiece(tile, entry, onward, twice);
                if (onward.HasValue) twice = free != null ? (free.Has(onward.Value) ? 2 * free.HeightAt(onward.Value) : twice) : EdgeHeight2(tile, onward.Value);
                if (free == null && Map.TrackAt(tile) == TrackPieces.None && !IsDepot(tile))
                {
                    problem = CommandResult.Fail("The track does not run that way.");
                    break;
                }
                if (since < every || !(free != null ? CanTakeSignal(free) : CanTakeSignal(tile))) continue;
                var allowed = MayChange(free?.Owner ?? Map.OwnerAt(tile));
                if (!allowed.Ok)
                {
                    problem = allowed;
                    break;
                }
                if (trains.Exists(t => free != null ? t.Path.Exists(leg => leg.Free == free) : t.Uses(tile))) continue;

                var ahead = i + 1 < tiles.Count ? Track.Toward(tile, tiles[i + 1]) : Track.Opposite(Track.Toward(tile, tiles[i - 1]));
                Side a, b;
                if (free != null)
                {
                    a = free.A;
                    b = free.B;
                }
                else Track.Ends(SignalPiece(tile, ahead), out a, out b);
                Side way;
                if (ahead == a || ahead == b) way = ahead;
                else
                {
                    // The drag turns off here, so go by the side it came in from.
                    if (i == 0) continue;
                    var back = Track.Toward(tile, tiles[i - 1]);
                    if (back != a && back != b) continue;
                    way = back == a ? b : a;
                }
                var facing = forward ? way : way == a ? b : a;
                if (free != null ? !free.Signal.HasValue : !SignalFor(tile, a, out _))
                {
                    var result = Pay(Settings.signalCost);
                    if (!result.Ok)
                    {
                        problem = result;
                        break;
                    }
                }
                if (free != null)
                {
                    free.Signal = new Signal(facing, oneWay, type, semaphore);
                    Map.Redraw(tile);
                }
                else PutSignal(tile, new Signal(facing, oneWay, type, semaphore));
                done = true;
                since = 0;
            }
            return done ? CommandResult.Success : problem;
        }
    }
}
