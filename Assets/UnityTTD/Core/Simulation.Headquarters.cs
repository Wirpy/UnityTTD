using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The people who work at a headquarters. As in OpenTTD they are a few passengers and some
    /// mail, more the grander the building, and stations nearby can deliver to it.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>By level, what a headquarters sends in a month.</summary>
        private static readonly float[] HeadquartersPassengers = { 1.6f, 2.2f, 2.8f, 4.3f, 13f };
        private static readonly float[] HeadquartersMail = { 1.2f, 1.6f, 2.2f, 3.3f, 8.9f };

        private float MonthSeconds => 30f * Settings.daySeconds;

        private void ConnectHeadquarters()
        {
            Cargo.Headquarters = HeadquartersMailings;
            Cargo.HeadquartersAccepts = HeadquartersAcceptance;
        }

        private IEnumerable<(TileCoord Corner, int Mail)> HeadquartersMailings()
        {
            foreach (var company in companies)
            {
                if (!company.Headquarters.HasValue) continue;
                float units = HeadquartersMail[company.HeadquartersLevel] * CargoNetwork.ProductionSeconds / MonthSeconds;
                yield return (company.Headquarters.Value, (int)(units * 256f));
            }
        }

        /// <summary>
        /// In eighths of what a station needs, for one of the four tiles. OpenTTD counts levels
        /// from 1: passengers as the level, mail as half of it.
        /// </summary>
        private int HeadquartersAcceptance(TileCoord tile, string cargoId)
        {
            if (cargoId != "mail" || !Map.Contains(tile) || Map[tile] != TileType.Headquarters) return 0;
            var owner = companies.Find(c => c.Headquarters.HasValue && Covers(c.Headquarters.Value, tile));
            return owner == null ? 0 : Math.Max(1, (owner.HeadquartersLevel + 1) / 2);
        }

        private void GenerateHeadquartersPassengers(float seconds)
        {
            foreach (var company in companies)
            {
                if (!company.Headquarters.HasValue) continue;
                var corner = company.Headquarters.Value;
                var town = NearestTown(corner);
                var inReach = new List<Station>();
                int best = 0, total = 0;
                foreach (var part in Parts())
                {
                    if (!part.Served || !town.MaySendTo(part.Owner) || inReach.Exists(part.SameStationAs)) continue;
                    bool reaches = false;
                    foreach (var tile in HeadquartersTiles(corner)) reaches |= part.Reaches(tile, Settings);
                    if (!reaches) continue;
                    inReach.Add(part);
                    best = Math.Max(best, part.Rating);
                    total += part.Rating;
                }
                if (total == 0) continue;

                float travelling = HeadquartersPassengers[company.HeadquartersLevel] / MonthSeconds * seconds * best / StationRating.Maximum;
                if (Economy.InRecession) travelling /= 2f;
                foreach (var part in inReach) part.Generate(travelling * part.Rating / total, Settings.maxWaitingPassengers);
            }
        }
    }
}
