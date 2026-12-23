using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A steam engine and two passenger carriages, shuttling between two stations. At each end it
    /// turns round: the engine moves to the other end and leads the way back.
    /// </summary>
    public class Train
    {
        public const int Cars = 3;
        /// <summary>Each vehicle is half a tile long, as in OpenTTD.</summary>
        public const float CarLength = 0.5f;
        public const float Length = Cars * CarLength;

        private readonly List<RailLeg> route;
        private bool forward = true;
        private bool atStation = true;
        private float untilLoad;
        private float age;
        private float aboard;

        public RailStation From { get; }
        public RailStation To { get; }
        /// <summary>Where the end nearest the first station is, in tiles along the route.</summary>
        public float Position { get; private set; }
        public int Passengers { get; private set; }
        public int AgeYears(GameSettings settings) => (int)(age / (settings.daySeconds * 365f));

        internal Train(List<RailLeg> route, RailStation from, RailStation to)
        {
            this.route = route;
            From = from;
            To = to;
        }

        public bool Uses(TileCoord tile) => route.Exists(leg => leg.Tile.Equals(tile));

        internal bool UsesAny(HashSet<(TileCoord, TrackPieces)> track) => route.Exists(leg => track.Contains((leg.Tile, leg.Piece)));

        /// <summary>
        /// Where the middle of one car is: on a tile, this far (0 to 1) from the side it comes in
        /// by to the side it leaves by. Car 0 is the engine.
        /// </summary>
        public void GetCar(int car, out RailLeg leg, out float fraction)
        {
            int fromRear = forward ? Cars - 1 - car : car;
            float at = Math.Min(route.Count - 0.001f, Position + (fromRear + 0.5f) * CarLength);
            int index = (int)at;
            leg = route[index];
            fraction = at - index;
        }

        /// <summary>Advances the train and returns the fare earned during this step.</summary>
        internal float Tick(float seconds, GameSettings settings)
        {
            age += seconds;
            aboard += seconds;

            if (atStation)
            {
                Load(seconds, settings);
                return 0f;
            }

            float end = Math.Max(0f, route.Count - Length);
            float step = settings.trainTilesPerSecond * seconds;
            Position = forward ? Math.Min(end, Position + step) : Math.Max(0f, Position - step);

            if (forward ? Position < end : Position > 0f) return 0f;

            float fare = Fares.ForPassengers(Passengers, From.Tile.ManhattanDistance(To.Tile), aboard, settings);
            Passengers = 0;
            forward = !forward;
            atStation = true;
            untilLoad = LoadStep(forward ? From : To, settings);
            return fare;
        }

        /// <summary>Loading is much slower when the train is longer than the platform.</summary>
        private static float LoadStep(RailStation station, GameSettings settings)
        {
            float step = settings.trainLoadStepSeconds;
            // Measured in sixteenths of a tile, as OpenTTD does.
            float overhang = (Length - station.Length) * 16f;
            if (overhang > 0f)
            {
                step *= 2f;
                step += overhang * step / 8f;
            }
            return step;
        }

        private void Load(float seconds, GameSettings settings)
        {
            var station = forward ? From : To;
            untilLoad -= seconds;
            if (untilLoad > 0f) return;
            untilLoad += LoadStep(station, settings);

            int boarded = station.Board(Math.Min(settings.trainLoadAmount, settings.trainCapacity - Passengers), AgeYears(settings));
            if (Passengers == 0) aboard = 0f;
            Passengers += boarded;

            if (Passengers >= settings.trainCapacity || station.Waiting == 0) atStation = false;
        }
    }
}
