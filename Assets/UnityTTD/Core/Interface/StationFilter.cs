using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>What a station offers, as the station list sorts them into.</summary>
    [Flags]
    public enum Facilities { None = 0, Train = 1, TruckStop = 2, BusStop = 4, Airport = 8, Dock = 16, All = 31 }

    /// <summary>
    /// Which stations the list shows: those with any of the facilities picked, and with a rating
    /// for any of the cargoes picked. A station with no rating at all has a choice of its own.
    /// </summary>
    public sealed class StationFilter
    {
        /// <summary>People, who are not one of the cargoes.</summary>
        public const string People = "people";

        public Facilities Facilities = Facilities.All;
        /// <summary>Cargo ids left out; all the others are wanted.</summary>
        public readonly HashSet<string> Without = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>Whether stations that are rated for nothing yet are shown.</summary>
        public bool Unrated = true;

        public bool Matches(Facilities has, ICollection<string> rated)
        {
            if ((has & Facilities) == Facilities.None) return false;
            if (rated.Count == 0) return Unrated;
            foreach (var cargo in rated)
            {
                if (!Without.Contains(cargo)) return true;
            }
            return false;
        }
    }

    public partial class Simulation
    {
        /// <summary>What the station on a tile offers and is rated for, over all of its parts.</summary>
        public (Facilities Has, List<string> Rated) StationOffers(TileCoord tile)
        {
            var station = StationOn(tile);
            var cargo = station != null ? CargoOf(station) : TruckStopAt(tile)?.Cargo;
            var parts = new List<Station>();
            var cargos = new List<CargoStation>();
            Gather(station, cargo, parts, cargos);

            var has = Facilities.None;
            var rated = new List<string>();
            foreach (var part in parts)
            {
                has |= part is RailStation ? Facilities.Train : part is Dock ? Facilities.Dock : part is Airport ? Facilities.Airport : Facilities.BusStop;
                if (part.Served && !rated.Contains(StationFilter.People)) rated.Add(StationFilter.People);
            }
            foreach (var stop in truckStops)
            {
                if (cargos.Contains(stop.Cargo)) has |= Facilities.TruckStop;
            }
            foreach (var side in cargos)
            {
                foreach (var id in side.ServedCargo)
                {
                    if (!rated.Contains(id)) rated.Add(id);
                }
            }
            return (has, rated);
        }
    }
}
