using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The land of a large map where its tiles are not drawn one by one: a sheet with the real
    /// hills, coarser the farther off it is, painted with one pixel for each tile. Roads and rails
    /// are drawn on it by its shader.
    /// </summary>
    public partial class WorldView
    {
        /// <summary>Tiles along a side of a block of the sheet, and of the picture painted on it.</summary>
        private const int FarBlockTiles = 128, FarPageTiles = 256;
        /// <summary>The sheet lies this far under the ground, so that drawn tiles cover it.</summary>
        private const float FarSink = 0.08f;
        /// <summary>The edges of a block hang down this far, to close the cracks beside a coarser one.</summary>
        private const float FarSkirt = 1.5f;
        private const int CoarsestStep = 8;
        private const double FarMeshMilliseconds = 3.0, FarPaintMilliseconds = 0.1;
        /// <summary>Tiles painted before the clock is looked at again. A whole row of a large map is too many.</summary>
        private const int FarPaintRun = 128;
        /// <summary>Seconds for a square drawn in full to take the sheet's place.</summary>
        private const float FadeSeconds = 0.12f;

        // What the land shader takes a tile to be, beside its colour.
        private const byte KindGrass = 0, KindPlain = 1, KindWater = 2, KindTrees = 3, KindBuilt = 4;

        /// <summary>Ground whose picture is drawn on the sheet too, so that it looks as it does near by. A tile
        /// of the first is KindPicture, and so on. The wild ones, from crag on, are sheets of many tiles.</summary>
        private static readonly string[] FarPictured = { "field1", "field2", "field3", "field4", "rough", "rocks", "crag", "bog", "heath" };
        private const byte KindPicture = 5;

        private sealed class FarPage
        {
            public Texture2D Flat, Info;
            public Color32[] Colours, Marks;
            public Material Material;
            public bool Changed;
        }

        private sealed class FarBlock
        {
            public int X, Y, Wide, High, Step;
            public bool Stale;
            public Mesh Mesh;
        }

        private Transform farRoot;
        private FarPage[,] farPages;
        private readonly List<FarBlock> farBlocks = new List<FarBlock>();
        /// <summary>How far each square of tiles has come to be drawn, as the shaders are told.</summary>
        private Texture2D farDrawn;
        private byte[] farShown;
        private int farSquaresAcross, farSquaresUp;
        private bool farShownChanged;
        private int farRow, farColumn;
        private bool farPaintedOnce;
        /// <summary>Track and road on bridges, on the tiles they pass over: road bits and rail bits.</summary>
        private readonly Dictionary<int, (byte Road, byte Rail)> farBridges = new Dictionary<int, (byte, byte)>();

        private void BuildFar()
        {
            var map = simulation.Map;
            farRoot = new GameObject("Far land").transform;
            farRoot.SetParent(transform, false);
            LoadFarData();

            farSquaresAcross = (map.Width + Chunk - 1) / Chunk;
            farSquaresUp = (map.Height + Chunk - 1) / Chunk;
            farShown = new byte[farSquaresAcross * farSquaresUp];
            farDrawn = new Texture2D(farSquaresAcross, farSquaresUp, TextureFormat.R8, false, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            farDrawn.SetPixelData(farShown, 0);
            farDrawn.Apply();

            GroundMaterial(Stone); // makes sure there is a material to copy
            var grass = models?.Ground("grass", groundTemplate);
            var water = models?.Ground("water", groundTemplate);
            var shader = Resources.Load<Shader>("Far/Land");
            farPages = new FarPage[(map.Width + FarPageTiles - 1) / FarPageTiles, (map.Height + FarPageTiles - 1) / FarPageTiles];
            FindFarBridges();
            for (int j = 0; j < farPages.GetLength(1); j++)
            {
                for (int i = 0; i < farPages.GetLength(0); i++)
                {
                    var page = new FarPage
                    {
                        Flat = new Texture2D(FarPageTiles, FarPageTiles, TextureFormat.RGBA32, true)
                        {
                            filterMode = FilterMode.Trilinear,
                            wrapMode = TextureWrapMode.Clamp,
                        },
                        Info = new Texture2D(FarPageTiles, FarPageTiles, TextureFormat.RGBA32, false, true)
                        {
                            filterMode = FilterMode.Point,
                            wrapMode = TextureWrapMode.Clamp,
                        },
                        Colours = new Color32[FarPageTiles * FarPageTiles],
                        Marks = new Color32[FarPageTiles * FarPageTiles],
                        Material = new Material(shader),
                    };
                    page.Material.SetTexture("_Flat", page.Flat);
                    page.Material.SetTexture("_Info", page.Info);
                    page.Material.SetTexture("_Grass", grass != null ? grass.mainTexture : Texture2D.whiteTexture);
                    page.Material.SetTexture("_Water", water != null ? water.mainTexture : Texture2D.whiteTexture);
                    SetBogWater();
                    foreach (var name in FarPictured)
                    {
                        var ground = models?.Ground(name, groundTemplate);
                        if (ground != null) page.Material.SetTexture("_" + name, ground.mainTexture);
                    }
                    page.Material.SetVector("_Page", new Vector4(i * FarPageTiles, j * FarPageTiles, FarPageTiles, 0f));
                    farPages[i, j] = page;
                }
            }
            // Past the map's edge the picture repeats the edge, which the smaller copies of it take in.
            for (int y = 0; y < farPages.GetLength(1) * FarPageTiles; y++)
            {
                for (int x = 0; x < farPages.GetLength(0) * FarPageTiles; x++) PaintFar(x, y);
            }
            farPaintedOnce = true;
            UploadFar(all: true);

            for (int y = 0; y < map.Height; y += FarBlockTiles)
            {
                for (int x = 0; x < map.Width; x += FarBlockTiles)
                {
                    var block = new FarBlock
                    {
                        X = x,
                        Y = y,
                        Wide = Mathf.Min(FarBlockTiles, map.Width - x),
                        High = Mathf.Min(FarBlockTiles, map.Height - y),
                        Mesh = new Mesh { indexFormat = IndexFormat.UInt32 },
                    };
                    var shape = new GameObject("Far block");
                    shape.transform.SetParent(farRoot, false);
                    shape.AddComponent<MeshFilter>().sharedMesh = block.Mesh;
                    var shown = shape.AddComponent<MeshRenderer>();
                    shown.sharedMaterial = farPages[x / FarPageTiles, y / FarPageTiles].Material;
                    shown.shadowCastingMode = ShadowCastingMode.Off;
                    Shape(block, CoarsestStep);
                    farBlocks.Add(block);
                }
            }
        }

        /// <summary>The sheet of one block, with a corner every <paramref name="step"/> tiles.</summary>
        private void Shape(FarBlock block, int step)
        {
            var map = simulation.Map;
            block.Step = step;
            block.Stale = false;
            int across = (block.Wide + step - 1) / step, up = (block.High + step - 1) / step;
            int row = across + 1, count = row * (up + 1), around = 2 * (across + up);
            var corners = new Vector3[count + around];
            var normals = new Vector3[corners.Length];
            var triangles = new int[across * up * 6 + around * 6];

            float Height(int x, int y) => map.CornerHeight(Mathf.Clamp(x, 0, map.Width), Mathf.Clamp(y, 0, map.Height)) * LevelHeight;
            for (int j = 0; j <= up; j++)
            {
                for (int i = 0; i <= across; i++)
                {
                    int x = block.X + Mathf.Min(block.Wide, i * step), y = block.Y + Mathf.Min(block.High, j * step);
                    int at = j * row + i;
                    corners[at] = new Vector3(x, Height(x, y) - FarSink, y);
                    normals[at] = new Vector3(Height(x - step, y) - Height(x + step, y), 2f * step,
                        Height(x, y - step) - Height(x, y + step)).normalized;
                }
            }
            int next = 0;
            void Face(int a, int b, int c, int d)
            {
                triangles[next++] = a;
                triangles[next++] = b;
                triangles[next++] = c;
                triangles[next++] = a;
                triangles[next++] = c;
                triangles[next++] = d;
            }
            for (int j = 0; j < up; j++)
            {
                for (int i = 0; i < across; i++)
                {
                    int at = j * row + i;
                    Face(at, at + row, at + row + 1, at + 1);
                }
            }

            // The corners round the edge, once more and lower.
            var edge = new int[around];
            int n = 0;
            for (int i = 0; i < across; i++) edge[n++] = i;
            for (int j = 0; j < up; j++) edge[n++] = j * row + across;
            for (int i = across; i > 0; i--) edge[n++] = up * row + i;
            for (int j = up; j > 0; j--) edge[n++] = j * row;
            for (int i = 0; i < around; i++)
            {
                corners[count + i] = corners[edge[i]] + Vector3.down * FarSkirt;
                normals[count + i] = normals[edge[i]];
            }
            for (int i = 0; i < around; i++)
            {
                int after = (i + 1) % around;
                // Along the edge of the map there is no crack to close, and the strip would be seen.
                Vector3 from = corners[edge[i]], to = corners[edge[after]];
                if (from.x == to.x && (from.x == 0f || from.x == map.Width)
                    || from.z == to.z && (from.z == 0f || from.z == map.Height)) continue;
                Face(edge[i], edge[after], count + after, count + i);
            }

            block.Mesh.Clear();
            block.Mesh.vertices = corners;
            block.Mesh.normals = normals;
            block.Mesh.triangles = triangles;
            block.Mesh.RecalculateBounds();
        }

        /// <summary>
        /// Keeps the sheet up with the view: finer near it, repainted bit by bit, and cut away as
        /// squares come to be drawn.
        /// </summary>
        private void UpdateFar(Vector3 focus, bool detail, bool allAtOnce, bool busy = false)
        {
            var view = Camera.main;
            var eye = view != null ? view.transform.position : focus;
            var taken = Stopwatch.StartNew();
            foreach (var block in farBlocks)
            {
                var nearest = new Vector3(Mathf.Clamp(eye.x, block.X, block.X + block.Wide), 0f,
                    Mathf.Clamp(eye.z, block.Y, block.Y + block.High));
                float away = Vector3.Distance(eye, nearest);
                static int StepAt(float distance) => distance < 200f ? 1 : distance < 450f ? 2 : distance < 1000f ? 4 : CoarsestStep;
                // A block keeps its fineness until well past the distance, as each change is seen.
                int step = Mathf.Clamp(block.Step, StepAt(away * 0.9f), StepAt(away * 1.1f));
                // Beside the drawn squares the sheet has to meet them tile for tile.
                var off = new Vector2(focus.x - Mathf.Clamp(focus.x, block.X, block.X + block.Wide),
                    focus.z - Mathf.Clamp(focus.z, block.Y, block.Y + block.High));
                if (detail && off.magnitude < 130f) step = 1;
                if (step == block.Step && !block.Stale) continue;
                if (!allAtOnce && taken.Elapsed.TotalMilliseconds > (busy ? FarMeshMilliseconds / 3 : FarMeshMilliseconds)) break;
                Shape(block, step);
            }

            // Trees grow and towns spread without saying where, so the picture is gone over all the time.
            var painting = Stopwatch.StartNew();
            var map = simulation.Map;
            do
            {
                if (farRow == 0 && farColumn == 0) FindFarBridges();
                int end = Mathf.Min(map.Width, farColumn + FarPaintRun);
                for (; farColumn < end; farColumn++) PaintFar(farColumn, farRow);
                if (farColumn < map.Width) continue;
                farColumn = 0;
                farRow = (farRow + 1) % map.Height;
            }
            while (painting.Elapsed.TotalMilliseconds < FarPaintMilliseconds);
            UploadFar(allAtOnce);
        }

        private void UploadFar(bool all)
        {
            foreach (var page in farPages)
            {
                if (!page.Changed) continue;
                page.Changed = false;
                page.Flat.SetPixels32(page.Colours);
                page.Flat.Apply();
                page.Info.SetPixels32(page.Marks);
                page.Info.Apply();
                // One a frame, as all of a large map at once would be felt.
                if (!all) return;
            }
        }

        /// <summary>A tile was built on or its ground moved.</summary>
        private void FarChanged(TileCoord tile)
        {
            if (farRoot == null || !simulation.Map.Contains(tile)) return;
            // A road beside it may now join it.
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (simulation.Map.Contains(tile.Offset(dx, dy))) PaintFar(tile.X + dx, tile.Y + dy);
                }
            }
            foreach (var block in farBlocks)
            {
                if (tile.X >= block.X - 1 && tile.X <= block.X + block.Wide && tile.Y >= block.Y - 1 && tile.Y <= block.Y + block.High)
                {
                    block.Stale = true;
                }
            }
            FarThingsStale(tile.X, tile.Y, urgent: true);
        }

        private void FindFarBridges()
        {
            var map = simulation.Map;
            farBridges.Clear();
            foreach (var span in map.Spans)
            {
                if (span.Tunnel || span.Water) continue;
                bool alongX = span.A.Y == span.B.Y;
                foreach (var tile in span.Between())
                {
                    int index = tile.Y * map.Width + tile.X;
                    farBridges.TryGetValue(index, out var had);
                    if (span.Road) had.Road |= (byte)(alongX ? 1 | 16 : 4 | 64);
                    else had.Rail |= (byte)(alongX ? TrackPieces.WestEast : TrackPieces.SouthNorth);
                    farBridges[index] = had;
                }
            }
        }

        /// <summary>Which of the eight ways lead on from a road tile: east first, then round by north.</summary>
        private byte FarRoadWays(TileCoord tile)
        {
            var map = simulation.Map;
            int ways = 0;
            if (map[tile] == TileType.Road)
            {
                foreach (var next in map.RoadLinks(tile)) ways |= Way(next.X - tile.X, next.Y - tile.Y);
            }
            // Asked for every tile, over and over, so not without need.
            if (map.HasFreeRoads) foreach (var side in map.FreeRoadSides(tile))
            {
                Track.Offset(side, out int x, out int y);
                ways |= Way(x, y);
            }
            return (byte)ways;

            // The other end of a bridge may be many tiles off.
            static int Way(int x, int y)
            {
                x = x > 0 ? 1 : x < 0 ? -1 : 0;
                y = y > 0 ? 1 : y < 0 ? -1 : 0;
                if (x == 0 && y == 0) return 0;
                int turn = Mathf.RoundToInt(Mathf.Atan2(y, x) / (Mathf.PI / 4f));
                return 1 << ((turn + 8) % 8);
            }
        }

        /// <summary>Paints one tile's pixel. A place past the map's edge takes the edge's.</summary>
        private void PaintFar(int x, int y)
        {
            var map = simulation.Map;
            var tile = new TileCoord(Mathf.Min(x, map.Width - 1), Mathf.Min(y, map.Height - 1));
            byte kind = FarKind(tile, out Color32 colour), road = 0, rail = 0;
            if (kind != KindWater)
            {
                road = FarRoadWays(tile);
                rail = (byte)map.TrackAt(tile);
            }
            if (farBridges.TryGetValue(tile.Y * map.Width + tile.X, out var over))
            {
                road |= over.Road;
                rail |= over.Rail;
            }
            // Seen from far off, where the shader cannot draw them, road and rail tint the tile.
            if (road != 0) colour = Color32.Lerp(colour, new Color32(92, 92, 94, 255), 0.6f);
            if (rail != 0) colour = Color32.Lerp(colour, new Color32(84, 69, 56, 255), 0.4f);

            var page = farPages[x / FarPageTiles, y / FarPageTiles];
            int at = y % FarPageTiles * FarPageTiles + x % FarPageTiles;
            // The corners of water that banks cut off, as on a tile drawn in full.
            byte banks = kind == KindWater ? (byte)Banks(tile) : (byte)0;
            var mark = new Color32(kind, road, rail, banks);
            if (road == 0 && rail == 0 && kind == KindPlain) MarkPicture(tile, ref mark);
            Color32 was = page.Colours[at], had = page.Marks[at];
            if (was.r == colour.r && was.g == colour.g && was.b == colour.b && was.a == colour.a
                && had.r == mark.r && had.g == mark.g && had.b == mark.b && had.a == mark.a) return;
            page.Colours[at] = colour;
            page.Marks[at] = mark;
            page.Changed = true;
            if (farPaintedOnce) FarThingsStale(tile.X, tile.Y);
        }

        /// <summary>Which picture lies on open ground, and which part of it, as in GroundCorners.</summary>
        private void MarkPicture(TileCoord tile, ref Color32 mark)
        {
            var map = simulation.Map;
            if (map[tile] != TileType.Grass) return;
            int which = System.Array.IndexOf(FarPictured, GroundPicture(tile));
            if (which < 0 || models == null || models.Ground(FarPictured[which], groundTemplate) == null) return;
            mark.r = (byte)(KindPicture + which);
            if (IsWild(map.CoverAt(tile)))
            {
                var place = WildGround.Place(map, tile) * WildGround.Across;
                int number = Mathf.RoundToInt(place.y) * WildGround.Across + Mathf.RoundToInt(place.x);
                mark.g = (byte)(number & 255);
                mark.b = (byte)(number >> 8);
            }
            else if (FarPictured[which] == "rough" || FarPictured[which] == "rocks")
            {
                mark.g = (byte)(Mix(tile.X, tile.Y, 42) % 4);
            }
        }

        private byte FarKind(TileCoord tile, out Color32 colour)
        {
            var map = simulation.Map;
            var type = map[tile];
            // An oil rig stands in the sea.
            if (type == TileType.Water || type == TileType.ShipDepot || type == TileType.Aqueduct
                || type == TileType.Industry && simulation.Cargo.At(tile)?.Type.place == "sea")
            {
                // As dark as it comes out up close, where all but the edge is deep.
                colour = Color32.Lerp(farWater, new Color32(0, 0, 0, farWater.a), 0.16f);
                return KindWater;
            }
            if (type == TileType.House || type == TileType.Industry)
            {
                colour = new Color32(112, 96, 82, 255);
                return KindBuilt;
            }
            if (type == TileType.Trees)
            {
                if (CanPictureTrees(tile))
                {
                    colour = Color32.Lerp(farGrass, farCanopy, 0.85f);
                    return KindTrees;
                }
                colour = Color32.Lerp(ClimateGround(tile), farCanopy, 0.5f);
                return KindPlain;
            }
            if (type == TileType.RoadDepot || type == TileType.RailDepot || simulation.GroundStationAt(tile) != null)
            {
                colour = new Color32(122, 118, 110, 255);
                return KindPlain;
            }
            if (PlainGrass(tile))
            {
                colour = farGrass;
                return KindGrass;
            }
            var picture = GroundPicture(tile);
            colour = picture != null && farGrounds.TryGetValue(picture, out var average) ? average : (Color32)ClimateGround(tile);
            return KindPlain;
        }

        /// <summary>Takes a square's place on the sheet away, or gives it back.</summary>
        private void FarDrawn(Vector2Int chunk, float share)
        {
            if (farShown == null) return;
            int at = chunk.y * farSquaresAcross + chunk.x;
            byte value = (byte)Mathf.RoundToInt(Mathf.Clamp01(share) * 255f);
            if (farShown[at] == value) return;
            farShown[at] = value;
            farShownChanged = true;
        }

        private float FarDrawnShare(Vector2Int chunk) => farShown == null ? 0f : farShown[chunk.y * farSquaresAcross + chunk.x] / 255f;

        /// <summary>Tells the shaders what they need to know, once a frame.</summary>
        private void TellFarShaders()
        {
            if (farShownChanged)
            {
                farShownChanged = false;
                farDrawn.SetPixelData(farShown, 0);
                farDrawn.Apply();
            }
            Shader.SetGlobalTexture("_FarDrawn", farDrawn);
            Shader.SetGlobalFloat("_FarNow", Time.unscaledTime);
            Shader.SetGlobalVector("_FarSquares", new Vector4(farSquaresAcross, farSquaresUp, Chunk, 0f));
            Shader.SetGlobalVector("_FarRange", new Vector4(FarThingsFrom, FarThingsTo, ThingTiles, 0f));
            TellThingShaders();
            Shader.SetGlobalColor("_FarCanopy", (Color)farCanopy);
            float Shown(SeeKind kind) => see[kind] == SeeMode.Solid ? 1f : 0f;
            Shader.SetGlobalVector("_FarShown", new Vector4(Shown(SeeKind.Trees), Shown(SeeKind.Houses), Shown(SeeKind.Buildings), Shown(SeeKind.Structures)));
        }

        private void DestroyFar()
        {
            DestroyFarThings();
            foreach (var block in farBlocks) Destroy(block.Mesh);
            if (farPages != null)
            {
                foreach (var page in farPages)
                {
                    Destroy(page.Flat);
                    Destroy(page.Info);
                    Destroy(page.Material);
                }
            }
            if (farDrawn != null) Destroy(farDrawn);
        }
    }
}
