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
        /// The height to lay a corner of bent track at, given that of this tile's ground there.
        /// Where track crosses a side at a slant its end reaches over onto the next tile, and
        /// there it takes that tile's ground, so that both lengths of it meet. A step far from
        /// this tile's height, as beside a foundation, is left alone.
        /// </summary>
        private float BentHeight(TileCoord tile, Vector3 at, float own)
        {
            if (at.x >= tile.X && at.x <= tile.X + 1 && at.z >= tile.Y && at.z <= tile.Y + 1) return own;
            if (!simulation.Map.Contains(new TileCoord(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z)))) return own;
            float there = GroundHeight(at);
            return Mathf.Abs(there - own) < LevelHeight * 0.5f ? there : own;
        }

        private bool BesideSlope(TileCoord tile)
        {
            var map = simulation.Map;
            foreach (var next in map.Neighbours(tile))
            {
                if (!map.IsFlat(next)) return true;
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

        /// <summary>
        /// The height of a tile's ground at a point, as the two flat halves of it that are drawn
        /// lie, carried on level beyond its edges.
        /// </summary>
        private float HeightOn(TileCoord tile, float x, float z)
        {
            var map = simulation.Map;
            float fx = Mathf.Clamp01(x - tile.X), fz = Mathf.Clamp01(z - tile.Y);
            int sw = map.CornerHeight(tile.X, tile.Y), se = map.CornerHeight(tile.X + 1, tile.Y);
            int nw = map.CornerHeight(tile.X, tile.Y + 1), ne = map.CornerHeight(tile.X + 1, tile.Y + 1);
            float height;
            if (sw == ne) height = fx >= fz ? sw + (se - sw) * fx + (ne - se) * fz : sw + (ne - nw) * fx + (nw - sw) * fz;
            else height = fx + fz <= 1f ? sw + (se - sw) * fx + (nw - sw) * fz : ne + (nw - ne) * (1f - fx) + (se - ne) * (1f - fz);
            return height * LevelHeight;
        }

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

        /// <summary>
        /// A copy of a mesh, in world places, with every face cut where the ground folds and each
        /// corner raised onto the ground. The fold is the diagonal the ground is split along.
        /// </summary>
        private Mesh Drape(TileCoord tile, Mesh source, Matrix4x4 toWorld, bool bent = false)
        {
            var map = simulation.Map;
            // As in Split: along the level diagonal.
            bool rising = map.CornerHeight(tile.X, tile.Y) == map.CornerHeight(tile.X + 1, tile.Y + 1);
            float Side(Vector3 p) => rising ? (p.x - tile.X) - (p.z - tile.Y) : (p.x - tile.X) + (p.z - tile.Y) - 1f;

            var corners = source.vertices;
            var uv = source.uv;
            var cells = source.uv2;
            var outCorners = new List<Vector3>();
            var outUv = new List<Vector2>();
            var outCells = new List<Vector2>();
            var faces = new List<List<int>>();
            bool mirrored = toWorld.determinant < 0f;
            var pieces = new List<List<(Vector3 at, Vector2 uv, Vector2 cell)>>();
            // Bent track may reach past its tile, where the ground turns another way.
            var lines = new List<System.Func<Vector3, float>> { Side };
            if (bent)
            {
                lines.Add(p => p.x - tile.X);
                lines.Add(p => p.x - tile.X - 1f);
                lines.Add(p => p.z - tile.Y);
                lines.Add(p => p.z - tile.Y - 1f);
            }

            void Add((Vector3 at, Vector2 uv, Vector2 cell) p)
            {
                float height = HeightOn(tile, p.at.x, p.at.z);
                if (bent) height = BentHeight(tile, p.at, height);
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
                    foreach (var polygon in pieces)
                    {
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
