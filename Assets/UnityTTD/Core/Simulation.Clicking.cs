using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>What clicking a tile of the map opens.</summary>
    public enum ClickKind { Nothing, Station, TruckStop, Depot, Industry, Headquarters }

    public enum DepotKind { Rail, Road, Tram, Ship, Hangar }

    public partial class Simulation
    {
        /// <summary>
        /// What is on a tile that has a window of its own. As in OpenTTD, a depot or hangar opens as
        /// a depot, and open ground, road, track and houses open nothing: a town is opened by its name.
        /// </summary>
        public ClickKind ClickKindAt(TileCoord tile)
        {
            if (!Map.Contains(tile)) return ClickKind.Nothing;
            if (DepotKindAt(tile).HasValue) return ClickKind.Depot;
            if (StationAt(tile) != null) return ClickKind.Station;
            if (TruckStopAt(tile) != null) return ClickKind.TruckStop;
            if (Map[tile] == TileType.Industry && Cargo.At(tile) != null) return ClickKind.Industry;
            return Map[tile] == TileType.Headquarters ? ClickKind.Headquarters : ClickKind.Nothing;
        }

        /// <summary>The bus stop, train station, dock or airport on a tile, or null.</summary>
        public Station StationAt(TileCoord tile) =>
            (Station)StopAt(tile) ?? (Station)RailStationAt(tile) ?? (Station)DockAt(tile) ?? AirportAt(tile);

        public DepotKind? DepotKindAt(TileCoord tile)
        {
            if (IsDepot(tile)) return DepotKind.Rail;
            if (Map[tile] == TileType.RoadDepot) return DepotKind.Road;
            if (Map[tile] == TileType.TramDepot) return DepotKind.Tram;
            if (Map[tile] == TileType.ShipDepot) return DepotKind.Ship;

            // The hangar is one corner of an airport; the rest of it is the station.
            var airport = AirportAt(tile);
            if (airport == null || airport.Type.HelicoptersOnly) return null;
            airport.Hangar(out var x, out var y);
            return tile.Equals(new TileCoord((int)x, (int)y)) ? DepotKind.Hangar : (DepotKind?)null;
        }

        /// <summary>The company a depot or hangar belongs to.</summary>
        public int DepotOwner(TileCoord tile) => AirportAt(tile)?.Owner ?? Map.OwnerAt(tile);

        /// <summary>The vehicles standing inside the depot or hangar on a tile.</summary>
        public List<IVehicle> VehiclesInDepot(TileCoord tile)
        {
            var inside = new List<IVehicle>();
            var kind = DepotKindAt(tile);
            if (!kind.HasValue) return inside;
            foreach (var vehicle in Vehicles)
            {
                if (vehicle is Train train)
                {
                    if (kind == DepotKind.Rail && train.State == TrainState.InDepot && train.Depot.Equals(tile)) inside.Add(train);
                }
                else if (vehicle is Craft craft)
                {
                    if (craft.State != CraftState.InDepot) continue;
                    bool here = craft is Ship ? kind == DepotKind.Ship && craft.Depot.Equals(tile)
                        : kind == DepotKind.Hangar && AirportAt(craft.Depot) == AirportAt(tile);
                    if (here) inside.Add(craft);
                }
                else if (vehicle is RoadVehicle road && road.IsInDepot)
                {
                    road.GetSegment(out var from, out var to, out var fraction);
                    if ((fraction < 0.5f ? from : to).Equals(tile)) inside.Add(road);
                }
            }
            return inside;
        }
    }
}
