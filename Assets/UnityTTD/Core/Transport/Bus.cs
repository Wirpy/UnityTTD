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
        private float travelling;
        private int age;

        public BusStop From => first;
        public BusStop To => last;

        public bool Uses(TileCoord tile) => route.Contains(tile);

        /// <summary>Distance travelled along the route, in tiles, counted from the first stop.</summary>
        public float Position { get; private set; }
        public int Passengers { get; private set; }
        /// <summary>What the bus can be sold for. It falls as the bus ages.</summary>
        public double Value { get; private set; }

        public Bus(List<TileCoord> route, BusStop first, BusStop last, int capacity, double value = 0)
        {
            if (route == null || route.Count < 2) throw new ArgumentException("A route needs at least two tiles.", nameof(route));
            this.route = route;
            this.first = first;
            this.last = last;
            Passengers = first.Board(capacity);
            Value = value;
        }

        /// <summary>Called once a game day. Every eighth day the bus loses 1/256 of its value.</summary>
        internal void AgeOneDay()
        {
            if (++age % 8 == 0) Value -= Value / 256;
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
        internal double Tick(float seconds, GameSettings settings)
        {
            travelling += seconds;
            if (loading > 0f)
            {
                loading -= seconds;
                return 0;
            }

            float end = route.Count - 1;
            float step = settings.busTilesPerSecond * seconds;
            Position = forward ? Math.Min(end, Position + step) : Math.Max(0f, Position - step);

            if (forward ? Position < end : Position > 0f) return 0;

            var arrived = forward ? last : first;
            double fare = CargoPayment.Income(settings.passengerPayment, first.Tile.ManhattanDistance(last.Tile), Passengers,
                travelling / settings.secondsPerDay, CargoPayment.PassengerFastPeriods, CargoPayment.PassengerSlowPeriods);
            travelling = 0f;
            Passengers = arrived.Board(settings.busCapacity);
            loading = settings.busLoadSeconds;
            forward = !forward;
            return fare;
        }
    }
}
