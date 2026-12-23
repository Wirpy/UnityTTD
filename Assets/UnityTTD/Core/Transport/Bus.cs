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
        private bool atStop = true;
        private float untilLoad;
        private float age;
        private float aboard;
        private int daysOwned;

        public BusStop From => first;
        public BusStop To => last;

        public bool Uses(TileCoord tile) => route.Contains(tile);

        /// <summary>Distance travelled along the route, in tiles, counted from the first stop.</summary>
        public float Position { get; private set; }
        public int Passengers { get; private set; }
        /// <summary>What the bus can be sold for. It falls as the bus ages.</summary>
        public double Value { get; private set; }

        public Bus(List<TileCoord> route, BusStop first, BusStop last, double value = 0)
        {
            if (route == null || route.Count < 2) throw new ArgumentException("A route needs at least two tiles.", nameof(route));
            this.route = route;
            this.first = first;
            this.last = last;
            Value = value;
        }

        /// <summary>Called once a game day. Every eighth day the bus loses 1/256 of its value.</summary>
        internal void AgeOneDay()
        {
            if (++daysOwned % 8 == 0) Value -= Value / 256;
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
            age += seconds;
            aboard += seconds;

            if (atStop)
            {
                Load(seconds, settings);
                return 0;
            }

            float end = route.Count - 1;
            Drive(settings.busTilesPerSecond * seconds);

            if (forward ? Position < end : Position > 0f) return 0;

            double fare = Fares.ForPassengers(Passengers, first.Tile.ManhattanDistance(last.Tile), aboard, settings);
            Passengers = 0;
            forward = !forward;
            atStop = true;
            untilLoad = settings.busLoadStepSeconds;
            return fare;
        }

        /// <summary>Moves along the route. A diagonal step is longer, so it takes longer.</summary>
        private void Drive(float distance)
        {
            float end = route.Count - 1;
            while (distance > 0f && (forward ? Position < end : Position > 0f))
            {
                int index = forward ? (int)Position : (int)Math.Ceiling(Position) - 1;
                float length = PathFinder.StepLength(route[index], route[index + 1]);
                float left = (forward ? index + 1 - Position : Position - index) * length;
                if (distance >= left)
                {
                    Position = forward ? index + 1 : index;
                    distance -= left;
                }
                else
                {
                    Position += (forward ? distance : -distance) / length;
                    distance = 0f;
                }
            }
        }

        /// <summary>Takes people on a few at a time, and leaves when full or nobody is left.</summary>
        private void Load(float seconds, GameSettings settings)
        {
            untilLoad -= seconds;
            if (untilLoad > 0f) return;
            untilLoad += settings.busLoadStepSeconds;

            var stop = forward ? first : last;
            int years = (int)(age / (settings.daySeconds * 365f));
            int boarded = stop.Board(Math.Min(settings.busLoadAmount, settings.busCapacity - Passengers), years,
                (int)Math.Min(255f, settings.busTilesPerSecond * settings.speedPerTilePerSecond));
            if (Passengers == 0) aboard = 0f;
            Passengers += boarded;

            if (Passengers >= settings.busCapacity || stop.Waiting == 0) atStop = false;
        }
    }
}
