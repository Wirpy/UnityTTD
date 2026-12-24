using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Where computer companies look for room to build.</summary>
    public partial class Simulation
    {
        /// <summary>Maps up to this many tiles are searched tile by tile.</summary>
        private const int SearchWholeMapUpTo = 256 * 256;

        /// <summary>
        /// The tiles worth looking at for a stop or platform near somewhere, row by row from south
        /// to north. On a large map that is those around the places <paramref name="near"/> agrees
        /// to. Stops reach at least a catchment's width around whatever they serve, so trying one
        /// tile in each square of that width finds them all.
        /// </summary>
        private IEnumerable<TileCoord> SiteSearchTiles(Predicate<TileCoord> near)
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
            var wanted = new bool[Map.Area];
            for (int y = step / 2; y < Map.Height; y += step)
            {
                for (int x = step / 2; x < Map.Width; x += step)
                {
                    if (!near(new TileCoord(x, y))) continue;
                    for (int ty = Math.Max(0, y - margin); ty <= Math.Min(Map.Height - 1, y + margin); ty++)
                    {
                        for (int tx = Math.Max(0, x - margin); tx <= Math.Min(Map.Width - 1, x + margin); tx++) wanted[ty * Map.Width + tx] = true;
                    }
                }
            }
            for (int i = 0; i < wanted.Length; i++)
            {
                if (wanted[i]) yield return new TileCoord(i % Map.Width, i / Map.Width);
            }
        }
    }
}
