using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A vehicle on the road. It drives out of a depot to its first stop, then back and forth
    /// between two stops, and goes back to a depot to be sold. It queues behind vehicles that
    /// are standing at a stop.
    /// </summary>
    public abstract class RoadVehicle
    {
        /// <summary>How close two vehicles in a queue stand, in tiles.</summary>
        private const float QueueGap = 0.5f;
        /// <summary>A vehicle stuck this long drives through, so that nothing jams for ever.</summary>
        private const float GiveUpSeconds = 40f;

        private enum Phase { LeavingDepot, Running, GoingHome, InDepot }

        private readonly List<TileCoord> route;
        private List<TileCoord> path;
        private Phase phase;
        private bool forward = true;
        private float blocked;
        private bool held;

        /// <summary>Says a tile may not be driven onto, such as a level crossing with a train coming.</summary>
        public Func<TileCoord, bool> TileClosed { get; set; }

        /// <summary>Distance travelled along the current path, in tiles.</summary>
        public float Position { get; private set; }
        /// <summary>Standing still, loading or queueing.</summary>
        public bool Stopped { get; private set; }
        public bool GoingToDepot => phase == Phase.GoingHome || phase == Phase.InDepot;
        internal bool InDepot => phase == Phase.InDepot;
        private bool Waiting => phase == Phase.LeavingDepot && Position <= 0f;
        private bool Indoors => InDepot || Waiting;

        protected RoadVehicle(List<TileCoord> route)
        {
            if (route == null || route.Count < 2) throw new ArgumentException("A route needs at least two tiles.", nameof(route));
            this.route = route;
            path = route;
            phase = Phase.Running;
        }

        /// <summary>Starts the vehicle in a depot; the path leads from there to the first stop.</summary>
        internal void StartFrom(List<TileCoord> fromDepot)
        {
            path = fromDepot;
            phase = Phase.LeavingDepot;
            Position = 0f;
        }

        /// <summary>Turns for home. The path starts with the two tiles the vehicle is between.</summary>
        internal void GoHome(List<TileCoord> toDepot, float fraction)
        {
            path = toDepot;
            phase = Phase.GoingHome;
            forward = true;
            held = false;
            Position = fraction;
        }

        public bool Uses(TileCoord tile) => path.Contains(tile) || (!GoingToDepot && route.Contains(tile));

        /// <summary>Where the vehicle is now: between the two tiles, this far (0 to 1) from the first of them.</summary>
        public void GetSegment(out TileCoord from, out TileCoord to, out float fraction)
        {
            int index = Math.Min((int)Position, path.Count - 2);
            fraction = Position - index;
            from = path[forward ? index : index + 1];
            to = path[forward ? index + 1 : index];
            if (!forward) fraction = 1f - fraction;
        }

        protected abstract float TilesPerSecond(GameSettings settings);

        /// <summary>Unloads at one end of the route, and returns the money earned.</summary>
        protected abstract float Arrive(bool atFarEnd, GameSettings settings);

        /// <summary>
        /// Asked every step while on the route. Returning true keeps the vehicle where it is,
        /// for example while it loads. Money earned meanwhile goes in <paramref name="earned"/>.
        /// </summary>
        protected virtual bool HeldAtStop(float seconds, bool atFirstEnd, GameSettings settings, ref float earned) => false;

        protected virtual void Age(float seconds) { }

        /// <summary>Advances the vehicle and returns the money earned during this step.</summary>
        internal float Tick(float seconds, GameSettings settings, IEnumerable<RoadVehicle> others)
        {
            Age(seconds);
            if (phase == Phase.InDepot) return 0f;

            float earned = 0f;
            held = phase == Phase.Running && HeldAtStop(seconds, forward && Position <= 0f, settings, ref earned);
            if (held)
            {
                Stopped = true;
                return earned;
            }

            // One leaves the depot at a time.
            if (Waiting && DoorBlocked(others))
            {
                Stopped = true;
                return earned;
            }

            float step = TilesPerSecond(settings) * seconds;
            float room = blocked < GiveUpSeconds ? RoomAhead(others) : step;
            GetSegment(out _, out var next, out var fraction);
            // Never give up on a closed tile: wait at its edge. A vehicle already on it drives off.
            if (TileClosed != null && fraction <= 0.5f && TileClosed(next)) room = Math.Min(room, 0.49f - fraction);
            Stopped = room < step;
            if (Stopped)
            {
                blocked += seconds;
                step = Math.Max(0f, room);
            }
            else blocked = 0f;

            float end = path.Count - 1;
            Position = forward ? Math.Min(end, Position + step) : Math.Max(0f, Position - step);
            if (forward ? Position < end : Position > 0f) return earned;

            if (phase == Phase.GoingHome) phase = Phase.InDepot;
            else if (phase == Phase.LeavingDepot)
            {
                path = route;
                phase = Phase.Running;
                Position = 0f;
            }
            else
            {
                earned += Arrive(forward, settings);
                forward = !forward;
            }
            return earned;
        }

        private bool DoorBlocked(IEnumerable<RoadVehicle> others)
        {
            Locate(out float x, out float y, out _, out _);
            foreach (var other in others)
            {
                if (other == this || other.Indoors) continue;
                other.Locate(out float otherX, out float otherY, out _, out _);
                if (Math.Abs(otherX - x) + Math.Abs(otherY - y) < QueueGap) return true;
            }
            return false;
        }

        /// <summary>How far it can drive before reaching the tail of a queue going the same way.</summary>
        private float RoomAhead(IEnumerable<RoadVehicle> others)
        {
            Locate(out float x, out float y, out int dx, out int dy);
            float room = float.MaxValue;
            foreach (var other in others)
            {
                if (other == this || !other.Stopped || other.Indoors) continue;
                other.Locate(out float otherX, out float otherY, out int otherDx, out int otherDy);
                if (dx != otherDx || dy != otherDy) continue;

                float ahead = (otherX - x) * dx + (otherY - y) * dy;
                float aside = Math.Abs((otherX - x) * dy) + Math.Abs((otherY - y) * dx);
                if (aside < 0.01f && ahead > 0.01f) room = Math.Min(room, ahead - QueueGap);
            }
            return room;
        }

        /// <summary>Position and heading. A vehicle held at a stop still faces the way it arrived.</summary>
        private void Locate(out float x, out float y, out int dx, out int dy)
        {
            GetSegment(out var from, out var to, out var fraction);
            x = from.X + (to.X - from.X) * fraction;
            y = from.Y + (to.Y - from.Y) * fraction;
            int sign = held ? -1 : 1;
            dx = (to.X - from.X) * sign;
            dy = (to.Y - from.Y) * sign;
        }
    }
}
