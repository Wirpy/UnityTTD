using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    // The towns of a new map beyond the first two.
    internal static partial class MapGenerator
    {
        /// <summary>No two towns are closer than this, counting along the grid.</summary>
        private const int TownSpacing = 16;

        // By the townNumber setting: towns on a 256 by 256 map, as OpenTTD has them, and what
        // our smaller maps get on top so that they are not left nearly empty.
        private static readonly int[] TownsPerStandardMap = { 5, 11, 23, 46 };
        private static readonly int[] ExtraTowns = { 0, 1, 2, 4 };

        /// <summary>How many towns to aim for. It grows with the map's area and varies a little with the map number.</summary>
        public static int TownCount(int mapArea, int townNumber, Random random)
        {
            if (townNumber < 0) return 2;
            int number = Math.Min(TownsPerStandardMap.Length - 1, townNumber);
            int scaled = (int)(((long)TownsPerStandardMap[number] * mapArea + 65535) / 65536);
            return Math.Max(2, scaled + ExtraTowns[number] + random.Next(3));
        }

        /// <summary>
        /// Scatters more towns over dry open ground until there are enough or no room is left.
        /// With level set the land is a heightmap's, and each site is levelled first. With a peak
        /// it is land with ranges of about that height, and the towns keep to its lower half.
        /// </summary>
        public static void AddMoreTowns(GameMap map, GameSettings settings, List<Town> towns, bool level, int peak = 0)
        {
            // Its own random numbers, so that the first two towns and the trees stay as they were.
            var random = new Random(unchecked(settings.seed * 97 + 29));
            int count = settings.townCount > 0 ? Math.Max(2, settings.townCount) : TownCount(map.Area, settings.townNumber, random);
            // Room for the streets and a tile to spare at the edge of the map.
            int margin = TownReach + 2;
            while (towns.Count < count)
            {
                TileCoord? site = null;
                for (int attempt = 0; attempt < 2000 && site == null; attempt++)
                {
                    var centre = new TileCoord(random.Next(margin, map.Width - margin), random.Next(margin, map.Height - margin));
                    if (towns.Exists(t => t.Centre.ManhattanDistance(centre) < TownSpacing) || !IsDry(map, centre)) continue;
                    if (level && !TryLevelBeside(map, centre, towns)) continue;
                    if (peak > 0 && !TryLevelNear(map, centre, Math.Max(2, peak / 2))) continue;
                    site = centre;
                }
                if (site == null) return;
                string name = TownNames.Pick(towns, random.Next, settings.townNames);
                towns.Add(AddTown(map, random, name, site.Value, settings.housesPerTown));
            }
        }

        /// <summary>Levels a town site, unless that would move the ground under another town.</summary>
        private static bool TryLevelBeside(GameMap map, TileCoord site, List<Town> towns)
        {
            int height = SiteLevel(map, site);
            foreach (var town in towns)
            {
                int between = Apart(site, town.Centre) - (2 * TownReach + 1);
                if (Math.Abs(height - map.TileHeight(town.Centre)) > between) return false;
            }
            LevelAround(map, site, height);
            return true;
        }
    }
}
