using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityTTD.Core
{
    // Wild open ground of a natural landscape: bogs where water gathers, and heath on dry slopes.
    internal static partial class MapGenerator
    {
        /// <summary>By the setting: how much of the open grass each of the two is to cover.</summary>
        private static readonly double[] MoorShares = { 0, 0.02, 0.045, 0.08 };
        /// <summary>How far from water the ground is still wet.</summary>
        private const int WetReach = 10;
        /// <summary>How many tiles round a flat one are looked at to tell a ledge on a hillside.</summary>
        private const int LedgeReach = 3;

        /// <summary>
        /// Lays bogs on low flat grass, mostly near water and never on the side of a hill, and heath on hills and slopes below the
        /// given height. Call it when everything else is in place: it changes only open grass.
        /// </summary>
        public static void AddBogsAndHeath(GameMap map, int seed, int bogs, int heaths, int below)
        {
            double bogShare = MoorShares[Level(bogs)], heathShare = MoorShares[Level(heaths)];
            if (bogShare <= 0 && heathShare <= 0) return;
            var water = new List<int>();
            for (int index = 0; index < map.Area; index++)
            {
                if (map[new TileCoord(index % map.Width, index / map.Width)] == TileType.Water) water.Add(index);
            }
            var toWater = StepsFrom(map, water);
            double cell = Math.Max(10, Math.Min(40, map.ShorterSide / 16.0));
            Noise damp = new Noise(unchecked(seed * 251 + 107), cell), dry = new Noise(unchecked(seed * 257 + 109), cell),
                edge = new Noise(unchecked(seed * 263 + 113), 5);

            // The higher a tile scores, the sooner it is covered. Below 0 it never is.
            var bog = new float[map.Area];
            var heath = new float[map.Area];
            int grass = 0;
            // On a small arctic map the snow starts low, and heath has to make do with what is below it.
            int hills = Math.Max(1, Math.Min(3, below - 1));
            // Each tile is scored by itself, so the rows are shared between the processors.
            Parallel.For(0, map.Height, () => 0, (row, _, counted) =>
            {
                for (int index = row * map.Width; index < (row + 1) * map.Width; index++)
                {
                    var tile = new TileCoord(index % map.Width, index / map.Width);
                    bog[index] = heath[index] = -1;
                    if (map[tile] != TileType.Grass || map.CoverAt(tile) != GroundCover.None || map.UnderBridge(tile)) continue;
                    counted++;
                    int height = map.TileHeight(tile);
                    if (height >= below) continue;
                    double ragged = 0.25 * edge.At(tile.X, tile.Y);
                    int steps = toWater[index];
                    double wet = steps < 0 ? 0 : Math.Max(0, 1 - steps / (double)WetReach);
                    if (map.IsFlat(tile) && !OnHillside(map, tile)) bog[index] = (float)(damp.At(tile.X, tile.Y) + ragged + 0.35 * wet);
                    if (height >= hills) heath[index] = (float)(dry.At(tile.X, tile.Y) + ragged + (map.IsFlat(tile) ? 0 : 0.1));
                }
                return counted;
            }, counted => Interlocked.Add(ref grass, counted));
            CoverBest(map, bog, (int)(grass * bogShare), GroundCover.Bog);
            CoverBest(map, heath, (int)(grass * heathShare), GroundCover.Heath);
            CloseHoles(map);
        }

        /// <summary>
        /// Whether a flat tile is a ledge on a slope: the land close by goes both higher and lower
        /// than it. A hill's top has only lower land by it, and a valley's floor only higher.
        /// </summary>
        public static bool OnHillside(GameMap map, TileCoord tile)
        {
            int height = map.TileHeight(tile);
            bool higher = false, lower = false;
            for (int y = Math.Max(0, tile.Y - LedgeReach); y <= Math.Min(map.Height, tile.Y + 1 + LedgeReach); y++)
            {
                for (int x = Math.Max(0, tile.X - LedgeReach); x <= Math.Min(map.Width, tile.X + 1 + LedgeReach); x++)
                {
                    int corner = map.CornerHeight(x, y);
                    higher |= corner > height;
                    lower |= corner < height;
                    if (higher && lower) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// A few trees in the middle of a bog or a heath stand on a square of grass that shows from
        /// far off. Where wild ground lies on three sides of them, it takes their place.
        /// </summary>
        private static void CloseHoles(GameMap map)
        {
            var holes = new List<(TileCoord, GroundCover)>();
            for (int index = 0; index < map.Area; index++)
            {
                var tile = new TileCoord(index % map.Width, index / map.Width);
                if (map[tile] != TileType.Trees) continue;
                int bogs = 0, heaths = 0;
                foreach (var next in map.Neighbours(tile))
                {
                    if (map[next] != TileType.Grass) continue;
                    if (map.CoverAt(next) == GroundCover.Bog) bogs++;
                    else if (map.CoverAt(next) == GroundCover.Heath) heaths++;
                }
                if (bogs + heaths < 3) continue;
                holes.Add((tile, bogs > heaths && map.IsFlat(tile) && !OnHillside(map, tile) ? GroundCover.Bog : GroundCover.Heath));
            }
            foreach (var (tile, cover) in holes)
            {
                map[tile] = TileType.Grass;
                map.SetCover(tile, cover);
            }
        }

        /// <summary>Covers the tiles that score highest, but no more than a third of those that could be.</summary>
        private static void CoverBest(GameMap map, float[] score, int wanted, GroundCover cover)
        {
            var open = new List<float>();
            foreach (float value in score)
            {
                if (value >= 0) open.Add(value);
            }
            wanted = Math.Min(wanted, open.Count / 3);
            if (wanted <= 0) return;
            open.Sort();
            float level = open[open.Count - wanted];
            for (int index = 0; index < score.Length; index++)
            {
                if (score[index] < level) continue;
                var tile = new TileCoord(index % map.Width, index / map.Width);
                if (map.CoverAt(tile) == GroundCover.None) map.SetCover(tile, cover);
            }
        }
    }
}
