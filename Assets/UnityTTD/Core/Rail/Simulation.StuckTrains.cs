using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>A train that has waited too long for the way ahead turns round and tries the other way.</summary>
    public partial class Simulation
    {
        /// <summary>The furthest a train backs off in one go, in tiles.</summary>
        private const int LongestBackOff = 1000;

        /// <summary>Called each step a train stands because the way it wants is taken.</summary>
        private void WaitStuck(Train train)
        {
            if (!Settings.reverseAtSignals) return;
            train.StuckSeconds += StepSeconds;
            if (train.StuckSeconds < PatienceDays(train) * Settings.daySeconds) return;
            train.StuckSeconds = 0f;
            train.BackingOff = true;
            train.Reverse();
        }

        /// <summary>
        /// How long it puts up with waiting. OpenTTD's numbers: less at a one-way block signal than
        /// at a two-way one, and none at all when another train faces it across a two-way signal.
        /// </summary>
        private float PatienceDays(Train train)
        {
            foreach (var leg in Following(train.Path[train.Path.Count - 1], train.RailType))
            {
                if (leg.Span != null || !signals.TryGetValue(leg.Tile, out var signal) || !signal.IsBlock || !signal.Applies(leg.Out)) continue;
                if (signal.OneWay) return Settings.waitOneWaySignalDays;
                return FacedAcross(train, leg) ? 0f : Settings.waitTwoWaySignalDays;
            }
            return Settings.waitForPathDays;
        }

        /// <summary>Whether another train waits just past this signal, wanting to come the other way.</summary>
        private bool FacedAcross(Train train, RailLeg signal)
        {
            var beyond = Track.Next(signal.Tile, signal.Out);
            var back = Track.Opposite(signal.Out);
            return trains.Exists(other => other != train && other.State == TrainState.Waiting && other.Path.Count > 0
                && other.Path[other.Path.Count - 1].Tile.Equals(beyond) && other.Path[other.Path.Count - 1].Out == back);
        }

        /// <summary>
        /// A train that turned back and has no way to its destination from here carries on as far
        /// as the next signal, station or end of the line, and looks again there. False if it
        /// cannot move at all.
        /// </summary>
        private bool BackOff(Train train)
        {
            var leg = train.Path[train.Path.Count - 1];
            int added = 0;
            while (added < LongestBackOff && TryNext(train, leg, out var next))
            {
                if (added > 0 && HasSignalBefore(next)) break;
                train.Path.Add(next);
                leg = next;
                added++;
                var station = next.Span == null ? RailStationAt(next.Tile) : null;
                if (station != null && !station.Covers(Track.Next(next.Tile, next.Out))) break;
            }
            return added > 0;
        }

        private bool TryNext(Train train, RailLeg leg, out RailLeg found)
        {
            foreach (var next in Following(leg, train.RailType))
            {
                if (!IsFree(next, train)) continue;
                // Not round a loop into its own tail.
                if (train.Path.Exists(held => held.Tile.Equals(next.Tile) && held.Span == next.Span && Track.Overlap(held.Piece, next.Piece))) continue;
                if (next.Span == null && signals.TryGetValue(next.Tile, out var here) && here.IsBlock && here.Applies(next.Out)
                    && !IsGreen(next, here, train)) continue;
                found = next;
                return true;
            }
            found = default;
            return false;
        }
    }
}
