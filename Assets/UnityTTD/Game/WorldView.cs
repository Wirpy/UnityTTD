using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Draws the simulation with simple shapes. One tile is one unit.</summary>
    public class WorldView : MonoBehaviour
    {
        private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        private Simulation simulation;
        private Transform bus;

        public void Build(Simulation source)
        {
            simulation = source;
            var map = simulation.Map;

            for (int y = 0; y < map.Size; y++)
            {
                for (int x = 0; x < map.Size; x++)
                {
                    var tile = new TileCoord(x, y);
                    var at = Centre(tile);
                    var type = map[tile];

                    var ground = type == TileType.Water ? new Color(0.2f, 0.45f, 0.75f)
                        : type == TileType.Road ? new Color(0.3f, 0.3f, 0.32f)
                        : (x + y) % 2 == 0 ? new Color(0.36f, 0.6f, 0.27f) : new Color(0.34f, 0.57f, 0.25f);
                    float top = type == TileType.Water ? -0.1f : 0f;
                    Shape(PrimitiveType.Cube, at + Vector3.up * (top - 0.1f), new Vector3(1f, 0.2f, 1f), ground);

                    if (type == TileType.House)
                    {
                        float height = 0.4f + (x * 7 + y * 13) % 4 * 0.15f;
                        Shape(PrimitiveType.Cube, at + Vector3.up * (height / 2f), new Vector3(0.7f, height, 0.7f), new Color(0.85f, 0.75f, 0.6f));
                        Shape(PrimitiveType.Cube, at + Vector3.up * (height + 0.06f), new Vector3(0.78f, 0.12f, 0.78f), new Color(0.65f, 0.25f, 0.2f));
                    }
                    else if (type == TileType.Trees)
                    {
                        Shape(PrimitiveType.Sphere, at + Vector3.up * 0.3f, new Vector3(0.5f, 0.6f, 0.5f), new Color(0.15f, 0.36f, 0.16f));
                    }
                }
            }

            foreach (var stop in simulation.Stops)
            {
                var post = Centre(stop.Tile) + new Vector3(0.4f, 0f, 0.4f);
                Shape(PrimitiveType.Cylinder, post + Vector3.up * 0.4f, new Vector3(0.08f, 0.4f, 0.08f), Color.white);
                Shape(PrimitiveType.Cube, post + Vector3.up * 0.9f, new Vector3(0.35f, 0.25f, 0.1f), Color.yellow);
            }

            bus = Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(0.3f, 0.3f, 0.6f), new Color(0.9f, 0.15f, 0.1f));
            Refresh();
        }

        public void Refresh()
        {
            simulation.Bus.GetSegment(out var from, out var to, out var fraction);
            var start = Centre(from);
            var end = Centre(to);
            bus.position = Vector3.Lerp(start, end, fraction) + Vector3.up * 0.18f;
            bus.rotation = Quaternion.LookRotation(end - start);
        }

        private static Vector3 Centre(TileCoord tile) => new Vector3(tile.X + 0.5f, 0f, tile.Y + 0.5f);

        private Transform Shape(PrimitiveType type, Vector3 position, Vector3 scale, Color colour)
        {
            var shape = GameObject.CreatePrimitive(type);
            Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(transform, false);
            shape.transform.position = position;
            shape.transform.localScale = scale;

            var renderer = shape.GetComponent<Renderer>();
            if (!materials.TryGetValue(colour, out var material))
            {
                // Copy the default material so it suits whichever render pipeline the project uses.
                material = new Material(renderer.sharedMaterial) { color = colour, enableInstancing = true };
                materials.Add(colour, material);
            }
            renderer.sharedMaterial = material;
            return shape.transform;
        }

        private void OnDestroy()
        {
            foreach (var material in materials.Values) Destroy(material);
        }
    }
}
