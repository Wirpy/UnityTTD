using System.Collections.Generic;
using UnityEngine;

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

        /// <summary>Lays lines over the ground, in map coordinates: white, or red for what will be refused.</summary>
        public void ShowPlan(List<(Vector2 from, Vector2 to)> lines, bool refused)
        {
            if (planShown != null && refused == planRefused && lines.Count == planLines.Count)
            {
                bool same = true;
                for (int i = 0; i < lines.Count && same; i++) same = lines[i] == planLines[i];
                if (same) return;
            }
            HidePlan();
            planLines.AddRange(lines);
            planRefused = refused;
            planShown = new GameObject("Plan").transform;
            planShown.SetParent(transform, false);
            var was = parent;
            parent = planShown;
            var map = simulation.Map;
            foreach (var (from, to) in lines)
            {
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
                        refused ? PlanRed : PlanWhite);
                    strip.rotation = Quaternion.LookRotation(end - start);
                    strip.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            parent = was;
        }

        public void HidePlan()
        {
            if (planShown != null) Destroy(planShown.gameObject);
            planShown = null;
            planLines.Clear();
        }
    }
}
