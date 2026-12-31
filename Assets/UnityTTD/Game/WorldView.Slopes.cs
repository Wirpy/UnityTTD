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
                holder.position += Vector3.up * GroundHeight(Centre(tile));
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
            var mesh = Drape(tile, filter.sharedMesh, part.localToWorldMatrix);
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

        /// <summary>
        /// A copy of a mesh, in world places, with every face cut where the ground folds and each
        /// corner raised onto the ground. The fold is the diagonal the ground is split along.
        /// </summary>
        private Mesh Drape(TileCoord tile, Mesh source, Matrix4x4 toWorld)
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
            var polygon = new List<(Vector3 at, Vector2 uv, Vector2 cell)>(4);

            void Add((Vector3 at, Vector2 uv, Vector2 cell) p)
            {
                outCorners.Add(new Vector3(p.at.x, p.at.y + HeightOn(tile, p.at.x, p.at.z), p.at.z));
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

                    foreach (float keep in new[] { 1f, -1f })
                    {
                        polygon.Clear();
                        for (int i = 0; i < 3; i++)
                        {
                            var a = corner[i];
                            var b = corner[(i + 1) % 3];
                            float sa = Side(a.at) * keep, sb = Side(b.at) * keep;
                            if (sa >= 0f) polygon.Add(a);
                            if (sa * sb >= 0f) continue;
                            float along = sa / (sa - sb);
                            polygon.Add((Vector3.Lerp(a.at, b.at, along), Vector2.Lerp(a.uv, b.uv, along), a.cell));
                        }
                        if (polygon.Count < 3) continue;
                        // A face lying along the fold is on both sides; keep it once.
                        if (keep < 0f && Side(corner[0].at) == 0f && Side(corner[1].at) == 0f && Side(corner[2].at) == 0f) continue;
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

    /// <summary>A mesh made for one object, which goes when the object does.</summary>
    internal sealed class OwnMesh : MonoBehaviour
    {
        public Mesh Mesh;

        private void OnDestroy() => Destroy(Mesh);
    }
}
