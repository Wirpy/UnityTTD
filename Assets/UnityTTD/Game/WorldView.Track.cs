using System.Collections.Generic;
using UnityEngine;

namespace UnityTTD.Game
{
    /// <summary>Track models bent to the line they lie along, so that curves have no gaps.</summary>
    public partial class WorldView
    {
        /// <summary>The longest a face is left along the track, so that it can follow a bend.</summary>
        private const float BendLength = 0.07f;

        private Mesh trackSource;
        private Vector3[] trackCorners;
        private Vector2[] trackUvs, trackCells;
        private int[] trackFaces;

        /// <summary>
        /// Lays one length of track from one place along a line to another. Every corner of the
        /// model is moved onto the line, so that neighbouring lengths share their ends exactly.
        /// </summary>
        private void PutBentTrack(System.Func<float, Vector3> point, float from, float to, bool onGround)
        {
            var shape = models.Add(TrackLength, parent, Vector3.zero);
            var filter = shape.GetComponent<MeshFilter>();
            if (filter.sharedMesh != trackSource) CutTrack(filter.sharedMesh);

            var corners = new Vector3[trackCorners.Length];
            for (int i = 0; i < corners.Length; i++)
            {
                var corner = trackCorners[i];
                float t = Mathf.LerpUnclamped(from, to, corner.z / TrackLengthTiles + 0.5f);
                // The way the line runs here, taken just inside it.
                float near = Mathf.Clamp(t, 0.01f, 0.99f);
                var along = point(near + 0.01f) - point(near - 0.01f);
                var across = Vector3.Cross(Vector3.up, along.normalized);
                corners[i] = point(Mathf.Clamp01(t)) + across * corner.x + Vector3.up * corner.y;
                // Laid flat; it is put on the ground corner by corner afterwards.
                if (onGround) corners[i].y = corner.y;
            }

            var mesh = new Mesh { vertices = corners, uv = trackUvs, triangles = trackFaces };
            if (trackCells.Length > 0) mesh.uv2 = trackCells;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            shape.gameObject.AddComponent<OwnMesh>().Mesh = mesh;
            shape.gameObject.AddComponent<Bent>();
        }

        /// <summary>Cuts the faces of the track model that are too long to bend into shorter ones.</summary>
        private void CutTrack(Mesh source)
        {
            trackSource = source;
            var corners = new List<Vector3>(source.vertices);
            var uvs = new List<Vector2>(source.uv);
            var cells = new List<Vector2>(source.uv2);
            var faces = new List<int>();
            var waiting = new Stack<(int a, int b, int c)>();
            var triangles = source.triangles;
            for (int t = 0; t < triangles.Length; t += 3) waiting.Push((triangles[t], triangles[t + 1], triangles[t + 2]));

            float Span(int a, int b) => Mathf.Abs(corners[a].z - corners[b].z);
            while (waiting.Count > 0)
            {
                var (a, b, c) = waiting.Pop();
                // Turned so that the side from a to b is the longest along the track.
                if (Span(b, c) > Span(a, b) && Span(b, c) >= Span(c, a)) (a, b, c) = (b, c, a);
                else if (Span(c, a) > Span(a, b)) (a, b, c) = (c, a, b);
                if (Span(a, b) <= BendLength)
                {
                    faces.Add(a);
                    faces.Add(b);
                    faces.Add(c);
                    continue;
                }
                int middle = corners.Count;
                corners.Add((corners[a] + corners[b]) / 2f);
                if (uvs.Count > 0) uvs.Add((uvs[a] + uvs[b]) / 2f);
                if (cells.Count > 0) cells.Add(cells[a]);
                waiting.Push((a, middle, c));
                waiting.Push((middle, b, c));
            }
            trackCorners = corners.ToArray();
            trackUvs = uvs.ToArray();
            trackCells = cells.ToArray();
            trackFaces = faces.ToArray();
        }
    }
}
