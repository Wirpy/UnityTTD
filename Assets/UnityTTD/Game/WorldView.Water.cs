using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Open water: rivers, lakes, canals and the sea. It is darker the farther it lies from land,
    /// which a picture of the whole map tells the shader, and it has a low wall of earth where it
    /// meets land, since it is drawn a little lower.
    /// </summary>
    public partial class WorldView
    {
        /// <summary>How far below the land water is drawn.</summary>
        private const float WaterSink = 0.05f;
        /// <summary>Tiles from land beyond which water gets no darker.</summary>
        private const int MostFromLand = 3;
        /// <summary>A step from land in the picture, out of 255.</summary>
        private const int FromLandStep = 64;

        private static readonly Color BankEarth = new Color(0.2f, 0.15f, 0.09f);

        /// <summary>For each tile, its way to land and then whether it is bog: the shaders' picture.</summary>
        private byte[] shoreData;
        private byte[] fromLand;
        private Texture2D waterShore;
        private bool waterShoreChanged;
        private Shader waterShader;

        private bool IsWet(TileCoord tile)
        {
            var type = simulation.Map[tile];
            return type == TileType.Water || type == TileType.ShipDepot || type == TileType.Lock
                // An oil rig stands in the sea.
                || type == TileType.Industry && simulation.Cargo.At(tile)?.Type.place == "sea";
        }

        /// <summary>Measures every tile of water's way to land, and hands the picture to the shaders.</summary>
        private void BuildWaterShore()
        {
            var map = simulation.Map;
            int width = map.Width, height = map.Height;
            fromLand = new byte[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    fromLand[y * width + x] = IsWet(new TileCoord(x, y)) ? (byte)(MostFromLand * FromLandStep) : (byte)0;
                }
            }
            // Once from the south-west and once from the north-east gives every tile its nearest land.
            for (int pass = 0; pass < 2; pass++)
            {
                int way = pass == 0 ? -1 : 1;
                for (int j = 0; j < height; j++)
                {
                    int y = pass == 0 ? j : height - 1 - j;
                    for (int i = 0; i < width; i++)
                    {
                        int x = pass == 0 ? i : width - 1 - i;
                        int at = y * width + x, best = fromLand[at];
                        if (best == 0) continue;
                        void Near(int a, int b)
                        {
                            if (a >= 0 && b >= 0 && a < width && b < height) best = Mathf.Min(best, fromLand[b * width + a] + FromLandStep);
                        }
                        Near(x + way, y);
                        Near(x - 1, y + way);
                        Near(x, y + way);
                        Near(x + 1, y + way);
                        fromLand[at] = (byte)best;
                    }
                }
            }
            shoreData = new byte[fromLand.Length * 2];
            for (int i = 0; i < fromLand.Length; i++)
            {
                shoreData[i * 2] = fromLand[i];
                shoreData[i * 2 + 1] = (byte)(IsBog(i % width, i / width) * 255f);
            }
            waterShore = new Texture2D(width, height, TextureFormat.RG16, false, true)
            {
                name = "Water shore",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            waterShore.SetPixelData(shoreData, 0);
            waterShore.Apply(false);
            Shader.SetGlobalTexture("_WaterShore", waterShore);
            Shader.SetGlobalVector("_WaterShoreScale", new Vector4(1f / width, 1f / height, 0f, 0f));
        }

        /// <summary>1 for a tile of bog, else 0. Past the map's edge it goes on as at the edge.</summary>
        private float IsBog(int x, int y)
        {
            var map = simulation.Map;
            var tile = new TileCoord(Mathf.Clamp(x, 0, map.Width - 1), Mathf.Clamp(y, 0, map.Height - 1));
            return map[tile] == TileType.Grass && map.CoverAt(tile) == GroundCover.Bog && simulation.ZoneAt(tile) == Zone.Normal ? 1f : 0f;
        }

        /// <summary>A tile has changed: if land became water or the reverse, measure round it again.</summary>
        private void UpdateWaterShore(TileCoord tile)
        {
            var map = simulation.Map;
            if (fromLand == null) return;
            int at = tile.Y * map.Width + tile.X;
            var bog = (byte)(IsBog(tile.X, tile.Y) * 255f);
            if (shoreData[at * 2 + 1] != bog)
            {
                shoreData[at * 2 + 1] = bog;
                waterShoreChanged = true;
            }
            if ((fromLand[at] != 0) == IsWet(tile)) return;
            for (int dy = -MostFromLand; dy <= MostFromLand; dy++)
            {
                for (int dx = -MostFromLand; dx <= MostFromLand; dx++)
                {
                    var spot = tile.Offset(dx, dy);
                    if (!map.Contains(spot)) continue;
                    int steps = 0;
                    if (IsWet(spot))
                    {
                        for (steps = 1; steps < MostFromLand && !LandWithin(spot, steps); steps++) { }
                    }
                    int here = spot.Y * map.Width + spot.X;
                    fromLand[here] = shoreData[here * 2] = (byte)(steps * FromLandStep);
                }
            }
            waterShoreChanged = true;
            // The water beside it gains or loses a wall.
            for (int side = 0; side < 4; side++)
            {
                var next = tile.Offset(SideStep[side].x, SideStep[side].y);
                if (map.Contains(next) && IsWet(next)) DrawTile(next);
            }
        }

        private bool LandWithin(TileCoord tile, int reach)
        {
            for (int dy = -reach; dy <= reach; dy++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    var next = tile.Offset(dx, dy);
                    if (simulation.Map.Contains(next) && !IsWet(next)) return true;
                }
            }
            return false;
        }

        private void UploadWaterShore()
        {
            if (!waterShoreChanged) return;
            waterShoreChanged = false;
            waterShore.SetPixelData(shoreData, 0);
            waterShore.Apply(false);
        }

        /// <summary>Gives the water's material its shader, which darkens it away from land.</summary>
        private void MakeWater(Material water)
        {
            if (waterShader != null && water.shader == waterShader) return;
            if (waterShader == null) waterShader = Resources.Load<Shader>("OpenGFX/Water");
            if (waterShader == null || !waterShader.isSupported) return;
            water.shader = waterShader;
            // The pools' picture also makes the steps of depth uneven, as a shore is.
            SetBogWater();
        }

        /// <summary>The sides of a tile of water that have land beyond them: west, north, east, south.</summary>
        private int LandSides(TileCoord tile)
        {
            var map = simulation.Map;
            int sides = 0;
            for (int side = 0; side < 4; side++)
            {
                var next = tile.Offset(SideStep[side].x, SideStep[side].y);
                if (map.Contains(next) && !IsWet(next) && map.SpanAt(next) == null) sides |= 1 << side;
            }
            return sides;
        }

        private static readonly Vector2Int[] SideStep = { new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1) };

        /// <summary>
        /// Walls up the land sides of a tile of water, as its corners are given round it: as much of
        /// each side as the banks across the corners leave over.
        /// </summary>
        private static void AddWaterWalls(int sides, int banks, Vector3[] round, System.Collections.Generic.List<Vector3> corners,
            System.Collections.Generic.List<Vector2> uvs, System.Collections.Generic.List<int> triangles)
        {
            // Corners go south-west, north-west, north-east, south-east, so side n runs from corner n.
            float reach = (banks & banks - 1) == 0 ? BankReach : ShortBankReach;
            for (int side = 0; side < 4; side++)
            {
                if ((sides & 1 << side) == 0) continue;
                int after = (side + 1) % 4;
                float start = (banks & 1 << side) != 0 ? reach : 0f, end = (banks & 1 << after) != 0 ? 1f - reach : 1f;
                if (start >= end) continue;
                AddWall(Vector3.Lerp(round[side], round[after], start), Vector3.Lerp(round[side], round[after], end), corners, uvs, triangles);
            }
        }

        /// <summary>
        /// A wall from the water's level up to the land's, seen from the right-hand side of the way
        /// from <paramref name="from"/> to <paramref name="to"/>.
        /// </summary>
        private static void AddWall(Vector3 from, Vector3 to, System.Collections.Generic.List<Vector3> corners,
            System.Collections.Generic.List<Vector2> uvs, System.Collections.Generic.List<int> triangles)
        {
            int first = corners.Count;
            var up = Vector3.up * WaterSink;
            corners.Add(from);
            corners.Add(from + up);
            corners.Add(to + up);
            corners.Add(to);
            for (int i = 0; i < 4; i++) uvs.Add(new Vector2(0.5f, 0.5f));
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        private void DestroyWaterShore()
        {
            if (waterShore != null) Destroy(waterShore);
        }
    }
}
