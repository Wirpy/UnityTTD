using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The trees on tree tiles. A forest has tens of thousands of them, far too many to be objects
    /// of their own or to be copied into the merged squares: that took gigabytes, and every tree
    /// that grew or died meant merging its square again. Here each tree is only a place in a list,
    /// and the graphics card draws the same few models at all the places.
    /// </summary>
    public partial class WorldView
    {
        /// <summary>Tiles along a side of the blocks whose trees are drawn, or left out of sight, together:
        /// two squares of the map each way.</summary>
        private const int StandTiles = 2 * Chunk;
        /// <summary>The most trees Unity draws in one go.</summary>
        private const int MostInstances = 1023;
        private const int StandsListedEachFrame = 2;
        /// <summary>Room above the foot of a tree for its crown, and below it for its roots.</summary>
        private const float TreeRoom = 2f;

        private struct PlantedTree
        {
            public int Model;
            public Matrix4x4 Place;
        }

        /// <summary>The trees of one block of tiles, listed by model.</summary>
        private sealed class Stand
        {
            public readonly HashSet<int> Tiles = new HashSet<int>();
            public readonly Dictionary<int, TreeList> ByModel = new Dictionary<int, TreeList>();
            public Bounds Bounds;
            public bool Stale;
        }

        /// <summary>
        /// The places of one model's trees, square by square, so that a square can be drawn apart
        /// from the others while it comes or goes.
        /// </summary>
        private sealed class TreeList
        {
            public readonly List<Matrix4x4> Places = new List<Matrix4x4>();
            /// <summary>Where each of the four squares' trees end in the list.</summary>
            public readonly int[] Ends = new int[4];
        }

        private readonly float[] standGone = new float[4];
        private readonly Dictionary<int, PlantedTree[]> planted = new Dictionary<int, PlantedTree[]>();
        private readonly Dictionary<Vector2Int, Stand> stands = new Dictionary<Vector2Int, Stand>();
        private readonly List<Vector2Int> emptyStands = new List<Vector2Int>();
        private MaterialPropertyBlock treeValues;

        private static Vector2Int StandOf(TileCoord tile) => new Vector2Int(tile.X / StandTiles, tile.Y / StandTiles);

        /// <summary>Lists a tile's trees. False if its models cannot be drawn this way.</summary>
        private bool Plant(TileCoord tile)
        {
            int count = TreesOn(tile);
            var trees = new PlantedTree[count];
            bool flat = simulation.Map.IsFlat(tile);
            int young = simulation.Map.TreeMonthsToGrow(tile);
            // Young trees are small.
            float size = 0.85f * (1f - 0.2f * Mathf.Min(young, 3));
            for (int i = 0; i < count; i++)
            {
                int number = TreeModelAt(tile, i);
                if (!models.CanRepeat(number)) return false;
                var spot = Centre(tile) + TreeSpot(tile, i);
                float stature = TreeStature(tile, i);
                spot.y = flat ? GroundHeight(Centre(tile)) : HeightOn(tile, spot.x, spot.z);
                trees[i] = new PlantedTree { Model = number, Place = Matrix4x4.TRS(spot, Quaternion.identity, Vector3.one * (size * stature)) };
            }

            List(tile, trees);
            return true;
        }

        private void List(TileCoord tile, PlantedTree[] trees)
        {
            int index = tile.Y * simulation.Map.Width + tile.X;
            planted[index] = trees;
            var at = StandOf(tile);
            if (!stands.TryGetValue(at, out var stand)) stands.Add(at, stand = new Stand());
            stand.Tiles.Add(index);
            stand.Stale = true;
        }

        /// <summary>Takes a tile's trees off the lists. False if there were none.</summary>
        private bool Uproot(TileCoord tile)
        {
            int index = tile.Y * simulation.Map.Width + tile.X;
            if (!planted.Remove(index)) return false;
            var stand = stands[StandOf(tile)];
            stand.Tiles.Remove(index);
            stand.Stale = true;
            return true;
        }

        /// <summary>Trees that grew, spread or died of themselves. The ground below them is as it was.</summary>
        private void RefreshWoods()
        {
            foreach (var tile in simulation.TakeChangedWoods())
            {
                if (!IsDrawn(tile)) continue;
                bool had = Uproot(tile);
                bool done = simulation.Map[tile] == TileType.Trees ? CanPlant(tile) && Plant(tile) : had;
                if (!done) DrawTile(tile);
                if (farRoot != null)
                {
                    PaintFar(tile.X, tile.Y);
                    FarThingsStale(tile.X, tile.Y);
                }
            }
        }

        /// <summary>Snow, sand and Toyland have plants of their own, in plain shapes.</summary>
        private bool CanPlant(TileCoord tile) => models != null && !Toyland && simulation.ZoneAt(tile) == Zone.Normal;

        private void LateUpdate() => DrawWoods(false);

        /// <summary>The trees of a square that has just been drawn are listed at once, to come with it.</summary>
        private void ListWoodsOf(Vector2Int chunk)
        {
            if (stands.TryGetValue(new Vector2Int(chunk.x / 2, chunk.y / 2), out var stand) && stand.Stale && stand.Tiles.Count > 0) ListTrees(stand);
        }

        /// <summary>
        /// Hands this frame's trees to the graphics card. It lasts for one frame, so a picture taken
        /// outside the usual drawing asks for it itself, with every list brought up to date first.
        /// </summary>
        public void DrawWoods(bool allUpToDate)
        {
            if (simulation == null || models == null || stands.Count == 0) return;
            int listed = 0;
            emptyStands.Clear();
            foreach (var pair in stands)
            {
                var stand = pair.Value;
                if (!stand.Stale || !allUpToDate && listed >= StandsListedEachFrame) continue;
                listed++;
                if (stand.Tiles.Count == 0) emptyStands.Add(pair.Key);
                else ListTrees(stand);
            }
            foreach (var gone in emptyStands) stands.Remove(gone);

            var mode = see[SeeKind.Trees];
            if (mode == SeeMode.Hidden) return;
            if (treeValues == null) treeValues = new MaterialPropertyBlock();
            float through = mode == SeeMode.SeeThrough || Underground ? 1f : 0f;
            foreach (var at in stands)
            {
                var stand = at.Value;
                // As much of a square's trees is left out as of the rest of it. Where that is the same
                // for all four squares, as it mostly is, they are drawn in one go.
                bool together = true;
                float shared = -1f;
                for (int square = 0; square < 4; square++)
                {
                    var chunk = new Vector2Int(at.Key.x * 2 + square % 2, at.Key.y * 2 + square / 2);
                    // A square that is not drawn has no trees listed, whatever is said for it.
                    if (Streamed && !chunks.Contains(chunk))
                    {
                        standGone[square] = 1f;
                        continue;
                    }
                    standGone[square] = !Streamed || Underground ? 0f : drawing == chunk ? 1f : 1f - FarDrawnShare(chunk);
                    if (shared < 0f) shared = standGone[square];
                    together &= standGone[square] == shared;
                }
                foreach (var pair in stand.ByModel)
                {
                    if (pair.Value.Places.Count == 0) continue;
                    models.ToRepeat(pair.Key, out var mesh, out var material);
                    for (int square = 0, start = 0; square < (together ? 1 : 4); square++)
                    {
                        int end = together ? pair.Value.Places.Count : pair.Value.Ends[square];
                        int first = start;
                        start = end;
                        float gone = together ? shared : standGone[square];
                        if (gone >= 1f || end == first) continue;
                        treeValues.SetFloat(Fade, through);
                        treeValues.SetFloat(Gone, gone);
                        var how = new RenderParams(material)
                        {
                            worldBounds = stand.Bounds,
                            layer = gameObject.layer,
                            receiveShadows = true,
                            // Land that is not there must not leave the tunnels in its shadow.
                            shadowCastingMode = Underground ? ShadowCastingMode.Off : ShadowCastingMode.On,
                            matProps = through > 0f || gone > 0f ? treeValues : null,
                        };
                        for (int from = first; from < end; from += MostInstances)
                        {
                            Graphics.RenderMeshInstanced(how, mesh, 0, pair.Value.Places, Mathf.Min(MostInstances, end - from), from);
                        }
                    }
                }
            }
        }

        private void ListTrees(Stand stand)
        {
            stand.Stale = false;
            foreach (var list in stand.ByModel.Values) list.Places.Clear();
            Vector3 low = Vector3.one * float.MaxValue, high = Vector3.one * float.MinValue;
            int width = simulation.Map.Width;
            foreach (var list in stand.ByModel.Values) System.Array.Clear(list.Ends, 0, 4);
            for (int square = 0; square < 4; square++)
            {
                foreach (int index in stand.Tiles)
                {
                    if (index % width / Chunk % 2 + index / width / Chunk % 2 * 2 != square) continue;
                    foreach (var tree in planted[index])
                    {
                        if (!stand.ByModel.TryGetValue(tree.Model, out var list)) stand.ByModel.Add(tree.Model, list = new TreeList());
                        list.Places.Add(tree.Place);
                        var foot = new Vector3(tree.Place.m03, tree.Place.m13, tree.Place.m23);
                        low = Vector3.Min(low, foot);
                        high = Vector3.Max(high, foot);
                    }
                }
                foreach (var list in stand.ByModel.Values) list.Ends[square] = list.Places.Count;
            }
            stand.Bounds.SetMinMax(low - Vector3.one * TreeRoom, high + Vector3.one * TreeRoom);
        }
    }
}
