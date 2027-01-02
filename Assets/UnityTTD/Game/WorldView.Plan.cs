using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The lines on the ground that show what is about to be built.</summary>
    public partial class WorldView
    {
        private static readonly Color PlanWhite = new Color(0.97f, 0.97f, 0.97f);
        private static readonly Color PlanRed = new Color(0.9f, 0.15f, 0.1f);

        private Transform planShown;
        private readonly List<(Vector2 from, Vector2 to)> planLines = new List<(Vector2, Vector2)>();
        private bool planRefused;
        private IReadOnlyList<TileCoord> planBad;

        /// <summary>Lays lines over the ground, in map coordinates: white, or red for what will be refused.</summary>
        public void ShowPlan(List<(Vector2 from, Vector2 to)> lines, bool refused, IReadOnlyList<TileCoord> bad = null)
        {
            if (planShown != null && refused == planRefused && bad == planBad && lines.Count == planLines.Count)
            {
                bool same = true;
                for (int i = 0; i < lines.Count && same; i++) same = lines[i] == planLines[i];
                if (same) return;
            }
            HidePlan();
            planLines.AddRange(lines);
            planRefused = refused;
            planBad = bad;
            planShown = new GameObject("Plan").transform;
            planShown.SetParent(transform, false);
            var was = parent;
            parent = planShown;
            var map = simulation.Map;
            var inTheWay = bad == null ? null : new HashSet<TileCoord>(bad);
            foreach (var (from, to) in lines)
            {
                var centre = (from + to) / 2f;
                bool red = inTheWay == null ? refused : inTheWay.Contains(new TileCoord(Mathf.FloorToInt(centre.x), Mathf.FloorToInt(centre.y)));
                // In short lengths, so that a long line follows the hills.
                int parts = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) * 2f));
                for (int i = 0; i < parts; i++)
                {
                    var a = Vector2.Lerp(from, to, i / (float)parts);
                    var b = Vector2.Lerp(from, to, (i + 1) / (float)parts);
                    var middle = (a + b) / 2f;
                    if (middle.x < 0f || middle.y < 0f || middle.x > map.Width || middle.y > map.Height) continue;
                    var start = new Vector3(a.x, 0f, a.y);
                    var end = new Vector3(b.x, 0f, b.y);
                    // Read a hair inside each end, where the ground is still the same tile's.
                    start.y = GroundHeight(Vector3.Lerp(start, end, 0.02f)) + 0.1f;
                    end.y = GroundHeight(Vector3.Lerp(end, new Vector3(a.x, 0f, a.y), 0.02f)) + 0.1f;
                    var strip = Shape(PrimitiveType.Cube, (start + end) / 2f, new Vector3(0.05f, 0.02f, Vector3.Distance(start, end) + 0.02f),
                        red ? PlanRed : PlanWhite);
                    strip.rotation = Quaternion.LookRotation(end - start);
                    strip.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            parent = was;
        }

        private Transform groundMarks;
        private string groundMarked = "";

        /// <summary>Outlines tiles: yellow for ground that will be levelled, red for what is in the way.</summary>
        public void ShowGroundMarks(List<TileCoord> tiles, bool blocked)
        {
            var key = $"{blocked} {string.Join(" ", tiles)}";
            if (groundMarks != null && key == groundMarked) return;
            HideGroundMarks();
            groundMarked = key;
            groundMarks = new GameObject("Ground marks").transform;
            groundMarks.SetParent(transform, false);
            var was = parent;
            parent = groundMarks;
            var colour = blocked ? PlanRed : new Color(1f, 0.85f, 0.1f);
            foreach (var tile in tiles)
            {
                var corners = new[] { new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.1f), new Vector2(0.9f, 0.9f), new Vector2(0.1f, 0.9f) };
                for (int i = 0; i < 4; i++)
                {
                    Vector2 a = corners[i], b = corners[(i + 1) % 4];
                    var start = new Vector3(tile.X + a.x, 0f, tile.Y + a.y);
                    var end = new Vector3(tile.X + b.x, 0f, tile.Y + b.y);
                    start.y = GroundHeight(start) + 0.12f;
                    end.y = GroundHeight(end) + 0.12f;
                    var strip = Shape(PrimitiveType.Cube, (start + end) / 2f, new Vector3(0.08f, 0.03f, Vector3.Distance(start, end) + 0.06f), colour);
                    strip.rotation = Quaternion.LookRotation(end - start);
                    strip.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            parent = was;
        }

        public void HideGroundMarks()
        {
            if (groundMarks == null) return;
            Destroy(groundMarks.gameObject);
            groundMarks = null;
        }

        public void HidePlan()
        {
            if (planShown != null) Destroy(planShown.gameObject);
            planShown = null;
            planLines.Clear();
        }
    }
}
