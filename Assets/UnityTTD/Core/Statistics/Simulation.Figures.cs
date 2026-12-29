using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>What a station takes off vehicles: passengers, and which cargoes.</summary>
    public sealed class StationAcceptance
    {
        public bool Passengers;
        /// <summary>The ids of the cargoes, in the order the content lists them.</summary>
        public List<string> Cargo = new List<string>();
    }

    /// <summary>The figures the town, station and industry windows and their graphs show.</summary>
    public partial class Simulation
    {
        private void CountMailMade(CargoType type)
        {
            if (type.id != Mail) return;
            foreach (var town in Towns) town.Figures.Add(Town.MailMade, type.perHouse * town.MailWeight / 256f);
        }

        private void CountMailCarried(TileCoord house, CargoType type, int amountIn256ths)
        {
            if (type.id == Mail) NearestTown(house).Figures.Add(Town.MailCarried, amountIn256ths / 256f);
        }

        /// <summary>Ends a month of the figures towns and stations keep. Industries end their own.</summary>
        private void CloseFigures()
        {
            foreach (var town in Towns) town.Figures.Close();
            foreach (var station in Stations) station.CloseMonth();
            foreach (var station in Cargo.Stations)
            {
                if (station.IsFirst) station.CloseMonth();
            }
            CloseFlows();
        }

        /// <summary>The cargo side of the station or truck stop on a tile, or null where only people go.</summary>
        public CargoStation CargoStationOn(TileCoord tile)
        {
            var station = StationAt(tile);
            if (station is RailStation rail) return rail.Cargo;
            if (station is HubStation hub) return hub.Cargo;
            return TruckStopAt(tile)?.Cargo;
        }

        /// <summary>What can be delivered for good at the station or truck stop on a tile.</summary>
        public StationAcceptance AcceptedAt(TileCoord tile)
        {
            var found = new StationAcceptance();
            var station = StationAt(tile);
            if (station != null)
            {
                foreach (var part in Parts())
                {
                    if (!part.SameStationAs(station)) continue;
                    part.Catchment(Settings, out int lowX, out int lowY, out int highX, out int highY);
                    for (int y = lowY; y <= highY && !found.Passengers; y++)
                    {
                        for (int x = lowX; x <= highX && !found.Passengers; x++)
                        {
                            var at = new TileCoord(x, y);
                            found.Passengers = Map.Contains(at) && Map[at] == TileType.House;
                        }
                    }
                }
            }
            var cargo = CargoStationOn(tile);
            if (cargo == null) return found;
            foreach (var type in Cargo.Content.cargo)
            {
                if (Cargo.Accepts(cargo, type.id)) found.Cargo.Add(type.id);
            }
            return found;
        }

        /// <summary>Whether a station near the town has been visited lately, as its growth counts them.</summary>
        public int StationsInUse(Town town)
        {
            int active = 0;
            foreach (var used in StationsNear(town))
            {
                if (used) active++;
            }
            return active;
        }
    }
}
