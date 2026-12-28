using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Signals by the line, as dragging along track places them.</summary>
    public partial class Simulation
    {
        private bool CanTakeSignal(TileCoord tile) =>
            Map[tile] == TileType.Rail && !Map.HasTram(tile) && RailStationAt(tile) == null && !IsRailWaypoint(tile)
            && Map.SpanAt(tile) == null && Track.Count(Map.TrackAt(tile)) == 1 && !OnCurve(tile);

        /// <summary>
        /// Puts signals along a dragged stretch of track, one every few tiles. They copy a signal
        /// already on the first tile; otherwise path signals face the way of the drag, and the
        /// others work both ways. Where one is due on a tile that cannot have it, it goes on the
        /// next that can. It succeeds if any signal went up or was changed.
        /// </summary>
        public CommandResult BuildSignalLine(IReadOnlyList<TileCoord> tiles, SignalType type = SignalType.Path)
        {
            if (!Enum.IsDefined(typeof(SignalType), type)) return CommandResult.Fail("There is no such signal.");
            if (tiles.Count < 2) return CommandResult.Fail("Drag along the track.");
            bool oneWay = type == SignalType.Path, forward = true, semaphore = BuildsSemaphores;
            if (signals.TryGetValue(tiles[0], out var first))
            {
                // As in OpenTTD, an entry or exit signal is carried on as a plain block signal.
                type = first.Type == SignalType.Entry || first.Type == SignalType.Exit ? SignalType.Block : first.Type;
                oneWay = first.OneWay;
                forward = first.Facing == Track.Toward(tiles[0], tiles[1]);
                semaphore = first.Semaphore;
            }

            var problem = CommandResult.Fail("There is no place for a signal along there.");
            bool done = false;
            int since = Math.Max(1, Settings.dragSignalSpacing);
            Span over = null;
            for (int i = 0; i < tiles.Count; i++, since++)
            {
                var tile = tiles[i];
                if (!Map.Contains(tile)) break;
                if (i > 0 && tiles[i - 1].ManhattanDistance(tile) != 1) return CommandResult.Fail("Drag from tile to tile.");
                // The tiles under or over a bridge or tunnel have none of its track.
                var span = Map.SpanAt(tile);
                if (span != null && !span.Road && !span.Water) over = over == span ? null : span;
                if (over != null) continue;
                if (Map.TrackAt(tile) == TrackPieces.None && !IsDepot(tile))
                {
                    problem = CommandResult.Fail("The track does not run that way.");
                    break;
                }
                if (since < Settings.dragSignalSpacing || !CanTakeSignal(tile)) continue;
                var allowed = MayChange(Map.OwnerAt(tile));
                if (!allowed.Ok)
                {
                    problem = allowed;
                    break;
                }
                if (trains.Exists(t => t.Uses(tile))) continue;

                var ahead = i + 1 < tiles.Count ? Track.Toward(tile, tiles[i + 1]) : Track.Opposite(Track.Toward(tile, tiles[i - 1]));
                Track.Ends(Map.TrackAt(tile), out var a, out var b);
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
                if (!signals.ContainsKey(tile))
                {
                    var result = Pay(Settings.signalCost);
                    if (!result.Ok)
                    {
                        problem = result;
                        break;
                    }
                }
                signals[tile] = new Signal(facing, oneWay, type, semaphore);
                done = true;
                since = 0;
            }
            return done ? CommandResult.Success : problem;
        }
    }
}
