using System;

namespace UnityTTD.Core
{
    // A sea that covers a chosen share of the map.
    internal static partial class MapGenerator
    {
        /// <summary>
        /// Makes water of the given percentage of the map before anything else is on it. The sea
        /// grows in from the water edges, and with none the water lies in lakes. The two starting
        /// towns and a neck of land between them always stay dry.
        /// </summary>
        public static void AddSeaByLevel(GameMap map, int seed, int percent, int edges, TileCoord west, TileCoord east)
        {
            percent = Math.Max(0, Math.Min(90, percent));
            var random = new Random(unchecked(seed * 79 + 19));
            int spacing = Math.Max(8, Math.Min(48, map.ShorterSide / 8));
            var noise = ValueNoise(random, map.Width, map.Height, spacing);
            AddNoise(noise, ValueNoise(random, map.Width, map.Height, Math.Max(3, spacing / 4)), 0.4);

            // The lower a tile scores, the sooner it is under water.
            var score = new float[map.Area];
            var open = new float[map.Area];
            int free = 0;
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    double value = noise[x, y];
                    if (edges != 0)
                    {
                        int away = int.MaxValue;
                        if ((edges & 1) != 0) away = Math.Min(away, y);
                        if ((edges & 2) != 0) away = Math.Min(away, x);
                        if ((edges & 4) != 0) away = Math.Min(away, map.Width - 1 - x);
                        if ((edges & 8) != 0) away = Math.Min(away, map.Height - 1 - y);
                        // As in OpenTTD, a water edge is water all the way along.
                        value = away < 2 ? -1 : value * 0.2 + away / (double)map.ShorterSide;
                    }

                    var tile = new TileCoord(x, y);
                    // The neck of land runs east from the first town, then north or south to the second.
                    int neck = Math.Min(
                        Math.Max(Math.Max(0, Math.Max(west.X - x, x - east.X)), Math.Abs(y - west.Y)),
                        Math.Max(Math.Abs(x - east.X), Math.Max(0, Math.Max(Math.Min(west.Y, east.Y) - y, y - Math.Max(west.Y, east.Y)))));
                    value += Math.Max(0, 1 - neck / 8.0);

                    int index = y * map.Width + x;
                    bool dry = neck <= 1 || Apart(tile, west) <= TownReach + 2 || Apart(tile, east) <= TownReach + 2;
                    score[index] = dry ? float.MaxValue : (float)value;
                    if (!dry) open[free++] = (float)value;
                }
            }

            int wanted = Math.Min(free, (int)((long)map.Area * percent / 100));
            if (wanted <= 0) return;
            Array.Sort(open, 0, free);
            float level = open[wanted - 1];
            for (int i = 0; i < score.Length; i++)
            {
                if (score[i] <= level) map[new TileCoord(i % map.Width, i / map.Width)] = TileType.Water;
            }
        }
    }
}
