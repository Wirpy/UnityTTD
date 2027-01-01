using System.Collections.Generic;
using UnityEngine;

namespace UnityTTD.Game
{
    /// <summary>
    /// A square of tiles takes the far land's place, and gives it back, a few pixels at a time.
    /// The far land and its simple things go by the share of each square that has come, and
    /// what is drawn in full leaves out the rest.
    /// </summary>
    public partial class WorldView
    {
        private sealed class Fading
        {
            public readonly List<Renderer> Parts = new List<Renderer>();
            /// <summary>Which of the parts had values of their own before.</summary>
            public readonly List<bool> Own = new List<bool>();
            public bool Listed;
        }

        private static readonly int Gone = Shader.PropertyToID("_Gone");
        private readonly Dictionary<Vector2Int, Fading> fading = new Dictionary<Vector2Int, Fading>();
        private readonly List<Renderer> found = new List<Renderer>();
        private MaterialPropertyBlock fadeBlock;

        /// <summary>Brings what is drawn in full in step with how far each square has come.</summary>
        private void SyncFades()
        {
            foreach (var chunk in chunks)
            {
                if (chunk == drawing) continue;
                float share = Underground ? 1f : FarDrawnShare(chunk);
                if (share >= 1f)
                {
                    EndFade(chunk);
                    continue;
                }
                if (!fading.TryGetValue(chunk, out var fade)) fading.Add(chunk, fade = new Fading());
                if (!fade.Listed) ListParts(chunk, fade);
                SetGone(fade, 1f - share);
            }
        }

        private void SetGone(Fading fade, float gone)
        {
            if (fadeBlock == null) fadeBlock = new MaterialPropertyBlock();
            for (int i = 0; i < fade.Parts.Count; i++)
            {
                var part = fade.Parts[i];
                if (part == null) continue;
                // A part given back all it had returns to being drawn with all the others.
                if (gone <= 0f && !fade.Own[i])
                {
                    part.SetPropertyBlock(null);
                    continue;
                }
                part.GetPropertyBlock(fadeBlock);
                fadeBlock.SetFloat(Gone, gone);
                part.SetPropertyBlock(fadeBlock);
            }
        }

        /// <summary>The parts of a square that are drawn: its merged shapes, what is kept apart from them, and its industries.</summary>
        private void ListParts(Vector2Int chunk, Fading fade)
        {
            fade.Listed = true;
            fade.Parts.Clear();
            fade.Own.Clear();
            void Take(Transform from)
            {
                from.GetComponentsInChildren(false, found);
                foreach (var part in found)
                {
                    if (part.forceRenderingOff) continue;
                    fade.Parts.Add(part);
                    fade.Own.Add(part.HasPropertyBlock());
                }
            }

            if (merged.TryGetValue(chunk, out var square)) Take(square.Holder.transform);
            var map = simulation.Map;
            for (int y = chunk.y * Chunk; y < Mathf.Min(map.Height, (chunk.y + 1) * Chunk); y++)
            {
                for (int x = chunk.x * Chunk; x < Mathf.Min(map.Width, (chunk.x + 1) * Chunk); x++)
                {
                    if (tiles.TryGetValue(y * map.Width + x, out var tile)) Take(tile);
                }
            }
            foreach (var pair in industryShapes)
            {
                if (pair.Key.Tile.X / Chunk == chunk.x && pair.Key.Tile.Y / Chunk == chunk.y) Take(pair.Value);
            }
        }

        /// <summary>A square's parts are about to change, so they have to be listed again.</summary>
        private void Relist(Vector2Int chunk)
        {
            if (!fading.TryGetValue(chunk, out var fade) || !fade.Listed) return;
            SetGone(fade, 0f);
            fade.Listed = false;
        }

        private void EndFade(Vector2Int chunk)
        {
            Relist(chunk);
            fading.Remove(chunk);
        }

        /// <summary>The last tile of a square is drawn: it is shown, as one shape for each material.</summary>
        private void FinishSquare(Vector2Int chunk)
        {
            var map = simulation.Map;
            for (int y = chunk.y * Chunk; y < Mathf.Min(map.Height, (chunk.y + 1) * Chunk); y++)
            {
                for (int x = chunk.x * Chunk; x < Mathf.Min(map.Width, (chunk.x + 1) * Chunk); x++)
                {
                    if (tiles.TryGetValue(y * map.Width + x, out var tile)) tile.gameObject.SetActive(true);
                }
            }
            ListWoodsOf(chunk);
            if (!Underground)
            {
                Merge(chunk);
                unmerged.Remove(chunk);
            }
            industriesStale = true;
        }
    }
}
