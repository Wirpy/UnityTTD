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
        private readonly List<Transform[]> trains = new List<Transform[]>();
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

        /// <summary>Track joins up with its neighbours, so a change can alter how they look.</summary>
        public void DrawTileAndNeighbours(TileCoord tile)
        {
            DrawTile(tile);
            foreach (var next in simulation.Map.Neighbours(tile)) DrawTile(next);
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

            if (type == TileType.Rail) DrawTrack(tile, at);

            if (simulation.RailStationAt(tile) != null)
            {
                Shape(PrimitiveType.Cube, at + new Vector3(0.38f, 0.06f, 0.38f), new Vector3(0.24f, 0.12f, 0.24f), Color.gray);
                Shape(PrimitiveType.Cube, at + new Vector3(0.38f, 0.3f, 0.38f), new Vector3(0.22f, 0.36f, 0.22f), new Color(0.2f, 0.35f, 0.7f));
            }

            if (simulation.StopAt(tile) != null)
            {
                var post = at + new Vector3(0.4f, 0f, 0.4f);
                Shape(PrimitiveType.Cylinder, post + Vector3.up * 0.4f, new Vector3(0.08f, 0.4f, 0.08f), Color.white);
                Shape(PrimitiveType.Cube, post + Vector3.up * 0.9f, new Vector3(0.35f, 0.25f, 0.1f), Color.yellow);
            }
        }

        /// <summary>Draws track from the middle of a tile towards each side that has track beyond it.</summary>
        private void DrawTrack(TileCoord tile, Vector3 at)
        {
            var sides = new List<Vector3>();
            foreach (var next in simulation.Map.Neighbours(tile))
            {
                if (simulation.Map[next] == TileType.Rail) sides.Add(Centre(next) - at);
            }
            if (sides.Count == 0) sides.Add(Vector3.right);
            if (sides.Count == 1) sides.Add(-sides[0]);

            var sleeper = new Color(0.35f, 0.25f, 0.18f);
            var steel = new Color(0.72f, 0.72f, 0.76f);
            foreach (var side in sides)
            {
                var across = new Vector3(side.z, 0f, side.x);
                var alongX = side.x != 0f;
                foreach (float distance in new[] { 0.12f, 0.37f })
                {
                    var size = alongX ? new Vector3(0.09f, 0.03f, 0.5f) : new Vector3(0.5f, 0.03f, 0.09f);
                    Shape(PrimitiveType.Cube, at + side * distance + Vector3.up * 0.015f, size, sleeper);
                }
                foreach (float offset in new[] { -0.14f, 0.14f })
                {
                    var size = alongX ? new Vector3(0.5f, 0.04f, 0.04f) : new Vector3(0.04f, 0.04f, 0.5f);
                    Shape(PrimitiveType.Cube, at + side * 0.25f + across * offset + Vector3.up * 0.045f, size, steel);
                }
            }
        }

        private void RefreshTrains()
        {
            while (trains.Count < simulation.Trains.Count)
            {
                parent = transform;
                var cars = new Transform[Train.Cars];
                for (int i = 0; i < cars.Length; i++)
                {
                    var colour = i == 0 || i == cars.Length - 1 ? new Color(0.12f, 0.2f, 0.55f) : new Color(0.85f, 0.85f, 0.8f);
                    cars[i] = Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(0.28f, 0.3f, 0.4f), colour);
                }
                trains.Add(cars);
            }
            while (trains.Count > simulation.Trains.Count)
            {
                foreach (var car in trains[trains.Count - 1]) Destroy(car.gameObject);
                trains.RemoveAt(trains.Count - 1);
            }

            for (int i = 0; i < trains.Count; i++)
            {
                for (int car = 0; car < Train.Cars; car++)
                {
                    simulation.Trains[i].GetCar(car, out var from, out var to, out var fraction);
                    Place(trains[i][car], from, to, fraction, 0.22f);
                }
            }
        }

        private static void Place(Transform vehicle, TileCoord from, TileCoord to, float fraction, float height)
        {
            var start = Centre(from);
            var end = Centre(to);
            vehicle.position = Vector3.Lerp(start, end, fraction) + Vector3.up * height;
            vehicle.rotation = Quaternion.LookRotation(end - start);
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
                Place(buses[i], from, to, fraction, 0.18f);
            }

            RefreshTrains();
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
