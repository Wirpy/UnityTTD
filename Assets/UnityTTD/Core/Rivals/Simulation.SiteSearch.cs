using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Where computer companies look for room to build.</summary>
    public partial class Simulation
    {
        /// <summary>Maps up to this many tiles are searched tile by tile.</summary>
        private const int SearchWholeMapUpTo = 256 * 256;

        /// <summary>A rectangle of tiles, edges included. It may reach past the map.</summary>
        private readonly struct SearchArea
        {
            public readonly int LowX, LowY, HighX, HighY;

            public SearchArea(int lowX, int lowY, int highX, int highY)
            {
                LowX = lowX;
                LowY = lowY;
                HighX = highX;
                HighY = highY;
            }

            public static SearchArea Around(TileCoord centre, int reach) =>
                new SearchArea(centre.X - reach, centre.Y - reach, centre.X + reach, centre.Y + reach);

            public static SearchArea Around(Industry industry, int reach)
            {
                int lowX = int.MaxValue, lowY = int.MaxValue, highX = int.MinValue, highY = int.MinValue;
                foreach (var cell in industry.Cells)
                {
                    lowX = Math.Min(lowX, cell.X);
                    lowY = Math.Min(lowY, cell.Y);
                    highX = Math.Max(highX, cell.X);
                    highY = Math.Max(highY, cell.Y);
                }
                return new SearchArea(lowX - reach, lowY - reach, highX + reach, highY + reach);
            }
        }

        /// <summary>How many places to deliver to a route is planned towards, on a large map.</summary>
        private const int MostDestinations = 4;
        /// <summary>How far from the middle of a town its houses are looked for.</summary>
        private const int TownHousesReach = 12;

        /// <summary>
        /// Where to look for somewhere to take a cargo: on a large map, around the industries and
        /// towns nearest to where it comes from. Null on a smaller map, which is searched whole.
        /// </summary>
        private List<SearchArea> Destinations(Industry source, string cargo, int reach, int shortest)
        {
            if (Map.Area <= SearchWholeMapUpTo) return null;
            var home = source.Cells[0];
            // The nearest first. Places equally far keep the map's order, so every computer agrees.
            var nearest = new List<(int apart, SearchArea area)>(MostDestinations + 1);
            void Offer(TileCoord at, SearchArea area)
            {
                int apart = home.ManhattanDistance(at);
                if (apart < shortest || source.Within(at, reach * 2)) return;
                int i = nearest.Count;
                while (i > 0 && nearest[i - 1].apart > apart) i--;
                if (i == MostDestinations) return;
                nearest.Insert(i, (apart, area));
                if (nearest.Count > MostDestinations) nearest.RemoveAt(MostDestinations);
            }
            foreach (var industry in Cargo.Industries)
            {
                if (industry.Accepts(cargo)) Offer(industry.Cells[0], SearchArea.Around(industry, reach));
            }
            if ((Cargo.Content.Cargo(cargo)?.townHousesNeeded ?? 0) > 0)
            {
                foreach (var town in Towns) Offer(town.Centre, SearchArea.Around(town.Centre, TownHousesReach));
            }
            var areas = new List<SearchArea>(nearest.Count);
            foreach (var found in nearest) areas.Add(found.area);
            return areas;
        }

        /// <summary>
        /// The tiles worth looking at for a stop or platform near somewhere, row by row from south
        /// to north. A small map is searched whole. On a large one only the places in
        /// <paramref name="areas"/> are tried, which must take in all that <paramref name="near"/>
        /// could agree to and matter. Stops reach at least a catchment's width around whatever they
        /// serve, so trying one tile in each square of that width finds them all.
        /// </summary>
        private IEnumerable<TileCoord> SiteSearchTiles(Predicate<TileCoord> near, List<SearchArea> areas)
        {
            if (Map.Area <= SearchWholeMapUpTo)
            {
                for (int y = 0; y < Map.Height; y++)
                {
                    for (int x = 0; x < Map.Width; x++) yield return new TileCoord(x, y);
                }
                yield break;
            }

            int step = Math.Max(1, Math.Min(Settings.stopCatchmentTiles, Settings.stationCatchmentTiles) * 2 + 1);
            int margin = step + RivalPlatformLength;
            int First(int low) => step / 2 + (Math.Max(0, low - step / 2) + step - 1) / step * step;
            var tried = new HashSet<int>();
            var wanted = new HashSet<int>();
            foreach (var area in areas)
            {
                for (int y = First(area.LowY); y <= Math.Min(Map.Height - 1, area.HighY); y += step)
                {
                    for (int x = First(area.LowX); x <= Math.Min(Map.Width - 1, area.HighX); x += step)
                    {
                        if (!tried.Add(y * Map.Width + x) || !near(new TileCoord(x, y))) continue;
                        for (int ty = Math.Max(0, y - margin); ty <= Math.Min(Map.Height - 1, y + margin); ty++)
                        {
                            for (int tx = Math.Max(0, x - margin); tx <= Math.Min(Map.Width - 1, x + margin); tx++) wanted.Add(ty * Map.Width + tx);
                        }
                    }
                }
            }
            var ordered = new List<int>(wanted);
            ordered.Sort();
            foreach (int i in ordered) yield return new TileCoord(i % Map.Width, i / Map.Width);
        }
    }
}
