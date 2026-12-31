using System.Collections.Generic;

namespace UnityTTD.Core
{
    public partial class Simulation
    {
        /// <summary>
        /// The names of all stations and truck stops, for showing many at once. Asking
        /// <see cref="StationName"/> for each goes through them all again every time; this numbers
        /// them in one pass. It holds for the moment it was made: make another after anything changes.
        /// </summary>
        public StationNames NameStations() => new StationNames(this);

        public sealed class StationNames
        {
            private readonly Dictionary<object, (int Owner, Town Town, int Number)> stations = new Dictionary<object, (int, Town, int)>();
            private readonly Dictionary<(int, Town), int> counts = new Dictionary<(int, Town), int>();
            private readonly Dictionary<TruckStop, int> lorries = new Dictionary<TruckStop, int>();

            internal StationNames(Simulation game)
            {
                foreach (var station in game.Stations)
                {
                    var key = (station.Owner, station.Town);
                    counts.TryGetValue(key, out int number);
                    counts[key] = ++number;
                    stations.Add(station.Whole, (station.Owner, station.Town, number));
                }
                var owned = new Dictionary<int, int>();
                foreach (var stop in game.truckStops)
                {
                    owned.TryGetValue(stop.Owner, out int number);
                    owned[stop.Owner] = ++number;
                    lorries[stop] = number;
                }
            }

            /// <summary>The same as <see cref="StationName"/>.</summary>
            public string Of(Station station)
            {
                var given = station.CustomName ?? CargoOf(station)?.CustomName;
                if (given != null) return given;
                // A part that differs from the rest of its station in town or owner is counted after all of its own.
                int number;
                if (stations.TryGetValue(station.Whole, out var whole) && whole.Owner == station.Owner && whole.Town == station.Town)
                    number = whole.Number;
                else counts.TryGetValue((station.Owner, station.Town), out number);
                return $"{station.Town.Name} {KindOf(station)} {number}";
            }

            /// <summary>The same as <see cref="TruckStopName"/>.</summary>
            public string Of(TruckStop stop)
            {
                if (stop.Cargo.CustomName != null) return stop.Cargo.CustomName;
                lorries.TryGetValue(stop, out int number);
                return $"Truck stop {number}";
            }
        }
    }
}
