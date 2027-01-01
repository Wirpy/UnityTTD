using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Drawing a square with everything on it takes many frames. Until then its ground alone
    /// stands in, made straight into one shape for each material, which takes very little time.
    /// </summary>
    public partial class WorldView
    {
        private static readonly Color WaterGround = new Color(0.2f, 0.45f, 0.75f);
        /// <summary>No further square of bare ground is started in a frame after this long.</summary>
        private const double RoughMillisecondsEachFrame = 3.0;

        private sealed class BareSquare
        {
            public GameObject Holder;
            public readonly List<Mesh> Meshes = new List<Mesh>();
        }

        private sealed class Sheet
        {
            public readonly List<Vector3> Corners = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
        }

        private readonly Dictionary<Vector2Int, BareSquare> rough = new Dictionary<Vector2Int, BareSquare>();
        private readonly Dictionary<Material, Sheet> sheets = new Dictionary<Material, Sheet>();

        /// <summary>Lays bare ground for squares that have none yet, in the order given, as time allows.</summary>
        private void DrawRoughOf(List<Vector2Int> wanted)
        {
            var taken = Stopwatch.StartNew();
            foreach (var chunk in wanted)
            {
                if (rough.ContainsKey(chunk)) continue;
                DrawRough(chunk);
                if (taken.Elapsed.TotalMilliseconds >= RoughMillisecondsEachFrame) break;
            }
        }

        private void DrawRough(Vector2Int chunk)
        {
            var map = simulation.Map;
            sheets.Clear();
            for (int y = chunk.y * Chunk; y < Mathf.Min(map.Height, (chunk.y + 1) * Chunk); y++)
            {
                for (int x = chunk.x * Chunk; x < Mathf.Min(map.Width, (chunk.x + 1) * Chunk); x++) AddRough(new TileCoord(x, y));
            }

            var made = new BareSquare { Holder = new GameObject("Bare ground") };
            made.Holder.transform.SetParent(transform, false);
            foreach (var pair in sheets)
            {
                var mesh = new Mesh();
                mesh.SetVertices(pair.Value.Corners);
                mesh.SetUVs(0, pair.Value.Uvs);
                mesh.SetTriangles(pair.Value.Triangles, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                made.Meshes.Add(mesh);
                var shape = new GameObject(GroundName);
                shape.transform.SetParent(made.Holder.transform, false);
                shape.AddComponent<MeshFilter>().sharedMesh = mesh;
                shape.AddComponent<MeshRenderer>().sharedMaterial = pair.Key;
            }
            rough.Add(chunk, made);
        }

        /// <summary>One tile's ground, lying just where drawing the tile will put it.</summary>
        private void AddRough(TileCoord tile)
        {
            var map = simulation.Map;
            var type = map[tile];
            var span = map.SpanAt(tile);
            // These have ground of their own shapes.
            if (type == TileType.Lock || (span != null && span.Tunnel)) return;
            // An oil rig stands in the sea.
            bool sea = type == TileType.Industry && simulation.Cargo.At(tile)?.Type.place == "sea";
            bool wet = type == TileType.Water || type == TileType.ShipDepot || sea;
            var picture = wet ? "water" : GroundPicture(tile);
            var material = TopMaterial(wet ? WaterGround : ClimateGround(tile), picture);
            if (!sheets.TryGetValue(material, out var sheet)) sheets.Add(material, sheet = new Sheet());

            float sink = wet ? -0.05f : 0f;
            Vector3 Corner(int x, int y) => new Vector3(x, map.SurfaceCorner(tile, x, y) * LevelHeight + sink, y);
            var southWest = Corner(tile.X, tile.Y);
            var northEast = Corner(tile.X + 1, tile.Y + 1);
            int first = sheet.Corners.Count;
            sheet.Corners.Add(southWest);
            sheet.Corners.Add(Corner(tile.X, tile.Y + 1));
            sheet.Corners.Add(northEast);
            sheet.Corners.Add(Corner(tile.X + 1, tile.Y));
            sheet.Uvs.AddRange(GroundCorners(tile, picture));
            foreach (int corner in Split(southWest, northEast)) sheet.Triangles.Add(first + corner);

            int banks = wet ? Banks(tile) : 0;
            if (banks == 0) return;
            var land = BankMaterial(tile);
            if (!sheets.TryGetValue(land, out var around)) sheets.Add(land, around = new Sheet());
            AddBanks(tile, banks, around.Corners, around.Uvs, around.Triangles);
        }

        private void DropRough(Vector2Int chunk)
        {
            if (!rough.TryGetValue(chunk, out var was)) return;
            rough.Remove(chunk);
            foreach (var mesh in was.Meshes) Destroy(mesh);
            was.Holder.SetActive(false);
            Destroy(was.Holder);
        }

        private void DropRough(Predicate<Vector2Int> gone)
        {
            List<Vector2Int> drop = null;
            foreach (var chunk in rough.Keys)
            {
                if (gone(chunk)) (drop ?? (drop = new List<Vector2Int>())).Add(chunk);
            }
            if (drop == null) return;
            foreach (var chunk in drop) DropRough(chunk);
        }

        private void DropAllRough() => DropRough(chunk => true);
    }
}
