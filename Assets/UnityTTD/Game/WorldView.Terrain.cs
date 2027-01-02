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
        private static readonly Color WaterGround = new Color(0.2f, 0.45f, 0.75f);

        private readonly Dictionary<TileCoord, Mesh> groundMeshes = new Dictionary<TileCoord, Mesh>();
        /// <summary>
        /// The shapes of plain tiles, each made once and used by every tile of that shape and picture.
        /// Making a shape for every tile was a large part of the time a square took to draw.
        /// </summary>
        private readonly Dictionary<(int Heights, int Walls, Vector2 First, Vector2 Second), Mesh> sharedGrounds =
            new Dictionary<(int, int, Vector2, Vector2), Mesh>();
        private Material groundTemplate;

        /// <summary>The height of the ground under a point of the world.</summary>
        public float GroundHeight(Vector3 point) => simulation.Map.SurfaceHeight(point.x, point.z) * LevelHeight;

        private Vector3 OnGround(Vector3 point) => point + Vector3.up * GroundHeight(point);

        /// <summary>One four-cornered piece of ground, following the corner heights.</summary>
        private void DrawGround(TileCoord tile, Color colour, bool water, Transform holder)
        {
            var map = simulation.Map;
            bool wet = water || map[tile] == TileType.ShipDepot;
            float sink = wet ? -WaterSink : 0f;
            bool founded = map.HasFoundation(tile);
            Vector3 Corner(int x, int y) => new Vector3(x, map.SurfaceCorner(tile, x, y) * LevelHeight + sink, y);

            var southWest = Corner(tile.X, tile.Y);
            var northWest = Corner(tile.X, tile.Y + 1);
            var northEast = Corner(tile.X + 1, tile.Y + 1);
            var southEast = Corner(tile.X + 1, tile.Y);

            if (groundMeshes.TryGetValue(tile, out var old))
            {
                Destroy(old);
                groundMeshes.Remove(tile);
            }
            var picture = wet ? "water" : GroundPicture(tile);
            var uv = GroundCorners(tile, picture);
            int banks = wet ? Banks(tile) : 0;
            int walls = wet && map[tile] != TileType.ShipDepot ? LandSides(tile) : 0;
            // A bank across a corner takes the place of the walls of its two sides.
            for (int i = 0; i < 4; i++)
            {
                if ((banks & 1 << i) != 0) walls &= ~(1 << i | 1 << (i + 3) % 4);
            }
            bool shared = !founded && banks == 0;
            var foot = Vector3.zero;
            Mesh mesh = null;
            var shape = (Heights: 0, Walls: walls, First: uv[0], Second: uv[1]);
            if (shared)
            {
                // Made around its own corner of the map, at the height of the south-west one.
                foot = southWest - Vector3.up * sink;
                southWest -= foot;
                northWest -= foot;
                northEast -= foot;
                southEast -= foot;
                int Level(float height) => Mathf.RoundToInt(height / LevelHeight * 4f) + 512;
                shape.Heights = Level(northWest.y - sink) | Level(northEast.y - sink) << 10 | Level(southEast.y - sink) << 20
                    | (wet ? 1 << 30 : 0);
                sharedGrounds.TryGetValue(shape, out mesh);
            }
            bool made = mesh == null;
            if (made)
            {
                mesh = new Mesh { vertices = new[] { southWest, northWest, northEast, southEast } };
                mesh.triangles = Split(southWest, northEast);
                mesh.uv = uv;
            }
            if (founded) AddFoundationWalls(mesh, tile);
            if (made && (banks != 0 || walls != 0))
            {
                var corners = new List<Vector3>(mesh.vertices);
                var uvs = new List<Vector2>(mesh.uv);
                var surface = mesh.triangles;
                var land = new List<int>();
                var earth = new List<int>();
                if (walls != 0) AddWaterWalls(walls, new[] { southWest, northWest, northEast, southEast }, corners, uvs, earth);
                if (banks != 0) AddBanks(tile, banks, corners, uvs, land, earth);
                mesh.SetVertices(corners);
                mesh.SetUVs(0, uvs);
                // Water, then the land of the banks if any, then the walls.
                mesh.subMeshCount = banks != 0 ? 3 : 2;
                mesh.SetTriangles(surface, 0);
                if (banks != 0) mesh.SetTriangles(land, 1);
                mesh.SetTriangles(earth, banks != 0 ? 2 : 1);
            }
            if (made) mesh.RecalculateNormals();
            if (!shared) groundMeshes[tile] = mesh;
            else if (made) sharedGrounds.Add(shape, mesh);

            var ground = new GameObject(GroundName);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            var top = TopMaterial(colour, picture);
            var shown = ground.AddComponent<MeshRenderer>();
            if (founded) shown.sharedMaterials = new[] { top, models?.Ground("stone", GroundMaterial(Color.white)) ?? GroundMaterial(Stone) };
            else if (banks != 0) shown.sharedMaterials = new[] { top, BankMaterial(tile), GroundMaterial(BankEarth) };
            else if (walls != 0) shown.sharedMaterials = new[] { top, GroundMaterial(BankEarth) };
            else shown.sharedMaterial = top;
            ground.transform.position = foot;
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
            if (picture != null && picture != "water" && IsWild(simulation.Map.CoverAt(tile)))
            {
                var place = WildGround.Place(simulation.Map, tile);
                for (int i = 0; i < 4; i++) uv[i] = place + uv[i] / WildGround.Across;
                return uv;
            }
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
            if (textured != null && picture == "bog") MakeBog(textured);
            if (textured != null && picture == "water") MakeWater(textured);
            return textured != null ? textured : plain;
        }

        /// <summary>Stone sides from the slope up to the level top, as a second part of the mesh.</summary>
        private void AddFoundationWalls(Mesh mesh, TileCoord tile)
        {
            var map = simulation.Map;
            var around = new[] { (tile.X, tile.Y), (tile.X, tile.Y + 1), (tile.X + 1, tile.Y + 1), (tile.X + 1, tile.Y), (tile.X, tile.Y) };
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
                vertices.Add(new Vector3(bx, map.SurfaceCorner(tile, bx, by) * LevelHeight, by));
                vertices.Add(new Vector3(ax, map.SurfaceCorner(tile, ax, ay) * LevelHeight, ay));
                // Kept clear of the picture's edges, which the underground view would draw. The rim
                // of the rock picture lies along the top of the wall.
                for (int i = 0; i < 4; i++)
                {
                    var corner = vertices[first + i];
                    float top = vertices[first + (i == 0 || i == 3 ? 3 : 2)].y;
                    uv.Add(new Vector2(i == 0 || i == 3 ? 0.03f : 0.97f, Mathf.Max(0.03f, 0.97f - (top - corner.y) * 1.3f)));
                }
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
