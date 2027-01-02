using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Lays what was drawn on a tile at sea level onto the ground. Road, track, field rows,
    /// fences and the like are bent to follow the slope exactly, so that they neither float nor
    /// leave gaps to the next tile. Upright things such as trees and posts are only lifted.
    /// </summary>
    public partial class WorldView
    {
        /// <summary>Anything narrower than this both ways is a post or a lamp, and stays upright.</summary>
        private const float Upright = 0.14f;

        private void Settle(TileCoord tile, Transform holder)
        {
            var map = simulation.Map;
            if (map.IsFlat(tile))
            {
                float height = GroundHeight(Centre(tile));
                holder.position += Vector3.up * height;
                // Bent track beside a slope is laid corner by corner, as on a slope itself.
                if (!BesideSlope(tile)) return;
                foreach (var bent in holder.GetComponentsInChildren<Bent>())
                {
                    bent.transform.position -= Vector3.up * height;
                    Lay(tile, bent.transform);
                }
                return;
            }
            // A copy, as lifting a part puts another in its place.
            var parts = new List<Transform>();
            foreach (Transform part in holder) parts.Add(part);
            foreach (var part in parts) Lay(tile, part);
        }

        private void Lay(TileCoord tile, Transform part)
        {
            var filter = part.GetComponent<MeshFilter>();
            var renderer = part.GetComponent<MeshRenderer>();
            // Moving and switched parts, and whole groups, keep their shape.
            bool keep = part.childCount > 0 || filter == null || renderer == null 
                || part.GetComponent<Standing>() != null || part.GetComponent<KeptApart>() != null;
            if (!keep)
            {
                var size = renderer.bounds.size;
                keep = size.x < Upright && size.z < Upright;
            }
            if (keep)
            {
                Lift(tile, part);
                return;
            }
            var mesh = Drape(tile, filter.sharedMesh, part.localToWorldMatrix, part.GetComponent<Bent>() != null);
            filter.sharedMesh = mesh;
            // The corners are now where they belong in the world.
            var holder = part.parent;
            part.SetParent(null, false);
            part.localPosition = Vector3.zero;
            part.localRotation = Quaternion.identity;
            part.localScale = Vector3.one;
            part.SetParent(holder, true);
            part.gameObject.AddComponent<OwnMesh>().Mesh = mesh;
        }

        /// <summary>
        /// The height to lay a corner of bent track at: that of the ground of the tile it is over,
        /// so that it follows every fold and both lengths meet where it crosses a side. A step far
        /// from the height the length is laid at, as beside a foundation, is left alone.
        /// </summary>
        private float BentHeight(TileCoord over, Vector3 at, float own)
        {
            if (!simulation.Map.Contains(over)) return own;
            float there = HeightOn(over, at.x, at.z);
            return Mathf.Abs(there - own) < LevelHeight * 0.75f ? there : own;
        }

        /// <summary>Lays the lengths of a wide curve on the ground, each from the tile under its middle.</summary>
        private void LayCurve(Transform holder)
        {
            var lengths = holder.GetComponentsInChildren<Bent>();
            foreach (var length in lengths)
            {
                var middle = length.GetComponent<MeshRenderer>().bounds.center;
                var map = simulation.Map;
                var tile = new TileCoord(Mathf.Clamp(Mathf.FloorToInt(middle.x), 0, map.Width - 1),
                    Mathf.Clamp(Mathf.FloorToInt(middle.z), 0, map.Height - 1));
                Lay(tile, length.transform);
            }
        }

        private bool BesideSlope(TileCoord tile)
        {
            var map = simulation.Map;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var next = tile.Offset(dx, dy);
                    if (map.Contains(next) && !map.IsFlat(next)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Raises a part by the height of the ground under it. It is put under a new parent, so
        /// that what moves it about its own place need not know.
        /// </summary>
        private void Lift(TileCoord tile, Transform part)
        {
            var renderer = part.GetComponent<Renderer>();
            var foot = renderer != null && part.childCount == 0 ? renderer.bounds.center : part.position;
            var lift = new GameObject(part.name).transform;
            lift.SetParent(part.parent, false);
            lift.position = Vector3.up * HeightOn(tile, foot.x, foot.z);
            part.SetParent(lift, false);
        }

        /// <summary>The height of a tile's ground, or its foundation's top, at a point.</summary>
        private float HeightOn(TileCoord tile, float x, float z) => simulation.Map.DrawnHeight(tile, x, z) * LevelHeight;

        /// <summary>Divides each face that a line crosses into the part on either side of it.</summary>
        private static void Cut(List<List<(Vector3 at, Vector2 uv, Vector2 cell)>> pieces, System.Func<Vector3, float> line)
        {
            for (int n = pieces.Count - 1; n >= 0; n--)
            {
                var whole = pieces[n];
                bool above = false, below = false;
                foreach (var p in whole)
                {
                    float side = line(p.at);
                    above |= side > 0f;
                    below |= side < 0f;
                }
                if (!above || !below) continue;
                var one = new List<(Vector3 at, Vector2 uv, Vector2 cell)>();
                var other = new List<(Vector3 at, Vector2 uv, Vector2 cell)>();
                for (int i = 0; i < whole.Count; i++)
                {
                    var a = whole[i];
                    var b = whole[(i + 1) % whole.Count];
                    float sa = line(a.at), sb = line(b.at);
                    if (sa >= 0f) one.Add(a);
                    if (sa <= 0f) other.Add(a);
                    if (sa * sb >= 0f) continue;
                    float along = sa / (sa - sb);
                    var cut = (Vector3.Lerp(a.at, b.at, along), Vector2.Lerp(a.uv, b.uv, along), a.cell);
                    one.Add(cut);
                    other.Add(cut);
                }
                pieces[n] = one;
                pieces.Add(other);
            }
        }

        private static TileCoord TileUnder(List<(Vector3 at, Vector2 uv, Vector2 cell)> polygon)
        {
            var middle = Vector3.zero;
            foreach (var p in polygon) middle += p.at;
            middle /= polygon.Count;
            return new TileCoord(Mathf.FloorToInt(middle.x), Mathf.FloorToInt(middle.z));
        }

        /// <summary>
        /// A copy of a mesh, in world places, with every face cut where the ground folds and each
        /// corner raised onto the ground. The fold is the diagonal the ground is split along.
        /// </summary>
        private Mesh Drape(TileCoord tile, Mesh source, Matrix4x4 toWorld, bool bent = false)
        {
            // As in Split: along the level diagonal.
            System.Func<Vector3, float> Fold(TileCoord of)
            {
                bool rising = simulation.Map.FoldsRising(of);
                return p => rising ? (p.x - of.X) - (p.z - of.Y) : (p.x - of.X) + (p.z - of.Y) - 1f;
            }

            var corners = source.vertices;
            var uv = source.uv;
            var cells = source.uv2;
            var outCorners = new List<Vector3>();
            var outUv = new List<Vector2>();
            var outCells = new List<Vector2>();
            var faces = new List<List<int>>();
            bool mirrored = toWorld.determinant < 0f;
            var pieces = new List<List<(Vector3 at, Vector2 uv, Vector2 cell)>>();
            // Bent track may reach past its tile, so it is cut along the sides of the tiles first,
            // and then each part along the fold of the tile it is over.
            var lines = new List<System.Func<Vector3, float>>();
            if (bent)
            {
                for (int i = -1; i <= 2; i++)
                {
                    int x = tile.X + i, z = tile.Y + i;
                    lines.Add(p => p.x - x);
                    lines.Add(p => p.z - z);
                }
            }
            else lines.Add(Fold(tile));
            // The height the whole length is laid about, to tell a step from a slope.
            float laid = 0f;
            if (bent)
            {
                var centre = toWorld.MultiplyPoint3x4(source.bounds.center);
                laid = HeightOn(tile, centre.x, centre.z);
            }
            var over = tile;

            void Add((Vector3 at, Vector2 uv, Vector2 cell) p)
            {
                float height = bent ? BentHeight(over, p.at, laid) : HeightOn(tile, p.at.x, p.at.z);
                outCorners.Add(new Vector3(p.at.x, p.at.y + height, p.at.z));
                outUv.Add(p.uv);
                outCells.Add(p.cell);
            }

            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                var triangles = source.GetTriangles(sub);
                var made = new List<int>();
                faces.Add(made);
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    var corner = new (Vector3 at, Vector2 uv, Vector2 cell)[3];
                    for (int i = 0; i < 3; i++)
                    {
                        int from = triangles[t + i];
                        corner[i] = (toWorld.MultiplyPoint3x4(corners[from]), uv.Length > from ? uv[from] : default,
                            cells.Length > from ? cells[from] : default);
                    }
                    if (mirrored) (corner[1], corner[2]) = (corner[2], corner[1]);

                    pieces.Clear();
                    pieces.Add(new List<(Vector3 at, Vector2 uv, Vector2 cell)>(corner));
                    foreach (var line in lines) Cut(pieces, line);
                    for (int n = bent ? pieces.Count - 1 : -1; n >= 0; n--)
                    {
                        var under = TileUnder(pieces[n]);
                        if (!simulation.Map.Contains(under)) continue;
                        var part = new List<List<(Vector3 at, Vector2 uv, Vector2 cell)>> { pieces[n] };
                        Cut(part, Fold(under));
                        pieces[n] = part[0];
                        for (int i = 1; i < part.Count; i++) pieces.Add(part[i]);
                    }
                    foreach (var polygon in pieces)
                    {
                        if (bent) over = TileUnder(polygon);
                        int first = outCorners.Count;
                        foreach (var p in polygon) Add(p);
                        for (int i = 2; i < polygon.Count; i++)
                        {
                            made.Add(first);
                            made.Add(first + i - 1);
                            made.Add(first + i);
                        }
                    }
                }
            }

            var mesh = new Mesh();
            mesh.SetVertices(outCorners);
            mesh.SetUVs(0, outUv);
            if (cells.Length > 0) mesh.SetUVs(1, outCells);
            mesh.subMeshCount = faces.Count;
            for (int sub = 0; sub < faces.Count; sub++) mesh.SetTriangles(faces[sub], sub);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>Marks a part that stays upright on a slope, such as a tree.</summary>
    internal sealed class Standing : MonoBehaviour
    {
    }

    /// <summary>Marks a length of track bent along its line, whose ends may reach past its tile.</summary>
    internal sealed class Bent : MonoBehaviour
    {
    }

    /// <summary>A mesh made for one object, which goes when the object does.</summary>
    internal sealed class OwnMesh : MonoBehaviour
    {
        public Mesh Mesh;

        private void OnDestroy() => Destroy(Mesh);
    }
}
