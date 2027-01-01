using System.Collections.Generic;
using System.Diagnostics;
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
        /// <summary>
        /// How long a frame may go on drawing new squares. A square of houses and trees takes
        /// several frames, as drawing whole ones at once is felt as a stutter when the map moves.
        /// </summary>
        private const double DrawMillisecondsEachFrame = 4.0;
        /// <summary>The longer time taken while many squares near by still lack their things.</summary>
        private const double HurriedMillisecondsEachFrame = 7.0;
        private const int HurryWhenMissing = 4;
        /// <summary>The fewest tiles drawn in a frame, so that a slow computer still gets there.</summary>
        private const int FewestTilesEachFrame = 16;
        private const int DropsEachFrame = 2;
        private const int BackdropCells = 200;
        /// <summary>The picture of the far land is up to this many pixels on a side.</summary>
        private const int BackdropPixels = 400;
        private const int BackdropRowsEachFrame = 12;
        private const float BackdropRepaintSeconds = 15f;

        private readonly HashSet<Vector2Int> chunks = new HashSet<Vector2Int>();
        private readonly Dictionary<int, Transform> tiles = new Dictionary<int, Transform>();
        /// <summary>The square being drawn a few tiles at a time, and how many of them are done.</summary>
        private Vector2Int? drawing;
        private int drawnOfIt;
        private Mesh backdropMesh;
        private Material backdropMaterial;
        private Texture2D backdropPicture;
        private float backdropPainted;
        private int backdropStep;
        private Color32[] backdropColours;
        /// <summary>The corners of the far land's sheet, and the tiles between two of them.</summary>
        private Vector3[] backdropCorners;
        private int backdropSpacing;
        private bool backdropMoved;
        /// <summary>The row of the picture to be painted next.</summary>
        private int backdropRow;

        /// <summary>Whether only part of the map is drawn at a time.</summary>
        public bool Streamed { get; private set; }

        /// <summary>Whether this tile is one of those drawn just now.</summary>
        public bool IsDrawn(TileCoord tile) => !Streamed || chunks.Contains(new Vector2Int(tile.X / Chunk, tile.Y / Chunk));

        /// <summary>
        /// Draws the squares within reach of a point and drops those left far behind. Only as much
        /// is drawn each time as fits in a few milliseconds, nearest first, unless all is asked
        /// for at once.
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
            // Taking down is work too, so a few at a time; the rest wait their turn.
            if (gone != null && !allAtOnce && gone.Count > DropsEachFrame) gone.RemoveRange(DropsEachFrame, gone.Count - DropsEachFrame);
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
            // Their ground first, which is quick, so that there are no holes to see.
            DropRough(chunk => Away(chunk) > Chunk * 2);
            if (!allAtOnce && !Underground) DrawRoughOf(missing);
            var taken = Stopwatch.StartNew();
            int tilesDone = 0, next = 0;
            bool started = false;
            double allowed = missing.Count > HurryWhenMissing ? HurriedMillisecondsEachFrame : DrawMillisecondsEachFrame;
            while (allAtOnce || tilesDone < FewestTilesEachFrame || taken.Elapsed.TotalMilliseconds < allowed)
            {
                if (!drawing.HasValue)
                {
                    if (next >= missing.Count) break;
                    drawing = missing[next++];
                    drawnOfIt = 0;
                    chunks.Add(drawing.Value);
                    started = true;
                }
                DrawNext();
                tilesDone++;
            }
            // Industries stand on several tiles and come with the first square drawn of them.
            if (started || gone != null) industriesStale = true;

            // A few rows each frame, as the whole picture at once would be felt.
            if (backdropRow > 0 || Time.unscaledTime - backdropPainted > BackdropRepaintSeconds) PaintBackdrop(BackdropRowsEachFrame);
        }

        /// <summary>Draws the next tile of the square under way.</summary>
        private void DrawNext()
        {
            var chunk = drawing.Value;
            var map = simulation.Map;
            int wide = Mathf.Min(Chunk, map.Width - chunk.x * Chunk), high = Mathf.Min(Chunk, map.Height - chunk.y * Chunk);
            DrawTile(new TileCoord(chunk.x * Chunk + drawnOfIt % wide, chunk.y * Chunk + drawnOfIt / wide));
            if (++drawnOfIt < wide * high) return;
            DropRough(chunk);
            drawing = null;
        }

        private void Draw(Vector2Int chunk)
        {
            chunks.Add(chunk);
            DropRough(chunk);
            var map = simulation.Map;
            for (int y = chunk.y * Chunk; y < Mathf.Min(map.Height, (chunk.y + 1) * Chunk); y++)
            {
                for (int x = chunk.x * Chunk; x < Mathf.Min(map.Width, (chunk.x + 1) * Chunk); x++) DrawTile(new TileCoord(x, y));
            }
        }

        private void Drop(Vector2Int chunk)
        {
            chunks.Remove(chunk);
            if (drawing == chunk) drawing = null;
            Discard(chunk);
            unmerged.Remove(chunk);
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
                    Uproot(tile);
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
            // A picture must not catch a square half drawn.
            while (drawing.HasValue) DrawNext();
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
            // The picture is finer than the sheet it lies on.
            int texel = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(map.Width, map.Height) / (float)BackdropPixels));
            int wide = (map.Width + texel - 1) / texel, high = (map.Height + texel - 1) / texel;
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
                    uv[at] = new Vector2(x / (float)(wide * texel), y / (float)(high * texel));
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
            backdropCorners = vertices;
            backdropSpacing = step;
            backdropMesh = new Mesh { vertices = vertices, uv = uv, triangles = triangles };
            backdropMesh.RecalculateNormals();

            backdropPicture = new Texture2D(wide, high, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            backdropColours = new Color32[wide * high];
            backdropStep = texel;
            backdropRow = 0;
            GroundMaterial(Stone); // makes sure there is a material to copy
            backdropMaterial = new Material(groundTemplate) { color = Color.white, mainTexture = backdropPicture };

            var backdrop = new GameObject("Backdrop");
            backdrop.AddComponent<MeshFilter>().sharedMesh = backdropMesh;
            backdrop.AddComponent<MeshRenderer>().sharedMaterial = backdropMaterial;
            backdrop.transform.SetParent(transform, false);
            PaintBackdrop(high);
        }

        /// <summary>Takes the sheet down with land that has been lowered, which would else be hidden under it.</summary>
        private void LowerBackdrop(TileCoord tile)
        {
            if (backdropMesh == null) return;
            var map = simulation.Map;
            int step = backdropSpacing;
            int across = (map.Width + step - 1) / step, up = (map.Height + step - 1) / step;
            for (int y = tile.Y; y <= tile.Y + 1; y++)
            {
                for (int x = tile.X; x <= tile.X + 1; x++)
                {
                    float height = map.CornerHeight(x, y) * LevelHeight - 0.2f;
                    for (int j = y / step; j <= Mathf.Min(up, (y + step - 1) / step); j++)
                    {
                        for (int i = x / step; i <= Mathf.Min(across, (x + step - 1) / step); i++)
                        {
                            int at = j * (across + 1) + i;
                            if (backdropCorners[at].y <= height) continue;
                            backdropCorners[at].y = height;
                            backdropMoved = true;
                        }
                    }
                }
            }
        }

        private void UpdateBackdrop()
        {
            if (!backdropMoved) return;
            backdropMoved = false;
            backdropMesh.vertices = backdropCorners;
            backdropMesh.RecalculateNormals();
            backdropMesh.RecalculateBounds();
        }

        /// <summary>The average colour of the grass and water pictures.</summary>
        private static readonly Color32 FarGrass = new Color32(49, 86, 23, 255), FarWater = new Color32(39, 75, 119, 255);

        /// <summary>
        /// A tile's colour in the picture of the far land: near that of the ground drawn close by,
        /// unlike the bright marks of the small map.
        /// </summary>
        private Color32 FarColour(TileCoord tile)
        {
            var map = simulation.Map;
            switch (map[tile])
            {
                case TileType.Aqueduct:
                case TileType.Water: return FarWater;
                case TileType.Trees: return new Color32(38, 70, 24, 255);
                case TileType.House:
                case TileType.Industry: return new Color32(112, 92, 76, 255);
                case TileType.Road:
                case TileType.Rail: return new Color32(78, 82, 60, 255);
                default:
                    Color colour = PlainGrass(tile) ? (Color)FarGrass : ClimateGround(tile);
                    // Higher land a little lighter, so that hills show.
                    return colour * (1f + Mathf.Min(12, map.TileHeight(tile)) * 0.025f);
            }
        }

        private void PaintBackdrop(int rows)
        {
            var map = simulation.Map;
            int width = backdropPicture.width, height = backdropPicture.height, step = backdropStep;
            int half = Mathf.Max(1, step / 2);
            for (int end = Mathf.Min(height, backdropRow + rows); backdropRow < end; backdropRow++)
            {
                for (int i = 0; i < width; i++)
                {
                    // The average of up to four of the tiles that the pixel stands for.
                    int red = 0, green = 0, blue = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        var colour = FarColour(new TileCoord(Mathf.Min(map.Width - 1, i * step + k % 2 * half),
                            Mathf.Min(map.Height - 1, backdropRow * step + k / 2 * half)));
                        red += colour.r;
                        green += colour.g;
                        blue += colour.b;
                    }
                    backdropColours[backdropRow * width + i] = new Color32((byte)(red / 4), (byte)(green / 4), (byte)(blue / 4), 255);
                }
            }
            if (backdropRow < height) return;
            backdropRow = 0;
            backdropPainted = Time.unscaledTime;
            backdropPicture.SetPixels32(backdropColours);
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
