using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Trees and houses beyond the squares drawn in full, as simple as will pass at that size: a
    /// picture for a tree and a box with a roof for a house or a piece of an industry. Their
    /// shapes and colours are made by tools/gfx/far.py from the models.
    /// </summary>
    public partial class WorldView
    {
        /// <summary>Tiles along a side of the blocks the simple things are made in.</summary>
        private const int ThingTiles = 32;
        /// <summary>Trees and houses thin out between these distances from the camera.</summary>
        private const float FarThingsFrom = 320f, FarThingsTo = 430f;
        private const float MakeThingsWithin = FarThingsTo + 25f, DropThingsBeyond = FarThingsTo + 90f;
        private const double FarThingsMilliseconds = 3.0;
        /// <summary>As large as on a tile drawn in full, so that one takes the other's place unseen.</summary>
        private const float FarTreeSize = 0.85f;

        private struct FarTree
        {
            public Rect Picture;
            public float Wide, High, Below;
        }

        private struct FarBox
        {
            public float Left, Front, Right, Back, Top;
            public Color32 Walls, Roof;
            public bool Pitched;
        }

        private sealed class Things
        {
            public GameObject Holder;
            public Mesh Mesh;
            public bool Stale;
        }

        private readonly Dictionary<int, FarTree> farTrees = new Dictionary<int, FarTree>();
        private readonly Dictionary<int, FarBox> farBoxes = new Dictionary<int, FarBox>();
        private readonly Dictionary<string, Color32> farGrounds = new Dictionary<string, Color32>();
        private Color32 farGrass = new Color32(49, 86, 23, 255), farWater = new Color32(40, 76, 120, 255),
            farCanopy = new Color32(67, 94, 36, 255);
        private static readonly int Born = Shader.PropertyToID("_Born");
        private Texture2D farPictures;
        private Material farThingsMaterial;
        private readonly Dictionary<Vector2Int, Things> things = new Dictionary<Vector2Int, Things>();

        private readonly List<Vector3> thingCorners = new List<Vector3>();
        private readonly List<Color32> thingColours = new List<Color32>();
        private readonly List<Vector2> thingUvs = new List<Vector2>(), thingOffsets = new List<Vector2>(), thingFeet = new List<Vector2>();
        private readonly List<int> thingTriangles = new List<int>();

        private void LoadFarData()
        {
            var sheet = Resources.Load<TextAsset>("Far/trees");
            var list = Resources.Load<TextAsset>("Far/far");
            if (sheet == null || list == null) return;
            farPictures = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            farPictures.LoadImage(sheet.bytes);
            farPictures.filterMode = FilterMode.Bilinear;
            farPictures.wrapMode = TextureWrapMode.Clamp;
            farThingsMaterial = new Material(Resources.Load<Shader>("Far/Things")) { mainTexture = farPictures };

            var lines = list.text.Split('\n');
            int across = 1, rows = 1;
            foreach (var line in lines)
            {
                var words = line.Split(' ');
                if (words[0] == "atlas") (across, rows) = (int.Parse(words[1]), int.Parse(words[2]));
            }
            foreach (var line in lines)
            {
                var words = line.Trim().Split(' ');
                float Number(int i) => float.Parse(words[i], CultureInfo.InvariantCulture);
                Color32 Colour(int i) => new Color32((byte)Number(i), (byte)Number(i + 1), (byte)Number(i + 2), 255);
                switch (words[0])
                {
                    case "tree":
                        farTrees[(int)Number(1)] = new FarTree
                        {
                            Picture = new Rect(Number(2) / across, 1f - (Number(3) + 1f) / rows, 1f / across, 1f / rows),
                            Wide = Number(4),
                            High = Number(5),
                            Below = Number(6),
                        };
                        break;
                    case "box":
                        farBoxes[(int)Number(1)] = new FarBox
                        {
                            Left = Number(2), Front = Number(3), Right = Number(4), Back = Number(5), Top = Number(6),
                            Walls = Colour(7), Roof = Colour(10), Pitched = Number(13) > 0,
                        };
                        break;
                    case "ground": farGrounds[words[1]] = Colour(2); break;
                    case "canopy": farCanopy = Colour(1); break;
                }
            }
            if (farGrounds.TryGetValue("grass", out var grass)) farGrass = grass;
            if (farGrounds.TryGetValue("water", out var water)) farWater = water;
        }

        /// <summary>Snow, sand and Toyland have plants of their own, which have no pictures.</summary>
        private bool CanPictureTrees(TileCoord tile) => farPictures != null && !Toyland && simulation.ZoneAt(tile) == Zone.Normal;

        private void FarThingsStale(int x, int y)
        {
            if (things.TryGetValue(new Vector2Int(x / ThingTiles, y / ThingTiles), out var block)) block.Stale = true;
        }

        /// <summary>Makes the blocks within sight of the camera, nearest first, as time allows.</summary>
        private void UpdateFarThings(Vector3 focus, bool allAtOnce)
        {
            if (farThingsMaterial == null) return;
            var view = Camera.main;
            var eye = view != null ? view.transform.position : focus;
            var map = simulation.Map;
            float Away(Vector2Int block) =>
                Vector3.Distance(eye, new Vector3((block.x + 0.5f) * ThingTiles, 0f, (block.y + 0.5f) * ThingTiles));

            List<Vector2Int> gone = null;
            foreach (var block in things.Keys)
            {
                if (Away(block) > DropThingsBeyond) (gone ?? (gone = new List<Vector2Int>())).Add(block);
            }
            if (gone != null)
            {
                foreach (var block in gone) DropThings(block);
            }

            var wanted = new List<Vector2Int>();
            int left = Mathf.Max(0, (int)((eye.x - MakeThingsWithin) / ThingTiles)), right = Mathf.Min((map.Width - 1) / ThingTiles, (int)((eye.x + MakeThingsWithin) / ThingTiles));
            int front = Mathf.Max(0, (int)((eye.z - MakeThingsWithin) / ThingTiles)), back = Mathf.Min((map.Height - 1) / ThingTiles, (int)((eye.z + MakeThingsWithin) / ThingTiles));
            for (int y = front; y <= back; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    var block = new Vector2Int(x, y);
                    if (Away(block) <= MakeThingsWithin && (!things.TryGetValue(block, out var had) || had.Stale)) wanted.Add(block);
                }
            }
            wanted.Sort((a, b) => Away(a).CompareTo(Away(b)));
            var taken = Stopwatch.StartNew();
            foreach (var block in wanted)
            {
                MakeThings(block, allAtOnce);
                if (!allAtOnce && taken.Elapsed.TotalMilliseconds > FarThingsMilliseconds) break;
            }
        }

        private void MakeThings(Vector2Int block, bool allAtOnce)
        {
            var map = simulation.Map;
            thingCorners.Clear();
            thingColours.Clear();
            thingUvs.Clear();
            thingOffsets.Clear();
            thingFeet.Clear();
            thingTriangles.Clear();
            for (int y = block.y * ThingTiles; y < Mathf.Min(map.Height, (block.y + 1) * ThingTiles); y++)
            {
                for (int x = block.x * ThingTiles; x < Mathf.Min(map.Width, (block.x + 1) * ThingTiles); x++)
                {
                    var tile = new TileCoord(x, y);
                    switch (map[tile])
                    {
                        case TileType.Trees:
                            if (CanPictureTrees(tile)) AddFarTrees(tile);
                            break;
                        case TileType.House:
                            var building = map.BuildingAt(tile);
                            // A large building is one shape on all of its tiles, and is placed from the first.
                            if (building == null || building.Kind == BuildingKind.House || tile.Equals(building.Tile))
                            {
                                AddFarBox(tile, simulation.HouseOn(tile).Model);
                            }
                            break;
                        case TileType.Industry:
                            var industry = simulation.Cargo.At(tile);
                            if (industry == null || !IndustryPieces.TryGetValue(industry.Type.id, out var pieces)) break;
                            int cell = 0;
                            foreach (var other in industry.Cells)
                            {
                                if (other.Equals(tile)) break;
                                cell++;
                            }
                            AddFarBox(tile, pieces[cell % pieces.Length]);
                            break;
                    }
                }
            }

            if (!things.TryGetValue(block, out var made)) things.Add(block, made = new Things());
            made.Stale = false;
            if (made.Holder == null)
            {
                if (thingCorners.Count == 0) return;
                made.Holder = new GameObject("Far things");
                made.Holder.transform.SetParent(farRoot, false);
                made.Mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                made.Holder.AddComponent<MeshFilter>().sharedMesh = made.Mesh;
                var shown = made.Holder.AddComponent<MeshRenderer>();
                shown.sharedMaterial = farThingsMaterial;
                shown.shadowCastingMode = ShadowCastingMode.On;
                // New ones fade in; those made again, as a tree grows, stay as they are.
                var born = new MaterialPropertyBlock();
                born.SetFloat(Born, allAtOnce ? -10f : Time.unscaledTime);
                shown.SetPropertyBlock(born);
            }
            made.Mesh.Clear();
            made.Mesh.SetVertices(thingCorners);
            made.Mesh.SetColors(thingColours);
            made.Mesh.SetUVs(0, thingUvs);
            made.Mesh.SetUVs(1, thingOffsets);
            made.Mesh.SetUVs(2, thingFeet);
            made.Mesh.SetTriangles(thingTriangles, 0, false);
            // Trees are widened by the shader, beyond the corners given here.
            made.Mesh.bounds = new Bounds(new Vector3((block.x + 0.5f) * ThingTiles, GameMap.MaxHeight * LevelHeight / 2f, (block.y + 0.5f) * ThingTiles),
                new Vector3(ThingTiles + 4f, GameMap.MaxHeight * LevelHeight + 6f, ThingTiles + 4f));
        }

        private void AddThingCorner(Vector3 at, Color32 colour, Vector2 uv, Vector2 offset, Vector2 foot)
        {
            thingCorners.Add(at);
            thingColours.Add(colour);
            thingUvs.Add(uv);
            thingOffsets.Add(offset);
            thingFeet.Add(foot);
        }

        private void AddThingFace(int a, int b, int c, int d)
        {
            thingTriangles.Add(a);
            thingTriangles.Add(b);
            thingTriangles.Add(c);
            thingTriangles.Add(a);
            thingTriangles.Add(c);
            thingTriangles.Add(d);
        }

        private void AddFarTrees(TileCoord tile)
        {
            var map = simulation.Map;
            var foot = new Vector2(tile.X + 0.5f, tile.Y + 0.5f);
            int young = map.TreeMonthsToGrow(tile);
            float size = FarTreeSize * (1f - 0.2f * Mathf.Min(young, 3));
            var none = new Color32(255, 255, 255, 0);
            for (int i = 0; i < TreesOn(tile); i++)
            {
                // The same trees in the same places as when the tile is drawn in full.
                int number = TreeModelAt(tile, i);
                if (!farTrees.TryGetValue(number, out var tree)) continue;
                var spot = Centre(tile) + TreeSpot(tile, i);
                spot.y = GroundHeight(spot);
                float stature = TreeStature(tile, i);
                float wide = tree.Wide * size * stature / 2f, high = tree.High * size * stature, low = -tree.Below * high;
                var uv = tree.Picture;
                int first = thingCorners.Count;
                AddThingCorner(spot, none, new Vector2(uv.xMin, uv.yMin), new Vector2(-wide, low), foot);
                AddThingCorner(spot, none, new Vector2(uv.xMin, uv.yMax), new Vector2(-wide, high + low), foot);
                AddThingCorner(spot, none, new Vector2(uv.xMax, uv.yMax), new Vector2(wide, high + low), foot);
                AddThingCorner(spot, none, new Vector2(uv.xMax, uv.yMin), new Vector2(wide, low), foot);
                AddThingFace(first, first + 1, first + 2, first + 3);
            }
        }

        private void AddFarBox(TileCoord tile, int model)
        {
            if (!farBoxes.TryGetValue(model, out var box)) return;
            var foot = new Vector2(tile.X + 0.5f, tile.Y + 0.5f);
            float ground = GroundHeight(new Vector3(foot.x, 0f, foot.y));
            float left = foot.x + box.Left, right = foot.x + box.Right, front = foot.y + box.Front, back = foot.y + box.Back;
            float eaves = ground + box.Top * (box.Pitched ? 0.65f : 1f), top = ground + box.Top;

            int Corner(float x, float y, float z, Color32 colour)
            {
                AddThingCorner(new Vector3(x, y, z), colour, Vector2.zero, Vector2.zero, foot);
                return thingCorners.Count - 1;
            }

            int a = Corner(left, ground, front, box.Walls), b = Corner(right, ground, front, box.Walls);
            int c = Corner(right, ground, back, box.Walls), d = Corner(left, ground, back, box.Walls);
            int e = Corner(left, eaves, front, box.Walls), f = Corner(right, eaves, front, box.Walls);
            int g = Corner(right, eaves, back, box.Walls), h = Corner(left, eaves, back, box.Walls);
            AddThingFace(a, e, f, b);
            AddThingFace(b, f, g, c);
            AddThingFace(c, g, h, d);
            AddThingFace(d, h, e, a);

            e = Corner(left, eaves, front, box.Roof);
            f = Corner(right, eaves, front, box.Roof);
            g = Corner(right, eaves, back, box.Roof);
            h = Corner(left, eaves, back, box.Roof);
            if (!box.Pitched)
            {
                AddThingFace(e, h, g, f);
                return;
            }
            // The ridge runs the longer way.
            bool alongX = right - left >= back - front;
            float middleX = (left + right) / 2f, middleZ = (front + back) / 2f;
            int one = alongX ? Corner(left, top, middleZ, box.Roof) : Corner(middleX, top, front, box.Roof);
            int two = alongX ? Corner(right, top, middleZ, box.Roof) : Corner(middleX, top, back, box.Roof);
            if (alongX)
            {
                AddThingFace(e, one, two, f);
                AddThingFace(g, two, one, h);
                AddThingFace(e, e, one, h);
                AddThingFace(f, f, g, two);
            }
            else
            {
                AddThingFace(e, h, two, one);
                AddThingFace(f, one, two, g);
                AddThingFace(e, e, one, f);
                AddThingFace(h, h, g, two);
            }
        }

        private void DropThings(Vector2Int block)
        {
            var was = things[block];
            things.Remove(block);
            if (was.Holder == null) return;
            Destroy(was.Mesh);
            Destroy(was.Holder);
        }

        private void DestroyFarThings()
        {
            foreach (var block in things.Values)
            {
                if (block.Mesh != null) Destroy(block.Mesh);
            }
            things.Clear();
            if (farThingsMaterial != null) Destroy(farThingsMaterial);
            if (farPictures != null) Destroy(farPictures);
        }
    }
}
