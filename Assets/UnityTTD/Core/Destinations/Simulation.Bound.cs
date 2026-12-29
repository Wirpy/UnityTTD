using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Some of what waits at a station, and where it is going.</summary>
    public readonly struct BoundFor
    {
        public readonly string Place;
        public readonly int Units;

        public BoundFor(string place, int units)
        {
            Place = place;
            Units = units;
        }
    }

    public partial class Simulation
    {
        /// <summary>Everything that waits at a station in use picks where to go.</summary>
        private void StepDestinationDay()
        {
            if (!Settings.passengerDestinations && !Settings.mailDestinations && !Settings.cargoDestinations
                && Settings.valuablesSharing < 2) return;
            // Rivals may have changed orders since this step began.
            routes.Clear();
            if (HasDestinations(Delivery.Passengers))
            {
                foreach (var station in Stations)
                {
                    if (!station.Served) continue;
                    var here = PlaceOf(station);
                    station.ChooseDestinations((List<CargoPacket> waiting, ref float fresh) =>
                        ChooseDestinations(Delivery.Passengers, here, station.Tile, waiting, ref fresh, 0f));
                }
            }
            foreach (var station in Cargo.Stations)
            {
                // Parts built side by side share what waits, so it chooses once, from the whole station.
                if (!station.IsFirst) continue;
                foreach (var cargoId in new List<string>(station.ServedCargo))
                {
                    if (!HasDestinations(cargoId)) continue;
                    station.ChooseDestinations(cargoId, (List<CargoPacket> waiting, ref float fresh, float seconds) =>
                        ChooseDestinations(cargoId, station.Place, station.Place, waiting, ref fresh, seconds));
                }
            }
        }

        /// <summary>Where the people waiting at a station are going, most first.</summary>
        public List<BoundFor> PassengersBoundFor(Station station) => Tally(station.Transfers, Delivery.Passengers);

        /// <summary>Where one kind of cargo waiting at a station is going, most first.</summary>
        public List<BoundFor> CargoBoundFor(CargoStation station, string cargoId) => Tally(station.Transfers(cargoId), cargoId);

        private List<BoundFor> Tally(IReadOnlyList<CargoPacket> waiting, string cargoId)
        {
            var units = new Dictionary<TileCoord, float>();
            var places = new List<TileCoord>();
            foreach (var packet in waiting)
            {
                if (!packet.Bound) continue;
                if (!units.ContainsKey(packet.Destination)) places.Add(packet.Destination);
                units.TryGetValue(packet.Destination, out float had);
                units[packet.Destination] = had + packet.Units;
            }
            places.Sort((a, b) => units[b].CompareTo(units[a]));
            var result = new List<BoundFor>();
            foreach (var place in places)
            {
                if ((int)units[place] > 0) result.Add(new BoundFor(PlaceName(place, cargoId), (int)units[place]));
            }
            return result;
        }

        private static string KindOf(Station station) =>
            station is RailStation ? "station" : station is Dock ? "dock" : station is Airport ? "airport" : "bus stop";

        /// <summary>A station's town, kind and number among its company's stations there.</summary>
        public string StationName(Station station)
        {
            var given = station.CustomName ?? CargoOf(station)?.CustomName;
            if (given != null) return given;
            int number = 0;
            foreach (var other in Stations)
            {
                if (other.Owner != station.Owner || other.Town != station.Town) continue;
                number++;
                if (other.SameStationAs(station)) break;
            }
            return $"{station.Town.Name} {KindOf(station)} {number}";
        }

        public string TruckStopName(TruckStop stop)
        {
            if (stop.Cargo.CustomName != null) return stop.Cargo.CustomName;
            int number = 0;
            foreach (var other in truckStops)
            {
                if (other.Owner != stop.Owner) continue;
                number++;
                if (other == stop) break;
            }
            return $"Truck stop {number}";
        }

        private string PlaceName(TileCoord place, string cargoId)
        {
            foreach (var station in Stations)
            {
                var cargo = station is RailStation rail ? rail.Cargo : (station as HubStation)?.Cargo;
                bool matches = cargoId == Delivery.Passengers ? PlaceOf(station).Equals(place) : cargo != null && cargo.Place.Equals(place);
                if (matches) return StationName(station);
            }
            var stop = TruckStopAt(place);
            return stop != null ? $"{TruckStopName(stop)} by {NearestTown(place).Name}" : NearestTown(place).Name;
        }
    }
}
