using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>What the controls need of the view: where a vehicle is, a station's reach, and seeing through things.</summary>
    public partial class WorldView
    {
        private const string SeeName = "See:";
        private static readonly string[] SeeNames = NamesOfKinds();
        private static readonly int Fade = Shader.PropertyToID("_Fade");

        private SeeOptions see = new SeeOptions();
        private Transform reachShown;
        private (TileCoord, TileCoord, (TileCoord, TileCoord)?) reachBounds;
        private readonly List<Mesh> reachMeshes = new List<Mesh>();

        private static string[] NamesOfKinds()
        {
            var names = new string[SeeOptions.Count];
            for (int i = 0; i < names.Length; i++) names[i] = SeeName + (char)('a' + i);
            return names;
        }

        /// <summary>Where a vehicle is drawn, or null while it is out of sight.</summary>
        public Vector3? PositionOf(IVehicle vehicle)
        {
            foreach (var (drawn, shape) in DrawnVehicles())
            {
                if (drawn == vehicle && shape != null && shape.gameObject.activeInHierarchy) return shape.position;
            }
            return null;
        }

        /// <summary>Which sorts of thing are seen through or hidden. Call again after changing it.</summary>
        public void Show(SeeOptions options)
        {
            see = options;
            foreach (var part in GetComponentsInChildren<Transform>(true))
            {
                var name = part.name;
                if (name.Length == SeeName.Length + 1 && name.StartsWith(SeeName)) SeePart(part, (SeeKind)(name[SeeName.Length] - 'a'));
            }
        }

        /// <summary>
        /// Says what sort of thing has been added under a holder since it had this many parts.
        /// Parts that have been told already, such as wires on a bridge, stay as they were.
        /// </summary>
        private void Mark(Transform holder, int from, SeeKind kind)
        {
            for (int i = from; i < holder.childCount; i++)
            {
                var part = holder.GetChild(i);
                if (part.name.StartsWith(SeeName)) continue;
                part.name = SeeNames[(int)kind];
                if (see[kind] != SeeMode.Solid) SeePart(part, kind);
            }
        }

        private void SeePart(Transform part, SeeKind kind)
        {
            var mode = see[kind];
            foreach (var renderer in part.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = mode != SeeMode.Hidden;
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetFloat(Fade, mode == SeeMode.SeeThrough || Underground ? 1f : 0f);
                renderer.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// Marks a station's coverage area on the ground, as in OpenTTD: every tile it reaches
        /// outlined in blue, and those the station itself stands on in white.
        /// </summary>
        public void ShowReach(TileCoord low, TileCoord high, (TileCoord low, TileCoord high)? station = null)
        {
            if (reachShown != null && reachBounds.Equals((low, high, station))) return;
            HideReach();
            reachBounds = (low, high, station);
            reachShown = new GameObject("Reach").transform;
            reachShown.SetParent(transform, false);
            var map = simulation.Map;
            int left = Mathf.Max(0, low.X), right = Mathf.Min(map.Width, high.X + 1);
            int bottom = Mathf.Max(0, low.Y), top = Mathf.Min(map.Height, high.Y + 1);
            bool Own(int x, int z) => station.HasValue && x >= station.Value.low.X && x <= station.Value.high.X
                && z >= station.Value.low.Y && z <= station.Value.high.Y;
            var outline = new List<Vector3>();
            var inside = new List<Vector3>();
            var own = new List<Vector3>();
            for (int x = left; x < right; x++)
            {
                for (int z = bottom; z <= top; z++)
                {
                    var a = new Vector3(x, 0f, z);
                    var b = new Vector3(x + 1, 0f, z);
                    bool edge = z == bottom || z == top;
                    if (Own(x, z) || Own(x, z - 1)) ReachEdge(own, a, b, 0.09f);
                    else ReachEdge(edge ? outline : inside, a, b, edge ? 0.09f : 0.05f);
                }
            }
            for (int z = bottom; z < top; z++)
            {
                for (int x = left; x <= right; x++)
                {
                    var a = new Vector3(x, 0f, z);
                    var b = new Vector3(x, 0f, z + 1);
                    bool edge = x == left || x == right;
                    if (Own(x, z) || Own(x - 1, z)) ReachEdge(own, a, b, 0.09f);
                    else ReachEdge(edge ? outline : inside, a, b, edge ? 0.09f : 0.05f);
                }
            }
            ReachLines(outline, ReachBlue);
            ReachLines(inside, ReachBlue);
            ReachLines(own, Color.white);
        }

        private static readonly Color ReachBlue = new Color(0.3f, 0.45f, 1f);

        /// <summary>The four corners of a flat strip along one side of a tile.</summary>
        private void ReachEdge(List<Vector3> corners, Vector3 a, Vector3 b, float width)
        {
            // A hair inside the edge, where the ground is still this tile's.
            var inwards = (b - a) * 0.02f;
            a.y = GroundHeight(a + inwards) + 0.09f;
            b.y = GroundHeight(b - inwards) + 0.09f;
            var side = Vector3.Cross(Vector3.up, b - a).normalized * (width / 2f);
            corners.Add(a - side);
            corners.Add(a + side);
            corners.Add(b + side);
            corners.Add(b - side);
        }

        /// <summary>One shape for all the strips of a colour: a large area has far too many to make each alone.</summary>
        private void ReachLines(List<Vector3> corners, Color colour)
        {
            if (corners.Count == 0) return;
            var triangles = new int[corners.Count / 4 * 6];
            for (int i = 0, t = 0; i < corners.Count; i += 4)
            {
                foreach (int corner in new[] { 0, 3, 2, 0, 2, 1 }) triangles[t++] = i + corner;
            }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(corners);
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            reachMeshes.Add(mesh);
            var lines = new GameObject("Reach lines", typeof(MeshFilter), typeof(MeshRenderer));
            lines.transform.SetParent(reachShown, false);
            lines.GetComponent<MeshFilter>().sharedMesh = mesh;
            var drawn = lines.GetComponent<MeshRenderer>();
            drawn.sharedMaterial = GroundMaterial(colour);
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void HideReach()
        {
            if (reachShown != null) Destroy(reachShown.gameObject);
            reachShown = null;
            foreach (var mesh in reachMeshes) Destroy(mesh);
            reachMeshes.Clear();
        }
    }
}
