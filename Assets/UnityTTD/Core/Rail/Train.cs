using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// An engine and its wagons, shuttling along track between two stations. The train does not
    /// turn round at a station: whichever end is at the back leads on the way home.
    /// </summary>
    public class Train
    {
        public const int Cars = 3;
        private const float CarSpacing = 0.45f;

        private readonly List<TileCoord> route;
        private readonly float length;
        private bool forward = true;
        private float loading;

        public RailStation From { get; }
        public RailStation To { get; }
        /// <summary>Where the end nearest the first station is, in tiles along the route.</summary>
        public float Position { get; private set; }
        public int Passengers { get; private set; }

        internal Train(List<TileCoord> route, RailStation from, RailStation to, int capacity)
        {
            if (route == null || route.Count < 2) throw new ArgumentException("A route needs at least two tiles.", nameof(route));
            this.route = route;
            From = from;
            To = to;
            length = Math.Min(route.Count - 1, (Cars - 1) * CarSpacing);
            Passengers = from.Board(capacity);
        }

        public bool Uses(TileCoord tile) => route.Contains(tile);

        public bool SharesTrackWith(IEnumerable<TileCoord> tiles)
        {
            foreach (var tile in tiles)
            {
                if (Uses(tile)) return true;
            }
            return false;
        }

        /// <summary>
        /// Where one car is: between two tiles, this far (0 to 1) from the first of them.
        /// Car 0 is the one nearest the first station.
        /// </summary>
        public void GetCar(int car, out TileCoord from, out TileCoord to, out float fraction)
        {
            float at = Math.Min(route.Count - 1, Position + car * CarSpacing);
            int index = Math.Min((int)at, route.Count - 2);
            fraction = at - index;
            from = route[index];
            to = route[index + 1];
        }

        /// <summary>Advances the train and returns the fare earned during this step.</summary>
        internal float Tick(float seconds, GameSettings settings)
        {
            if (loading > 0f)
            {
                loading -= seconds;
                return 0f;
            }

            float end = route.Count - 1 - length;
            float step = settings.trainTilesPerSecond * seconds;
            Position = forward ? Math.Min(end, Position + step) : Math.Max(0f, Position - step);

            if (forward ? Position < end : Position > 0f) return 0f;

            var arrived = forward ? To : From;
            float fare = Passengers * From.Tile.ManhattanDistance(To.Tile) * settings.farePerPassengerPerTile;
            Passengers = arrived.Board(settings.trainCapacity);
            loading = settings.trainLoadSeconds;
            forward = !forward;
            return fare;
        }
    }
}
