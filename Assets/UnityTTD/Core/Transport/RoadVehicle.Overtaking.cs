using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Passing on the road. A vehicle held up by a slower or standing one pulls into the other lane
    /// and goes by, on a straight stretch with nothing else on it. Where it cannot, it follows at the
    /// other's speed. Trams keep to their rails.
    /// </summary>
    public abstract partial class RoadVehicle
    {
        /// <summary>The furthest it stays out, in tiles of its own travel, to pass a moving or a standing vehicle.</summary>
        private const float PassMoving = 4f, PassStanding = 1.75f;
        /// <summary>How much slower the one ahead must be to be worth passing, as a share of its own speed.</summary>
        private const float WorthPassing = 0.95f;
        /// <summary>How far beyond the queuing gap it starts to think about passing.</summary>
        private const float PassFrom = 0.1f;

        /// <summary>Set by the game: whether the road goes plainly straight through a tile from a neighbour.</summary>
        internal Func<TileCoord, TileCoord, bool> OpenToPass { get; set; }

        /// <summary>How fast it went in the last step, in tiles a second.</summary>
        private float speedNow;
        /// <summary>Tiles it may still go in the other lane. 0 when it is in its own.</summary>
        private float passingLeft;
        private int passingId;

        /// <summary>Out in the other lane, going past another vehicle.</summary>
        public bool Overtaking => passingLeft > 0f;

        /// <summary>How far ahead another vehicle is in the same lane and heading, and whether it is.</summary>
        private bool InLane(RoadVehicle other, out float ahead)
        {
            ahead = 0f;
            if (other == this || other.Indoors) return false;
            if (AheadOver(other, out ahead)) return true;
            if (Clear(other)) return false;
            Locate(out float x, out float y, out int dx, out int dy);
            other.Locate(out float otherX, out float otherY, out int otherDx, out int otherDy);
            if (dx != otherDx || dy != otherDy) return false;
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            ahead = ((otherX - x) * dx + (otherY - y) * dy) / length;
            return Math.Abs((otherX - x) * dy - (otherY - y) * dx) / length < 0.01f;
        }

        /// <summary>Pulls out if the one just ahead is holding it up and the road is clear to pass it.</summary>
        private void ConsiderPassing(Traffic traffic, float speed, GameSettings settings)
        {
            if (Overtaking || leaving || this is Tram) return;
            RoadVehicle slow = null;
            float nearest = QueueGap + PassFrom;
            foreach (var other in Around(traffic, QueueGap + PassFrom + Margin))
            {
                if (other.Overtaking || !InLane(other, out float ahead) || ahead <= 0.01f || ahead > nearest) continue;
                // Of two just as near, the one that takes its turn later.
                if (slow != null && ahead == nearest && other.turn < slow.turn) continue;
                slow = other;
                nearest = ahead;
            }
            if (slow == null) return;
            // One still gathering speed is judged by what it will reach.
            float theirs = slow.pullingAway && slow.speedNow > 0f ? slow.TilesPerSecond(settings) : slow.speedNow;
            if (theirs >= speed * WorthPassing || !RoomToPass(slow, traffic)) return;
            passingLeft = theirs > 0f ? PassMoving : PassStanding;
            passingId = slow.Id;
        }

        /// <summary>
        /// The tile it is on and the next one must be straight plain road, with no one else on either.
        /// </summary>
        private bool RoomToPass(RoadVehicle slow, Traffic traffic)
        {
            if (OpenToPass == null) return false;
            PathSegment(out var from, out var to, out var fraction);
            if (Over?.Invoke(from, to) != null) return false;
            int dx = to.X - from.X, dy = to.Y - from.Y;
            if (Math.Abs(dx) + Math.Abs(dy) != 1) return false;
            var here = fraction < 0.5f ? from : to;
            var next = here.Offset(dx, dy);
            // Its own way must go straight on too.
            int index = Math.Min((int)Position, path.Count - 2) + (fraction < 0.5f ? 1 : 2);
            if (index >= path.Count || !path[index].Equals(next)) return false;
            if (!OpenToPass(here, here.Offset(-dx, -dy)) || !OpenToPass(next, here)) return false;
            if (TileClosed != null && (TileClosed(here) || TileClosed(next))) return false;
            // One on either tile stands within a tile of its middle, however the road there bends.
            var near = traffic.Within(Math.Min(here.X, next.X) - 1, Math.Max(here.X, next.X) + 1,
                Math.Min(here.Y, next.Y) - 1, Math.Max(here.Y, next.Y) + 1);
            foreach (var other in near)
            {
                if (other == this || other == slow || other.Indoors || other.OffTheGround) continue;
                var tile = other.Tile;
                if (tile.Equals(here) || tile.Equals(next)) return false;
            }
            return true;
        }

        private TileCoord Tile
        {
            get
            {
                GetSegment(out var from, out var to, out var fraction);
                return fraction < 0.5f ? from : to;
            }
        }

        /// <summary>Pulls back in once it is well past, has gone far enough, or the other has gone.</summary>
        private void KeepPassing(Traffic traffic, float travelled)
        {
            if (!Overtaking) return;
            passingLeft = Math.Max(0f, passingLeft - travelled);
            var other = traffic.Numbered(passingId);
            if (other == null || !InLane(other, out float ahead) || ahead <= -QueueGap) passingLeft = 0f;
        }

        /// <summary>
        /// The most of this step it may drive with a slower vehicle on the move just ahead: up to
        /// the queuing gap, and from there no faster than that one.
        /// </summary>
        private float Following(Traffic traffic, float step, float seconds)
        {
            // One further ahead than this does not shorten the step.
            foreach (var other in Around(traffic, step + QueueGap + Margin))
            {
                // Those standing or getting going are queued behind instead.
                if (other.Stopped || other.pullingAway || other.Overtaking || Overtaking && other.Id == passingId) continue;
                if (!InLane(other, out float ahead) || ahead <= 0.01f) continue;
                float theirs = other.speedNow * seconds;
                if (theirs < step) step = Math.Min(step, Math.Max(theirs, ahead - QueueGap));
            }
            return step;
        }
    }
}
