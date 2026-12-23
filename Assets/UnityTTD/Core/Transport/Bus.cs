using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Carries passengers back and forth between two bus stops.</summary>
    public class Bus : RoadVehicle
    {
        private readonly BusStop first;
        private readonly BusStop last;

        public BusStop From => first;
        public BusStop To => last;
        public int Passengers { get; private set; }

        public Bus(List<TileCoord> route, BusStop first, BusStop last, int capacity) : base(route)
        {
            this.first = first;
            this.last = last;
            Passengers = first.Board(capacity);
        }

        protected override float TilesPerSecond(GameSettings settings) => settings.busTilesPerSecond;
        protected override float LoadSeconds(GameSettings settings) => settings.busLoadSeconds;

        protected override float Arrive(bool atFarEnd, GameSettings settings)
        {
            var arrived = atFarEnd ? last : first;
            float fare = Passengers * first.Tile.ManhattanDistance(last.Tile) * settings.farePerPassengerPerTile;
            Passengers = arrived.Board(settings.busCapacity);
            return fare;
        }
    }
}
