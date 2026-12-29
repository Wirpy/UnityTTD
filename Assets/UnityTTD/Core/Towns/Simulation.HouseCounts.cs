using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Who lives where, and which stations they can walk to. A large map has some hundred thousand
    /// houses, too many to count afresh each time a town puts one up, so only the houses that
    /// changed are counted again. All of them are counted when the stations or towns change.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>One house tile as last counted.</summary>
        private sealed class HouseCount
        {
            public Town Town;
            /// <summary>Whether people have moved in. Until then the rest is zero.</summary>
            public bool Finished;
            public int Population;
            /// <summary>Mail sent, in hundredths, so that sums do not depend on the order of adding.</summary>
            public int Mail;
            /// <summary>The stations within reach, or null.</summary>
            public List<Station> InReach;
        }

        private sealed class TownTotals
        {
            public int Population, Mail;
            /// <summary>Every house tile of the town, finished or not, row by row from south to north.</summary>
            public readonly SortedSet<int> Tiles = new SortedSet<int>();
        }

        private readonly Dictionary<int, HouseCount> houseCounts = new Dictionary<int, HouseCount>();
        /// <summary>The houses with a station in reach, in the order of their tiles.</summary>
        private readonly SortedList<int, HouseCount> housesInReach = new SortedList<int, HouseCount>();
        private readonly Dictionary<Town, TownTotals> townTotals = new Dictionary<Town, TownTotals>();
        /// <summary>Which stations could reach each square of the map.</summary>
        private readonly Dictionary<int, List<Station>> stationSquares = new Dictionary<int, List<Station>>();
        /// <summary>What the stations and towns were when all houses were last counted.</summary>
        private int countedFor;

        /// <summary>Counts every house afresh.</summary>
        private void UpdateHousesInReach()
        {
            houseCounts.Clear();
            housesInReach.Clear();
            townTotals.Clear();
            stationSquares.Clear();
            Map.changedHouses.Clear();
            countedFor = StationsAndTowns();
            foreach (var town in Towns)
            {
                town.Population = 0;
                town.TravelWeight = town.MailWeight = 0f;
                townTotals.Add(town, new TownTotals());
            }
            // So that a house need not be checked against every station there is. Each list keeps
            // the stations' order.
            foreach (var part in Parts())
            {
                part.Catchment(Settings, out int lowX, out int lowY, out int highX, out int highY);
                for (int y = Math.Max(0, lowY) / HouseSquare; y <= Math.Min(Map.Height - 1, highY) / HouseSquare; y++)
                {
                    for (int x = Math.Max(0, lowX) / HouseSquare; x <= Math.Min(Map.Width - 1, highX) / HouseSquare; x++)
                    {
                        if (!stationSquares.TryGetValue(y * Map.Width + x, out var list)) stationSquares.Add(y * Map.Width + x, list = new List<Station>());
                        list.Add(part);
                    }
                }
            }
            foreach (var house in Map.HouseTiles) CountHouse(house.Y * Map.Width + house.X);
        }

        /// <summary>Counts again the houses that came, went or changed since the last count.</summary>
        private void CountChangedHouses()
        {
            if (StationsAndTowns() != countedFor)
            {
                UpdateHousesInReach();
                return;
            }
            foreach (int index in Map.changedHouses) CountHouse(index);
            Map.changedHouses.Clear();
        }

        private int StationsAndTowns()
        {
            unchecked
            {
                int mix = Towns.Count;
                foreach (var part in Parts())
                {
                    part.Catchment(Settings, out int lowX, out int lowY, out int highX, out int highY);
                    mix = mix * 31 + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(part.Whole);
                    mix = mix * 31 + lowX;
                    mix = mix * 31 + lowY;
                    mix = mix * 31 + highX;
                    mix = mix * 31 + highY;
                }
                return mix;
            }
        }

        /// <summary>Takes out what was counted for this tile before, and counts what is there now.</summary>
        private void CountHouse(int index)
        {
            var tile = new TileCoord(index % Map.Width, index / Map.Width);
            TownTotals totals;
            if (houseCounts.TryGetValue(index, out var count))
            {
                totals = townTotals[count.Town];
                totals.Population -= count.Population;
                totals.Mail -= count.Mail;
                if (count.InReach != null) housesInReach.Remove(index);
                if (Map[tile] != TileType.House)
                {
                    totals.Tiles.Remove(index);
                    houseCounts.Remove(index);
                    Publish(count.Town, totals);
                    return;
                }
                count.Finished = false;
                count.Population = count.Mail = 0;
                count.InReach = null;
            }
            else
            {
                if (Map[tile] != TileType.House) return;
                houseCounts.Add(index, count = new HouseCount { Town = NearestTown(tile) });
                totals = townTotals[count.Town];
                totals.Tiles.Add(index);
            }

            if (Map.IsFinishedHouse(tile))
            {
                var type = HouseOn(tile);
                count.Finished = true;
                count.Population = type.Population;
                count.Mail = (int)Math.Round(type.Mail * 100);
                totals.Population += count.Population;
                totals.Mail += count.Mail;
                if (stationSquares.TryGetValue(tile.Y / HouseSquare * Map.Width + tile.X / HouseSquare, out var parts))
                {
                    List<Station> inReach = null;
                    foreach (var part in parts)
                    {
                        if (!part.Reaches(tile, Settings) || inReach != null && inReach.Exists(part.SameStationAs)) continue;
                        (inReach ?? (inReach = new List<Station>())).Add(part);
                    }
                    if (inReach != null)
                    {
                        count.InReach = inReach;
                        housesInReach.Add(index, count);
                    }
                }
            }
            Publish(count.Town, totals);
        }

        private static void Publish(Town town, TownTotals totals)
        {
            town.Population = totals.Population;
            town.TravelWeight = totals.Population / (float)HouseType.UsualPopulation;
            town.MailWeight = totals.Mail / 100f;
        }

        /// <summary>The town's house tiles, finished or not, in the order of the map.</summary>
        private IEnumerable<int> HousesOf(Town town)
        {
            CountChangedHouses();
            return townTotals[town].Tiles;
        }
    }
}
