using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Drives back and forth along a road between two ends, pausing at each.</summary>
    public abstract class RoadVehicle
    {
        private readonly List<TileCoord> route;
        private bool forward = true;
        private float loading;

        /// <summary>Distance travelled along the route, in tiles, counted from the first end.</summary>
        public float Position { get; private set; }

        protected RoadVehicle(List<TileCoord> route)
        {
            if (route == null || route.Count < 2) throw new ArgumentException("A route needs at least two tiles.", nameof(route));
            this.route = route;
        }

        public bool Uses(TileCoord tile) => route.Contains(tile);

        /// <summary>Where the vehicle is now: between the two tiles, this far (0 to 1) from the first of them.</summary>
        public void GetSegment(out TileCoord from, out TileCoord to, out float fraction)
        {
            int index = Math.Min((int)Position, route.Count - 2);
            fraction = Position - index;
            from = route[forward ? index : index + 1];
            to = route[forward ? index + 1 : index];
            if (!forward) fraction = 1f - fraction;
        }

        protected abstract float TilesPerSecond(GameSettings settings);
        protected abstract float LoadSeconds(GameSettings settings);

        /// <summary>Unloads and loads at one end, and returns the money earned.</summary>
        protected abstract float Arrive(bool atFarEnd, GameSettings settings);

        /// <summary>
        /// Asked every step before moving. Returning true keeps the vehicle where it is,
        /// for example while it loads. Money earned meanwhile goes in <paramref name="earned"/>.
        /// </summary>
        protected virtual bool HeldAtStop(float seconds, bool atFirstEnd, GameSettings settings, ref float earned) => false;

        internal virtual void Age(float seconds) { }

        /// <summary>Advances the vehicle and returns the money earned during this step.</summary>
        internal float Tick(float seconds, GameSettings settings)
        {
            if (loading > 0f)
            {
                loading -= seconds;
                return 0f;
            }

            float earned = 0f;
            if (HeldAtStop(seconds, forward && Position <= 0f, settings, ref earned)) return earned;

            float end = route.Count - 1;
            float step = TilesPerSecond(settings) * seconds;
            Position = forward ? Math.Min(end, Position + step) : Math.Max(0f, Position - step);

            if (forward ? Position < end : Position > 0f) return earned;

            earned += Arrive(forward, settings);
            loading = LoadSeconds(settings);
            forward = !forward;
            return earned;
        }
    }
}
