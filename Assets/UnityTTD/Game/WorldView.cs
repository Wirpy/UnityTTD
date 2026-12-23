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
        private readonly List<Transform> buses = new List<Transform>();
        private Transform[] tiles;
        private Transform parent;

        public void Build(Simulation source)
        {
            simulation = source;
            var map = simulation.Map;
            tiles = new Transform[map.Size * map.Size];

            for (int y = 0; y < map.Size; y++)
            {
                for (int x = 0; x < map.Size; x++) DrawTile(new TileCoord(x, y));
            }
            Refresh();
        }

        /// <summary>Draws a tile again after something on it has changed.</summary>
        public void DrawTile(TileCoord tile)
        {
            var map = simulation.Map;
            int x = tile.X, y = tile.Y, index = y * map.Size + x;
            if (tiles[index] != null) Destroy(tiles[index].gameObject);
            tiles[index] = new GameObject("Tile").transform;
            tiles[index].SetParent(transform, false);
            parent = tiles[index];

            var at = Centre(tile);
            var type = map[tile];
            var ground = type == TileType.Water ? new Color(0.2f, 0.45f, 0.75f)
                : (x + y) % 2 == 0 ? new Color(0.36f, 0.6f, 0.27f) : new Color(0.34f, 0.57f, 0.25f);
            float top = type == TileType.Water ? -0.1f : 0f;
            Shape(PrimitiveType.Cube, at + Vector3.up * (top - 0.1f), new Vector3(1f, 0.2f, 1f), ground);

            if (type == TileType.Road) DrawRoad(tile, at);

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

            if (simulation.StopAt(tile) != null)
            {
                var post = at + new Vector3(0.4f, 0f, 0.4f);
                Shape(PrimitiveType.Cylinder, post + Vector3.up * 0.4f, new Vector3(0.08f, 0.4f, 0.08f), Color.white);
                Shape(PrimitiveType.Cube, post + Vector3.up * 0.9f, new Vector3(0.35f, 0.25f, 0.1f), Color.yellow);
            }
        }

        /// <summary>Draws a tile and those around it, since road joins up with its neighbours.</summary>
        public void DrawAround(TileCoord tile)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var near = tile.Offset(dx, dy);
                    if (simulation.Map.Contains(near)) DrawTile(near);
                }
            }
        }

        /// <summary>A middle piece and an arm towards each tile the road leads to.</summary>
        private void DrawRoad(TileCoord tile, Vector3 at)
        {
            var colour = new Color(0.3f, 0.3f, 0.32f);
            const float width = 0.6f;
            bool onlyDiagonal = true, linked = false;

            foreach (var next in simulation.Map.RoadLinks(tile))
            {
                linked = true;
                if (next.X == tile.X || next.Y == tile.Y) onlyDiagonal = false;
                var half = (Centre(next) - at) * 0.5f;
                var arm = Shape(PrimitiveType.Cube, at + half * 0.5f + Vector3.up * 0.005f,
                    new Vector3(width, 0.02f, PathFinder.StepLength(tile, next) * 0.5f), colour);
                arm.rotation = Quaternion.LookRotation(half);
            }

            var middle = Shape(PrimitiveType.Cube, at + Vector3.up * 0.006f, new Vector3(width, 0.02f, width), colour);
            if (linked && onlyDiagonal) middle.rotation = Quaternion.Euler(0f, 45f, 0f);
        }

        /// <summary>Moves the buses, adding or removing shapes as they are bought and sold.</summary>
        public void Refresh()
        {
            while (buses.Count < simulation.Buses.Count)
            {
                parent = transform;
                buses.Add(Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(0.3f, 0.3f, 0.6f), new Color(0.9f, 0.15f, 0.1f)));
            }
            while (buses.Count > simulation.Buses.Count)
            {
                Destroy(buses[buses.Count - 1].gameObject);
                buses.RemoveAt(buses.Count - 1);
            }

            for (int i = 0; i < buses.Count; i++)
            {
                simulation.Buses[i].GetSegment(out var from, out var to, out var fraction);
                var start = Centre(from);
                var end = Centre(to);
                buses[i].position = Vector3.Lerp(start, end, fraction) + Vector3.up * 0.18f;
                buses[i].rotation = Quaternion.LookRotation(end - start);
            }
        }

        private static Vector3 Centre(TileCoord tile) => new Vector3(tile.X + 0.5f, 0f, tile.Y + 0.5f);

        private Transform Shape(PrimitiveType type, Vector3 position, Vector3 scale, Color colour)
        {
            var shape = GameObject.CreatePrimitive(type);
            Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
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
