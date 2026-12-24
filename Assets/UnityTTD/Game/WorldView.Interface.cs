using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>What the controls need of the view: where a vehicle is, a station's reach, and see-through buildings.</summary>
    public partial class WorldView
    {
        private const string SceneryName = "Scenery";
        private static readonly int Fade = Shader.PropertyToID("_Fade");

        private bool seeThrough;
        private Transform reachShown;
        private (TileCoord, TileCoord) reachBounds;

        /// <summary>Where a vehicle is drawn, or null while it is out of sight.</summary>
        public Vector3? PositionOf(IVehicle vehicle)
        {
            foreach (var (drawn, shape) in DrawnVehicles())
            {
                if (drawn == vehicle && shape != null && shape.gameObject.activeInHierarchy) return shape.position;
            }
            return null;
        }

        /// <summary>Lets houses, trees and industries be seen through.</summary>
        public bool SeeThrough
        {
            set
            {
                seeThrough = value;
                foreach (var part in GetComponentsInChildren<Transform>(true))
                {
                    if (part.name == SceneryName) SeeThroughPart(part);
                }
            }
        }

        /// <summary>Marks what has been added under a holder since it had this many parts as scenery.</summary>
        private void MarkScenery(Transform holder, int from)
        {
            for (int i = from; i < holder.childCount; i++)
            {
                var part = holder.GetChild(i);
                part.name = SceneryName;
                if (seeThrough) SeeThroughPart(part);
            }
        }

        private void SeeThroughPart(Transform part)
        {
            foreach (var renderer in part.GetComponentsInChildren<Renderer>(true))
            {
                // The models can be drawn thin; the plain shapes are just left out.
                if (renderer.sharedMaterial != null && renderer.sharedMaterial.shader.name == "UnityTTD/Painted")
                {
                    var block = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(block);
                    block.SetFloat(Fade, seeThrough ? 1f : 0f);
                    renderer.SetPropertyBlock(block);
                }
                else renderer.enabled = !seeThrough;
            }
        }

        /// <summary>A white line along the ground around a rectangle of tiles.</summary>
        public void ShowReach(TileCoord low, TileCoord high)
        {
            if (reachShown != null && reachBounds.Equals((low, high))) return;
            HideReach();
            reachBounds = (low, high);
            reachShown = new GameObject("Reach").transform;
            reachShown.SetParent(transform, false);
            var was = parent;
            parent = reachShown;
            var map = simulation.Map;
            int left = Mathf.Max(0, low.X), right = Mathf.Min(map.Width, high.X + 1);
            int bottom = Mathf.Max(0, low.Y), top = Mathf.Min(map.Height, high.Y + 1);
            for (int x = left; x < right; x++)
            {
                ReachEdge(new Vector3(x, 0f, bottom), new Vector3(x + 1, 0f, bottom));
                ReachEdge(new Vector3(x, 0f, top), new Vector3(x + 1, 0f, top));
            }
            for (int z = bottom; z < top; z++)
            {
                ReachEdge(new Vector3(left, 0f, z), new Vector3(left, 0f, z + 1));
                ReachEdge(new Vector3(right, 0f, z), new Vector3(right, 0f, z + 1));
            }
            parent = was;
        }

        private void ReachEdge(Vector3 a, Vector3 b)
        {
            // A hair inside the edge, where the ground is still this tile's.
            var inwards = (b - a) * 0.02f;
            a.y = GroundHeight(a + inwards) + 0.08f;
            b.y = GroundHeight(b - inwards) + 0.08f;
            var strip = Shape(PrimitiveType.Cube, (a + b) / 2f, new Vector3(0.06f, 0.04f, Vector3.Distance(a, b)), Color.white);
            strip.rotation = Quaternion.LookRotation(b - a);
        }

        public void HideReach()
        {
            if (reachShown != null) Destroy(reachShown.gameObject);
            reachShown = null;
        }
    }
}
