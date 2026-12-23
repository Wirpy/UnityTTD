using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Fills up at one truck stop, delivers at the other and comes back empty.</summary>
    public class Truck : RoadVehicle
    {
        private readonly CargoNetwork cargo;

        public TruckStop From { get; }
        public TruckStop To { get; }
        public string CargoId { get; }
        public int Load { get; private set; }

        public Truck(List<TileCoord> route, TruckStop from, TruckStop to, string cargoId, CargoNetwork cargo) : base(route)
        {
            From = from;
            To = to;
            CargoId = cargoId;
            this.cargo = cargo;
        }

        protected override float TilesPerSecond(GameSettings settings) => settings.truckTilesPerSecond;
        protected override float LoadSeconds(GameSettings settings) => settings.truckLoadSeconds;

        protected override bool ReadyToLeave(GameSettings settings)
        {
            Load += cargo.Take(From.Tile, settings.stopCatchmentTiles, CargoId, settings.truckCapacity - Load);
            return Load >= settings.truckCapacity;
        }

        protected override float Arrive(bool atFarEnd, GameSettings settings)
        {
            if (!atFarEnd) return 0f;
            int delivered = cargo.Deliver(To.Tile, settings.stopCatchmentTiles, CargoId, Load);
            Load -= delivered;
            return cargo.Payment(CargoId, delivered, From.Tile.ManhattanDistance(To.Tile));
        }
    }
}
