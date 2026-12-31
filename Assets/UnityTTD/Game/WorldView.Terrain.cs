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
        private void DrawGround(TileCoord tile, Color colour, bool water, Transform holder)
        {
            var map = simulation.Map;
            bool wet = water || map[tile] == TileType.ShipDepot;
            float sink = wet ? -0.05f : 0f;
            bool founded = map.HasFoundation(tile);
            Vector3 Corner(int x, int y) => new Vector3(x, (founded ? map.TileHeight(tile) : map.CornerHeight(x, y)) * LevelHeight + sink, y);

            var southWest = Corner(tile.X, tile.Y);
            var northWest = Corner(tile.X, tile.Y + 1);
            var northEast = Corner(tile.X + 1, tile.Y + 1);
            var southEast = Corner(tile.X + 1, tile.Y);

            if (groundMeshes.TryGetValue(tile, out var old)) Destroy(old);
            var mesh = new Mesh { vertices = new[] { southWest, northWest, northEast, southEast } };
            mesh.triangles = Split(southWest, northEast);
            var picture = wet ? "water" : GroundPicture(tile);
            mesh.uv = GroundCorners(tile, picture);
            if (founded) AddFoundationWalls(mesh, tile);
            mesh.RecalculateNormals();
            groundMeshes[tile] = mesh;

            var ground = new GameObject(GroundName);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            var top = TopMaterial(colour, picture);
            var shown = ground.AddComponent<MeshRenderer>();
            if (founded) shown.sharedMaterials = new[] { top, GroundMaterial(Stone) };
            else shown.sharedMaterial = top;
            ground.transform.SetParent(holder, true);
        }

        /// <summary>Split along the level diagonal, so a single raised corner looks like one.</summary>
        private static int[] Split(Vector3 southWest, Vector3 northEast) => Mathf.Approximately(southWest.y, northEast.y)
            ? new[] { 0, 1, 2, 0, 2, 3 }
            : new[] { 0, 1, 3, 1, 2, 3 };

        /// <summary>Where each corner of a tile lies on its ground's picture.</summary>
        private Vector2[] GroundCorners(TileCoord tile, string picture)
        {
            var uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            // Turned one of four ways, so that rough and rocky tiles side by side do not repeat.
            if (picture != "rough" && picture != "rocks") return uv;
            int turn = Mix(tile.X, tile.Y, 42) % 4;
            return new[] { uv[turn], uv[(turn + 1) % 4], uv[(turn + 2) % 4], uv[(turn + 3) % 4] };
        }

        /// <summary>The picture where there is one, or plain colour.</summary>
        private Material TopMaterial(Color colour, string picture)
        {
            var plain = GroundMaterial(colour);
            // Snow, sand and toy ground are plain colour; the grass picture would hide them.
            var textured = picture != null ? models?.Ground(picture, plain) : null;
            return textured != null ? textured : plain;
        }

        /// <summary>Stone sides from the slope up to the level top, as a second part of the mesh.</summary>
        private void AddFoundationWalls(Mesh mesh, TileCoord tile)
        {
            var map = simulation.Map;
            var around = new[] { (tile.X, tile.Y), (tile.X, tile.Y + 1), (tile.X + 1, tile.Y + 1), (tile.X + 1, tile.Y), (tile.X, tile.Y) };
            float top = map.TileHeight(tile) * LevelHeight;
            var vertices = new List<Vector3>(mesh.vertices);
            var uv = new List<Vector2>(mesh.uv);
            var triangles = new List<int>();
            for (int side = 0; side < 4; side++)
            {
                var (ax, ay) = around[side];
                var (bx, by) = around[side + 1];
                int first = vertices.Count;
                vertices.Add(new Vector3(ax, map.CornerHeight(ax, ay) * LevelHeight, ay));
                vertices.Add(new Vector3(bx, map.CornerHeight(bx, by) * LevelHeight, by));
                vertices.Add(new Vector3(bx, top, by));
                vertices.Add(new Vector3(ax, top, ay));
                for (int i = 0; i < 4; i++) uv.Add(new Vector2(0.5f, 0.5f)); // Not an edge, so no wall in the underground view.
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            var ground = mesh.triangles;
            mesh.vertices = vertices.ToArray();
            mesh.uv = uv.ToArray();
            mesh.subMeshCount = 2;
            mesh.SetTriangles(ground, 0);
            mesh.SetTriangles(triangles, 1);
        }

        private Material GroundMaterial(Color colour)
        {
            if (materials.TryGetValue(colour, out var material)) return material;
            if (groundTemplate == null) groundTemplate = new Material(Resources.Load<Shader>("Plain/Plain"));
            material = new Material(groundTemplate) { color = colour, enableInstancing = true };
            materials.Add(colour, material);
            return material;
        }
    }
}
