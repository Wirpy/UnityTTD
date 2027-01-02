using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Banks across the corners of water in a natural landscape. A river that crosses the tiles
    /// slantwise would look like a staircase without them.
    /// </summary>
    public partial class WorldView
    {
        /// <summary>How far a bank reaches along the sides of a tile, and where there are two or more of them.</summary>
        private const float BankReach = 0.85f, ShortBankReach = 0.45f;

        /// <summary>How far towards the corner a bank's shore bends, and in how many pieces it is drawn.</summary>
        private const float BankBow = 0.2f;
        private const int BankSteps = 5;

        /// <summary>South-west, north-west, north-east and south-east, in the order of a tile's corners.</summary>
        private static readonly Vector2Int[] BankCorners = { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(1, 0) };

        /// <summary>The corners of a tile of water that land cuts off, as bits in the order of BankCorners.</summary>
        private int Banks(TileCoord tile)
        {
            var map = simulation.Map;
            if (!simulation.Settings.NaturalLand || map[tile] != TileType.Water || map.IsCanal(tile) || !map.IsFlat(tile) || map.SpanAt(tile) != null) return 0;
            bool Land(int dx, int dy)
            {
                var next = tile.Offset(dx, dy);
                // Docks, bridge ends and the like keep the square water that they were built on.
                return map.Contains(next) && (map[next] == TileType.Grass || map[next] == TileType.Trees);
            }
            int cut = 0;
            for (int i = 0; i < 4; i++)
            {
                int dx = BankCorners[i].x * 2 - 1, dy = BankCorners[i].y * 2 - 1;
                if (Land(dx, 0) && Land(0, dy) && Land(dx, dy)) cut |= 1 << i;
            }
            return cut;
        }

        /// <summary>Three corners and three places on the picture for each bank, facing up.</summary>
        private void AddBanks(TileCoord tile, int cut, List<Vector3> corners, List<Vector2> uvs, List<int> triangles,
            List<int> earth)
        {
            float reach = (cut & cut - 1) == 0 ? BankReach : ShortBankReach;
            float height = simulation.Map.SurfaceCorner(tile, tile.X, tile.Y) * LevelHeight;
            for (int i = 0; i < 4; i++)
            {
                if ((cut & 1 << i) == 0) continue;
                Vector2 corner = BankCorners[i], after = BankCorners[(i + 1) % 4], before = BankCorners[(i + 3) % 4];
                // The shore curves from one side of the tile to the other, bowed towards the corner.
                Vector2 from = Vector2.Lerp(corner, after, reach), to = Vector2.Lerp(corner, before, reach);
                Vector2 bow = Vector2.Lerp((from + to) / 2, corner, BankBow);
                Vector2 last = from;
                for (int step = 1; step <= BankSteps; step++)
                {
                    float t = step / (float)BankSteps;
                    var next = Vector2.Lerp(Vector2.Lerp(from, bow, t), Vector2.Lerp(bow, to, t), t);
                    foreach (var spot in new[] { corner, last, next })
                    {
                        triangles.Add(corners.Count);
                        corners.Add(new Vector3(tile.X + spot.x, height, tile.Y + spot.y));
                        uvs.Add(spot);
                    }
                    // The bank's edge stands over the lower water, seen from out on it.
                    var low = Vector3.up * (height - WaterSink);
                    AddWall(new Vector3(tile.X + next.x, 0f, tile.Y + next.y) + low, new Vector3(tile.X + last.x, 0f, tile.Y + last.y) + low,
                        corners, uvs, earth);
                    last = next;
                }
            }
        }

        private Material BankMaterial(TileCoord tile) => TopMaterial(ClimateGround(tile), PlainGrass(tile) ? "grass" : null);
    }
}
