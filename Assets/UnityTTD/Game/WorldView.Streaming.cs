using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Large maps have far too many tiles to draw them all. Only the squares of tiles around where
    /// the camera looks are drawn, and a rough picture of the whole land lies under them.
    /// </summary>
    public partial class WorldView
    {
        /// <summary>Maps up to this many tiles are drawn whole.</summary>
        private const int DrawWholeMapUpTo = 128 * 128;
        private const int Chunk = 16;
        private const int ChunksEachFrame = 3;
        private const int BackdropCells = 200;
        private const float BackdropRepaintSeconds = 5f;

        private readonly HashSet<Vector2Int> chunks = new HashSet<Vector2Int>();
        private readonly Dictionary<int, Transform> tiles = new Dictionary<int, Transform>();
        private Mesh backdropMesh;
        private Material backdropMaterial;
        private Texture2D backdropPicture;
        private float backdropPainted;
        private int backdropStep;

        /// <summary>Whether only part of the map is drawn at a time.</summary>
        public bool Streamed { get; private set; }

        /// <summary>Whether this tile is one of those drawn just now.</summary>
        public bool IsDrawn(TileCoord tile) => !Streamed || chunks.Contains(new Vector2Int(tile.X / Chunk, tile.Y / Chunk));

        /// <summary>
        /// Draws the squares within reach of a point and drops those left far behind. Only a few
        /// are drawn each time, nearest first, unless all are asked for at once.
        /// </summary>
        /// <param name="also">Other places being looked at, as through an extra view.</param>
        public void Stream(Vector3 focus, float distance, bool allAtOnce = false, IReadOnlyList<(Vector3 Focus, float Distance)> also = null)
        {
            if (!Streamed) return;
            var map = simulation.Map;
            var looks = new List<(Vector2 Centre, float Reach)>();
            void Look(Vector3 at, float from) =>
                looks.Add((new Vector2(Mathf.Clamp(at.x, 0f, map.Width), Mathf.Clamp(at.z, 0f, map.Height)), Mathf.Clamp(from * 1.1f + 20f, 40f, 88f)));
            Look(focus, distance);
            for (int i = 0; also != null && i < also.Count; i++) Look(also[i].Focus, also[i].Distance);
            // How far a square is beyond the reach of the look nearest to reaching it.
            float Away(Vector2Int chunk)
            {
                var middle = new Vector2((chunk.x + 0.5f) * Chunk, (chunk.y + 0.5f) * Chunk);
                float least = float.MaxValue;
                foreach (var look in looks) least = Mathf.Min(least, Vector2.Distance(look.Centre, middle) - look.Reach);
                return least;
            }

            List<Vector2Int> gone = null;
            foreach (var chunk in chunks)
            {
                if (Away(chunk) > Chunk * 2) (gone ?? (gone = new List<Vector2Int>())).Add(chunk);
            }
            if (gone != null)
            {
                foreach (var chunk in gone) Drop(chunk);
            }

            var missing = new List<Vector2Int>();
            var found = new HashSet<Vector2Int>();
            int across = (map.Width - 1) / Chunk, up = (map.Height - 1) / Chunk;
            foreach (var (centre, reach) in looks)
            {
                for (int y = Mathf.Max(0, (int)(centre.y - reach) / Chunk); y <= Mathf.Min(up, (int)(centre.y + reach) / Chunk); y++)
                {
                    for (int x = Mathf.Max(0, (int)(centre.x - reach) / Chunk); x <= Mathf.Min(across, (int)(centre.x + reach) / Chunk); x++)
                    {
                        var chunk = new Vector2Int(x, y);
                        if (!chunks.Contains(chunk) && Away(chunk) <= 0f && found.Add(chunk)) missing.Add(chunk);
                    }
                }
            }
            missing.Sort((a, b) => Away(a).CompareTo(Away(b)));
            int draw = allAtOnce ? missing.Count : Mathf.Min(ChunksEachFrame, missing.Count);
            for (int i = 0; i < draw; i++) Draw(missing[i]);
            if (draw > 0 || gone != null) industriesStale = true;

            if (Time.unscaledTime - backdropPainted > BackdropRepaintSeconds) PaintBackdrop();
        }

        private void Draw(Vector2Int chunk)
        {
            chunks.Add(chunk);
            var map = simulation.Map;
            for (int y = chunk.y * Chunk; y < Mathf.Min(map.Height, (chunk.y + 1) * Chunk); y++)
            {
                for (int x = chunk.x * Chunk; x < Mathf.Min(map.Width, (chunk.x + 1) * Chunk); x++) DrawTile(new TileCoord(x, y));
            }
        }

        private void Drop(Vector2Int chunk)
        {
            chunks.Remove(chunk);
            var map = simulation.Map;
            for (int y = chunk.y * Chunk; y < Mathf.Min(map.Height, (chunk.y + 1) * Chunk); y++)
            {
                for (int x = chunk.x * Chunk; x < Mathf.Min(map.Width, (chunk.x + 1) * Chunk); x++)
                {
                    var tile = new TileCoord(x, y);
                    int index = y * map.Width + x;
                    if (tiles.TryGetValue(index, out var drawn))
                    {
                        Destroy(drawn.gameObject);
                        tiles.Remove(index);
                    }
                    if (groundMeshes.TryGetValue(tile, out var mesh))
                    {
                        Destroy(mesh);
                        groundMeshes.Remove(tile);
                    }
                    lamps.Remove(tile);
                    freeLamps.Remove(tile);
                    spanLamps.Remove(tile);
                }
            }
        }

        private readonly HashSet<Vector2Int> borrowed = new HashSet<Vector2Int>();

        /// <summary>Tiles along a side of the squares that a large map is drawn in.</summary>
        public const int SquareTiles = Chunk;

        /// <summary>
        /// Draws these squares, and drops those drawn by an earlier call that are not among them.
        /// Squares the camera had drawn stay. An empty list gives back all that was borrowed.
        /// </summary>
        public void Borrow(ICollection<Vector2Int> wanted)
        {
            if (!Streamed) return;
            foreach (var chunk in new List<Vector2Int>(borrowed))
            {
                if (wanted.Contains(chunk)) continue;
                borrowed.Remove(chunk);
                Drop(chunk);
            }
            foreach (var chunk in wanted)
            {
                if (chunks.Contains(chunk)) continue;
                borrowed.Add(chunk);
                Draw(chunk);
            }
            industriesStale = true;
        }

        /// <summary>The colour of a tile seen from far off, as on the small map.</summary>
        public Color32 MapColour(TileCoord tile)
        {
            var map = simulation.Map;
            switch (map[tile])
            {
                case TileType.Aqueduct:
                case TileType.Water: return new Color32(50, 115, 190, 255);
                case TileType.Trees: return new Color32(40, 100, 45, 255);
                case TileType.House: return new Color32(190, 90, 70, 255);
                case TileType.Road: return new Color32(90, 90, 90, 255);
                case TileType.Rail: return new Color32(60, 50, 45, 255);
                case TileType.RailDepot:
                case TileType.RoadDepot: return new Color32(235, 235, 235, 255);
                case TileType.Industry: return new Color32(160, 80, 170, 255);
                case TileType.Lighthouse:
                case TileType.Transmitter: return new Color32(230, 230, 230, 255);
                case TileType.Statue: return new Color32(255, 255, 255, 255);
                default:
                    var height = map.TileHeight(tile);
                    return new Color32((byte)(90 + height * 10), (byte)(150 + height * 8), (byte)(65 + height * 8), 255);
            }
        }

        /// <summary>A coarse sheet over the whole map, kept just below the ground.</summary>
        private void BuildBackdrop()
        {
            var map = simulation.Map;
            backdropStep = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(map.Width, map.Height) / (float)BackdropCells));
            int step = backdropStep;
            int across = (map.Width + step - 1) / step, up = (map.Height + step - 1) / step;

            // Each point lies as low as the lowest ground around it, so that it never shows through.
            var lowest = new int[across + 1, up + 1];
            for (int j = 0; j <= up; j++)
            {
                for (int i = 0; i <= across; i++) lowest[i, j] = GameMap.MaxHeight;
            }
            for (int y = 0; y <= map.Height; y++)
            {
                for (int x = 0; x <= map.Width; x++)
                {
                    int height = map.CornerHeight(x, y);
                    for (int j = y / step; j <= Mathf.Min(up, (y + step - 1) / step); j++)
                    {
                        for (int i = x / step; i <= Mathf.Min(across, (x + step - 1) / step); i++) lowest[i, j] = Mathf.Min(lowest[i, j], height);
                    }
                }
            }

            var vertices = new Vector3[(across + 1) * (up + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[across * up * 6];
            for (int j = 0; j <= up; j++)
            {
                for (int i = 0; i <= across; i++)
                {
                    int x = Mathf.Min(map.Width, i * step), y = Mathf.Min(map.Height, j * step);
                    int at = j * (across + 1) + i;
                    vertices[at] = new Vector3(x, lowest[i, j] * LevelHeight - 0.2f, y);
                    uv[at] = new Vector2(x / (float)(across * step), y / (float)(up * step));
                }
            }
            for (int j = 0, next = 0; j < up; j++)
            {
                for (int i = 0; i < across; i++)
                {
                    int at = j * (across + 1) + i;
                    foreach (int corner in new[] { at, at + across + 1, at + across + 2, at, at + across + 2, at + 1 }) triangles[next++] = corner;
                }
            }
            backdropMesh = new Mesh { vertices = vertices, uv = uv, triangles = triangles };
            backdropMesh.RecalculateNormals();

            backdropPicture = new Texture2D(across, up, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            GroundMaterial(Stone); // makes sure there is a material to copy
            backdropMaterial = new Material(groundTemplate) { color = Color.white, mainTexture = backdropPicture };

            var backdrop = new GameObject("Backdrop");
            backdrop.AddComponent<MeshFilter>().sharedMesh = backdropMesh;
            backdrop.AddComponent<MeshRenderer>().sharedMaterial = backdropMaterial;
            backdrop.transform.SetParent(transform, false);
            PaintBackdrop();
        }

        private void PaintBackdrop()
        {
            backdropPainted = Time.unscaledTime;
            var map = simulation.Map;
            var colours = new Color32[backdropPicture.width * backdropPicture.height];
            for (int j = 0; j < backdropPicture.height; j++)
            {
                for (int i = 0; i < backdropPicture.width; i++)
                {
                    var tile = new TileCoord(Mathf.Min(map.Width - 1, i * backdropStep + backdropStep / 2), Mathf.Min(map.Height - 1, j * backdropStep + backdropStep / 2));
                    colours[j * backdropPicture.width + i] = MapColour(tile);
                }
            }
            backdropPicture.SetPixels32(colours);
            backdropPicture.Apply();
        }

        private void DestroyBackdrop()
        {
            if (backdropMesh != null) Destroy(backdropMesh);
            if (backdropMaterial != null) Destroy(backdropMaterial);
            if (backdropPicture != null) Destroy(backdropPicture);
        }
    }
}
