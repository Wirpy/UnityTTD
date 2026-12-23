using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Drives back and forth along a road between two stops.</summary>
    public class Bus
    {
        private readonly List<TileCoord> route;
        private readonly BusStop first;
        private readonly BusStop last;
        private bool forward = true;
        private float loading;

        public BusStop From => first;
        public BusStop To => last;

        public bool Uses(TileCoord tile) => route.Contains(tile);

        /// <summary>Distance travelled along the route, in tiles, counted from the first stop.</summary>
        public float Position { get; private set; }
        public int Passengers { get; private set; }

        public Bus(List<TileCoord> route, BusStop first, BusStop last, int capacity)
        {
            if (route == null || route.Count < 2) throw new ArgumentException("A route needs at least two tiles.", nameof(route));
            this.route = route;
            this.first = first;
            this.last = last;
            Passengers = first.Board(capacity);
        }

        /// <summary>Where the bus is now: between the two tiles, this far (0 to 1) from the first of them.</summary>
        public void GetSegment(out TileCoord from, out TileCoord to, out float fraction)
        {
            int index = Math.Min((int)Position, route.Count - 2);
            fraction = Position - index;
            from = route[forward ? index : index + 1];
            to = route[forward ? index + 1 : index];
            if (!forward) fraction = 1f - fraction;
        }

        /// <summary>Advances the bus and returns the fare earned during this step.</summary>
        internal float Tick(float seconds, GameSettings settings)
        {
            if (loading > 0f)
            {
                loading -= seconds;
                return 0f;
            }

            float end = route.Count - 1;
            float step = settings.busTilesPerSecond * seconds;
            Position = forward ? Math.Min(end, Position + step) : Math.Max(0f, Position - step);

            if (forward ? Position < end : Position > 0f) return 0f;

            var arrived = forward ? last : first;
            float fare = Passengers * first.Tile.ManhattanDistance(last.Tile) * settings.farePerPassengerPerTile;
            Passengers = arrived.Board(settings.busCapacity);
            loading = settings.busLoadSeconds;
            forward = !forward;
            return fare;
        }
    }
}
