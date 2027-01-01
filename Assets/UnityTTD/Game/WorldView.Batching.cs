using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Asking the graphics card to draw each tile, tree and house by itself costs far more than
    /// drawing them. So the still parts of each square of tiles are merged into one shape for
    /// each material. The tiles' own objects stay as they are, only not drawn: when one of them
    /// is drawn again its square goes back to them until it has been left alone for a moment.
    /// </summary>
    public partial class WorldView
    {
        /// <summary>A square is merged once nothing on it has been drawn for this long, or has waited the longer time.</summary>
        private const float QuietSeconds = 0.3f, LongestWaitSeconds = 3f;
        /// <summary>No further square is started in a frame once merging has taken this long.</summary>
        private const long MergeMillisecondsEachFrame = 4;

        private sealed class Merged
        {
            public GameObject Holder;
            public readonly List<Mesh> Meshes = new List<Mesh>();
            public readonly List<Renderer> Replaced = new List<Renderer>();
        }

        private struct Waiting
        {
            public float Since, Last;
        }

        private readonly Dictionary<Vector2Int, Merged> merged = new Dictionary<Vector2Int, Merged>();
        private readonly Dictionary<Vector2Int, Waiting> unmerged = new Dictionary<Vector2Int, Waiting>();
        private readonly List<Vector2Int> due = new List<Vector2Int>();
        private readonly List<MeshRenderer> parts = new List<MeshRenderer>();
        private readonly List<Material> partMaterials = new List<Material>();
        /// <summary>What can be merged: the same material and the same sort for seeing through, or -1.</summary>
        private readonly Dictionary<(Material, int), List<CombineInstance>> alike = new Dictionary<(Material, int), List<CombineInstance>>();

        /// <summary>A tile of this square is about to be drawn again.</summary>
        private void Unmerge(Vector2Int chunk)
        {
            float now = Time.unscaledTime;
            unmerged[chunk] = new Waiting { Since = unmerged.TryGetValue(chunk, out var had) ? had.Since : now, Last = now };
            Relist(chunk);
            Discard(chunk);
        }

        /// <summary>Gives a square's drawing back to its tiles.</summary>
        private void Discard(Vector2Int chunk)
        {
            if (!merged.TryGetValue(chunk, out var was)) return;
            Relist(chunk);
            merged.Remove(chunk);
            foreach (var renderer in was.Replaced)
            {
                if (renderer != null) renderer.forceRenderingOff = false;
            }
            foreach (var mesh in was.Meshes) Destroy(mesh);
            // Off at once: it would otherwise be drawn along with the tiles until the frame ends.
            was.Holder.SetActive(false);
            Destroy(was.Holder);
        }

        private void DiscardAll()
        {
            float now = Time.unscaledTime;
            foreach (var chunk in new List<Vector2Int>(merged.Keys))
            {
                unmerged[chunk] = new Waiting { Since = now, Last = now };
                Discard(chunk);
            }
        }

        /// <summary>Merges squares that are waiting, a few each frame.</summary>
        private void MergeWaiting()
        {
            // The underground view changes each tile's own parts, so they are drawn one by one there.
            if (Underground || unmerged.Count == 0) return;
            float now = Time.unscaledTime;
            due.Clear();
            foreach (var pair in unmerged)
            {
                // Merging a square that is still being drawn would only be undone.
                if (pair.Key == drawing) continue;
                if (now - pair.Value.Last >= QuietSeconds || now - pair.Value.Since >= LongestWaitSeconds) due.Add(pair.Key);
            }
            var taken = Stopwatch.StartNew();
            foreach (var chunk in due)
            {
                Merge(chunk);
                unmerged.Remove(chunk);
                if (taken.ElapsedMilliseconds >= MergeMillisecondsEachFrame) break;
            }
        }

        private void Merge(Vector2Int chunk)
        {
            // Listed again after this, with the merged shapes in place of the tiles' own.
            Relist(chunk);
            Discard(chunk);
            var map = simulation.Map;
            var made = new Merged { Holder = new GameObject("Merged") };
            made.Holder.transform.SetParent(transform, false);
            var toHolder = made.Holder.transform.worldToLocalMatrix;
            alike.Clear();
            for (int y = chunk.y * Chunk; y < Mathf.Min(map.Height, (chunk.y + 1) * Chunk); y++)
            {
                for (int x = chunk.x * Chunk; x < Mathf.Min(map.Width, (chunk.x + 1) * Chunk); x++)
                {
                    if (!tiles.TryGetValue(y * map.Width + x, out var tile)) continue;
                    tile.GetComponentsInChildren(false, parts);
                    foreach (var part in parts)
                    {
                        if (part.GetComponentInParent<KeptApart>() != null) continue;
                        var filter = part.GetComponent<MeshFilter>();
                        var mesh = filter != null ? filter.sharedMesh : null;
                        if (mesh == null) continue;
                        int kind = KindOf(part.transform, tile);
                        var matrix = toHolder * part.transform.localToWorldMatrix;
                        part.GetSharedMaterials(partMaterials);
                        for (int i = 0; i < partMaterials.Count && i < mesh.subMeshCount; i++)
                        {
                            var key = (partMaterials[i], kind);
                            if (!alike.TryGetValue(key, out var list)) alike.Add(key, list = new List<CombineInstance>());
                            list.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = matrix });
                        }
                        made.Replaced.Add(part);
                    }
                }
            }

            foreach (var pair in alike)
            {
                var (material, kind) = pair.Key;
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(pair.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                // The graphics card has it; a second copy in memory would be of no use.
                mesh.UploadMeshData(true);
                made.Meshes.Add(mesh);
                var shape = new GameObject(kind < 0 ? "Merged part" : SeeNames[kind]);
                shape.transform.SetParent(made.Holder.transform, false);
                shape.AddComponent<MeshFilter>().sharedMesh = mesh;
                shape.AddComponent<MeshRenderer>().sharedMaterial = material;
                if (kind >= 0 && see[(SeeKind)kind] != SeeMode.Solid) SeePart(shape.transform, (SeeKind)kind);
            }
            alike.Clear();
            foreach (var renderer in made.Replaced) renderer.forceRenderingOff = true;
            merged.Add(chunk, made);
        }

        /// <summary>The sort a part was marked as, by itself or by what it belongs to; -1 for none.</summary>
        private static int KindOf(Transform part, Transform tile)
        {
            for (var at = part; at != null && at != tile; at = at.parent)
            {
                var name = at.name;
                if (name.Length == SeeName.Length + 1 && name.StartsWith(SeeName)) return name[SeeName.Length] - 'a';
            }
            return -1;
        }

        private void DestroyMerged()
        {
            foreach (var square in merged.Values)
            {
                foreach (var mesh in square.Meshes) Destroy(mesh);
            }
        }
    }
}
