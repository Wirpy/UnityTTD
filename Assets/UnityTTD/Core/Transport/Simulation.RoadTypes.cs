using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Which buses and trucks there are, and which can be bought.</summary>
    public partial class Simulation
    {
        public RoadVehicleType RoadType(string name) => Array.Find(Settings.roadVehicles, t => t.name == name);

        /// <summary>
        /// The line of trucks that carries a cargo; null or empty asks for buses. A cargo with no
        /// trucks of its own goes by goods truck.
        /// </summary>
        private string Line(string cargoId)
        {
            if (string.IsNullOrEmpty(cargoId)) return "";
            return Array.Exists(Settings.roadVehicles, t => t.cargo == cargoId) ? cargoId : "goods";
        }

        /// <summary>The buses (no cargo) or the trucks for one cargo that can be bought now, oldest first.</summary>
        public List<RoadVehicleType> RoadTypesOnSale(string cargoId = null) => RoadTypesOnSale(cargoId, acting.Id);

        public List<RoadVehicleType> RoadTypesOnSale(string cargoId, int company)
        {
            var line = Line(cargoId);
            var types = new List<RoadVehicleType>();
            foreach (var type in Settings.roadVehicles)
            {
                if ((type.cargo ?? "") == line && CanBuy(type, company)) types.Add(type);
            }
            return types;
        }

        /// <summary>The newest bus or truck on sale, or null if there is none.</summary>
        public RoadVehicleType NewestRoadType(string cargoId = null) => NewestRoadType(cargoId, acting.Id);

        public RoadVehicleType NewestRoadType(string cargoId, int company)
        {
            RoadVehicleType newest = null;
            foreach (var type in RoadTypesOnSale(cargoId, company))
            {
                if (newest == null || type.year > newest.year) newest = type;
            }
            return newest;
        }

        /// <summary>
        /// The vehicle of a line with this shape, on sale or not, for a vehicle that is given one
        /// without being bought: at the start of a game, after a refit or from an older save.
        /// </summary>
        private RoadVehicleType SameShape(string cargoId, int shape)
        {
            var line = Line(cargoId);
            return Array.Find(Settings.roadVehicles, t => (t.cargo ?? "") == line && t.shape == shape)
                ?? Array.Find(Settings.roadVehicles, t => (t.cargo ?? "") == line)
                ?? (line.Length == 0 ? RoadVehicleType.FirstBus : RoadVehicleType.FirstTruck);
        }

        private CommandResult NoneOnSale(string cargoId)
        {
            var line = Line(cargoId);
            int first = int.MaxValue;
            foreach (var type in Settings.roadVehicles)
            {
                if ((type.cargo ?? "") == line && type.year > Calendar.Date.Year) first = Math.Min(first, type.year);
            }
            var what = line.Length == 0 ? "bus" : $"truck for {Cargo.Content.Cargo(cargoId).name.ToLowerInvariant()}";
            return CommandResult.Fail(first == int.MaxValue ? $"No {what} is on sale." : $"The first {what} goes on sale in {first}.");
        }
    }
}
