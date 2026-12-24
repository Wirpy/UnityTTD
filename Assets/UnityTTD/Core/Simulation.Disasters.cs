using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The disasters of OpenTTD that this game has something to strike with, in the same years.
    /// They happen at once, with a news message and no pictures. Off unless switched on.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>How long a wrecked industry takes to get going again.</summary>
        private const int RebuildingMonths = 6;
        private const int SubsidenceTiles = 30;

        private GameRandom disasterRandom;
        private int daysToDisaster;

        private void StartDisasters()
        {
            disasterRandom = new GameRandom(unchecked(Settings.seed * 131 + 9));
            daysToDisaster = NextDisasterDelay();
        }

        private int NextDisasterDelay() => 730 + disasterRandom.Next(512);

        private void StepDisasterDay()
        {
            if (--daysToDisaster > 0) return;
            daysToDisaster = NextDisasterDelay();
            if (!Settings.disasters) return;

            int year = Calendar.Date.Year;
            var possible = new List<Action>();
            if (year >= 1940 && year < 1970) possible.Add(UfoWrecksARoadVehicle);
            if (year >= 1960 && year < 1990) possible.Add(() => AirRaid("airplane", "A fighter jet has bombed the {0}."));
            if (year >= 1970 && year < 2000) possible.Add(() => AirRaid("helicopter", "A helicopter gunship has attacked the {0}."));
            if (year >= 1950 && year < 1985) possible.Add(MineSubsidence);
            if (possible.Count > 0) possible[disasterRandom.Next(possible.Count)]();
        }

        private void UfoWrecksARoadVehicle()
        {
            int count = buses.Count + trucks.Count;
            if (count == 0) return;
            int pick = disasterRandom.Next(count);
            bool bus = pick < buses.Count;
            if (bus) buses.RemoveAt(pick);
            else trucks.RemoveAt(pick - buses.Count);
            Cargo.Announce($"A small UFO has destroyed a {(bus ? "bus" : "truck")}.");
        }

        private Industry PickIndustry(string disaster)
        {
            var found = new List<Industry>();
            foreach (var industry in Cargo.Industries)
            {
                if (industry.Type.disaster == disaster) found.Add(industry);
            }
            return found.Count == 0 ? null : found[disasterRandom.Next(found.Count)];
        }

        private void AirRaid(string kind, string news)
        {
            var target = PickIndustry(kind);
            if (target == null) return;
            target.Wreck(RebuildingMonths);
            Cargo.Announce(string.Format(news, target.Type.name.ToLowerInvariant()));
        }

        /// <summary>The ground gives way in a line from a mine, taking track and houses with it.</summary>
        private void MineSubsidence()
        {
            var mine = PickIndustry("subsidence");
            if (mine == null) return;
            var direction = Track.Sides[disasterRandom.Next(Track.Sides.Length)];
            var tile = mine.Tile;
            bool houses = false;
            for (int i = 0; i < SubsidenceTiles && Map.Contains(tile); i++, tile = Track.Next(tile, direction))
            {
                if (Map[tile] == TileType.House)
                {
                    var town = NearestTown(tile);
                    Map[tile] = TileType.Grass;
                    town.Houses--;
                    houses = true;
                }
                else if (CanCollapse(tile))
                {
                    Map.SetTrack(tile, TrackPieces.None);
                    Map.SetOwner(tile, Nobody);
                    signals.Remove(tile);
                    if (Map[tile] == TileType.Rail) Map[tile] = TileType.Grass;
                }
                else continue;
                changedTiles.Add(tile);
            }
            if (houses) UpdateHousesInReach();
            Cargo.Announce($"The ground has subsided at the {mine.Type.name.ToLowerInvariant()}.");
        }

        /// <summary>Plain track with no train on it. Stations, curves and bridges hold.</summary>
        private bool CanCollapse(TileCoord tile) =>
            Map.TrackAt(tile) != TrackPieces.None && Map.SpanAt(tile) == null && RailStationAt(tile) == null
            && !Map.HasTram(tile) && !IsDepot(tile) && !OnCurve(tile) && !trains.Exists(t => t.Uses(tile));
    }
}
