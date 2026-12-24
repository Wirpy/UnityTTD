using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Draws the ground and puts things on top of it.</summary>
    public partial class WorldView
    {
        /// <summary>How tall one level of land is drawn. A tile is 1 across.</summary>
        public const float LevelHeight = 0.35f;

        private readonly Dictionary<TileCoord, Mesh> groundMeshes = new Dictionary<TileCoord, Mesh>();
        private Material groundTemplate;

        /// <summary>The height of the ground under a point of the world.</summary>
        public float GroundHeight(Vector3 point) => simulation.Map.SurfaceHeight(point.x, point.z) * LevelHeight;

        private Vector3 OnGround(Vector3 point) => point + Vector3.up * GroundHeight(point);

        /// <summary>
        /// Lifts what was drawn on a tile at sea level up to the ground, tipping it if the tile
        /// is a slope that road or track can climb.
        /// </summary>
        private void Settle(TileCoord tile, Transform drawn)
        {
            var map = simulation.Map;
            var centre = Centre(tile);
            var slope = map.SlopeAt(tile);
            if (slope == Slope.AlongX || slope == Slope.AlongY)
            {
                bool east = slope == Slope.AlongX;
                int rise = east
                    ? map.CornerHeight(tile.X + 1, tile.Y) - map.CornerHeight(tile.X, tile.Y)
                    : map.CornerHeight(tile.X, tile.Y + 1) - map.CornerHeight(tile.X, tile.Y);
                float angle = Mathf.Atan(rise * LevelHeight) * Mathf.Rad2Deg;
                // Turning about the north axis lifts the east side; about the east axis, it lowers the north.
                drawn.RotateAround(centre, east ? Vector3.forward : Vector3.right, east ? angle : -angle);
            }
            drawn.position += Vector3.up * GroundHeight(centre);
        }

        /// <summary>One four-cornered piece of ground, following the corner heights.</summary>
        private void DrawGround(TileCoord tile, Color colour, Transform holder)
        {
            var map = simulation.Map;
            float sink = map[tile] == TileType.Water ? -0.05f : 0f;
            Vector3 Corner(int x, int y) => new Vector3(x, map.CornerHeight(x, y) * LevelHeight + sink, y);

            var southWest = Corner(tile.X, tile.Y);
            var northWest = Corner(tile.X, tile.Y + 1);
            var northEast = Corner(tile.X + 1, tile.Y + 1);
            var southEast = Corner(tile.X + 1, tile.Y);

            if (groundMeshes.TryGetValue(tile, out var old)) Destroy(old);
            var mesh = new Mesh { vertices = new[] { southWest, northWest, northEast, southEast } };
            // Split along the level diagonal, so a single raised corner looks like one.
            mesh.triangles = Mathf.Approximately(southWest.y, northEast.y)
                ? new[] { 0, 1, 2, 0, 2, 3 }
                : new[] { 0, 1, 3, 1, 2, 3 };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            mesh.RecalculateNormals();
            groundMeshes[tile] = mesh;

            var ground = new GameObject("Ground");
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            var plain = GroundMaterial(colour);
            // Snow, sand and toy ground are plain colour; the grass picture would hide them.
            bool water = map[tile] == TileType.Water;
            var textured = water || PlainGrass(tile) ? models?.Ground(water ? "water" : "grass", plain) : null;
            ground.AddComponent<MeshRenderer>().sharedMaterial = textured != null ? textured : plain;
            ground.transform.SetParent(holder, true);
        }

        private Material GroundMaterial(Color colour)
        {
            if (materials.TryGetValue(colour, out var material)) return material;
            if (groundTemplate == null)
            {
                var sample = GameObject.CreatePrimitive(PrimitiveType.Cube);
                groundTemplate = sample.GetComponent<Renderer>().sharedMaterial;
                Destroy(sample);
            }
            material = new Material(groundTemplate) { color = colour, enableInstancing = true };
            materials.Add(colour, material);
            return material;
        }
    }
}
