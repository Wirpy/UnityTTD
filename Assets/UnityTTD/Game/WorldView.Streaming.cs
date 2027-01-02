using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Large maps have far too many tiles to draw them all. Only the squares of tiles around where
    /// the camera looks are drawn in full; the rest is shown by the far land and its simple things.
    /// </summary>
    public partial class WorldView
    {
        /// <summary>Maps up to this many tiles are drawn whole.</summary>
        private const int DrawWholeMapUpTo = 128 * 128;
        private const int Chunk = 16;
        /// <summary>
        /// How long a frame may go on drawing new squares. A square of houses and trees takes
        /// several frames, as drawing whole ones at once is felt as a stutter when the map moves.
        /// </summary>
        private const double DrawMillisecondsEachFrame = 4.0;
        /// <summary>The longer time taken while many squares near by still lack their things.</summary>
        private const double HurriedMillisecondsEachFrame = 9.0;
        private const int HurryWhenMissing = 4;
        /// <summary>The fewest tiles drawn in a frame, so that a slow computer still gets there.</summary>
        private const int FewestTilesEachFrame = 16;
        private const int DropsEachFrame = 2;
        /// <summary>How far ahead of a moving camera squares are wanted first, as the seconds it takes to get there.</summary>
        private const float LookAheadSeconds = 0.7f;
        private Vector2 lastFocus, heading;
        /// <summary>The most the drawn squares are moved ahead of what is looked at, as more lies beyond it on screen than before it.</summary>
        private const float MostForward = 32f;
        /// <summary>Added to how far off a square counts while it is out of view, so that those in view come first.</summary>
        private const float OutOfViewLater = 64f;
        /// <summary>What the main camera sees just now, or nothing known.</summary>
        private readonly Plane[] viewSides = new Plane[6];
        private bool viewKnown;

        /// <summary>Whether a square of the map is in view. What is out of view can appear at once, unseen.</summary>
        private bool InView(Vector2Int block, int side)
        {
            if (!viewKnown) return true;
            float high = GameMap.MaxHeight * LevelHeight + 3f;
            return GeometryUtility.TestPlanesAABB(viewSides, new Bounds(
                new Vector3((block.x + 0.5f) * side, high / 2f, (block.y + 0.5f) * side), new Vector3(side + 2f, high, side + 2f)));
        }
        /// <summary>Seen from farther than this, tiles are too small for the drawing in full to tell.</summary>
        private const float DetailWithin = 230f;
        /// <summary>
        /// How much farther out the drawing in full is given up than it is begun, so that zooming
        /// about one distance does not take it all down and build it again.
        /// </summary>
        private const float DetailSlack = 40f;
        private bool drewDetail;

        private readonly HashSet<Vector2Int> chunks = new HashSet<Vector2Int>();
        private readonly Dictionary<int, Transform> tiles = new Dictionary<int, Transform>();
        /// <summary>The square being drawn a few tiles at a time, and how many of them are done.</summary>
        private Vector2Int? drawing;
        private int drawnOfIt;

        /// <summary>Whether only part of the map is drawn at a time.</summary>
        public bool Streamed { get; private set; }

        /// <summary>Whether this tile is one of those drawn just now.</summary>
        public bool IsDrawn(TileCoord tile) => !Streamed || chunks.Contains(new Vector2Int(tile.X / Chunk, tile.Y / Chunk));

        /// <summary>
        /// Draws the squares within reach of a point and drops those left far behind. Only as much
        /// is drawn each time as fits in a few milliseconds, nearest first, unless all is asked
        /// for at once.
        /// </summary>
        /// <param name="also">Other places being looked at, as through an extra view.</param>
        public void Stream(Vector3 focus, float distance, bool allAtOnce = false, IReadOnlyList<(Vector3 Focus, float Distance)> also = null)
        {
            if (!Streamed) return;
            var map = simulation.Map;
            var looks = new List<(Vector2 Centre, float Reach)>();
            void Look(Vector3 at, float from) =>
                looks.Add((new Vector2(Mathf.Clamp(at.x, 0f, map.Width), Mathf.Clamp(at.z, 0f, map.Height)), Mathf.Clamp(from * 1.1f + 20f, 40f, 88f)));
            drewDetail = distance <= (drewDetail ? DetailWithin + DetailSlack : DetailWithin);
            bool detail = drewDetail || Underground;
            var view = Camera.main;
            viewKnown = view != null && !allAtOnce;
            if (viewKnown) GeometryUtility.CalculateFrustumPlanes(view, viewSides);
            if (!allAtOnce && Time.unscaledDeltaTime > 0f)
            {
                var now = (new Vector2(focus.x, focus.z) - lastFocus) / Time.unscaledDeltaTime;
                // A jump to another place is not a movement.
                heading = now.magnitude > 400f ? Vector2.zero : Vector2.Lerp(heading, now, 0.2f);
            }
            lastFocus = new Vector2(focus.x, focus.z);
            var ahead = lastFocus + Vector2.ClampMagnitude(heading * LookAheadSeconds, Chunk * 3);
            if (detail)
            {
                // The view reaches farther beyond what is looked at than this side of it.
                var forward = view != null ? focus - view.transform.position : Vector3.zero;
                forward.y = 0f;
                var shifted = focus + forward.normalized * Mathf.Min(distance * 0.4f, MostForward);
                Look(shifted, distance);
                // While moving, the squares about to be reached are made before they are.
                if ((ahead - lastFocus).sqrMagnitude > Chunk * Chunk / 4f)
                    Look(shifted + new Vector3(ahead.x - lastFocus.x, 0f, ahead.y - lastFocus.y), distance);
            }
            for (int i = 0; also != null && i < also.Count; i++) Look(also[i].Focus, also[i].Distance);
            // How far a square is beyond the reach of the look nearest to reaching it.
            float Away(Vector2Int chunk)
            {
                var middle = new Vector2((chunk.x + 0.5f) * Chunk, (chunk.y + 0.5f) * Chunk);
                float least = float.MaxValue;
                foreach (var look in looks) least = Mathf.Min(least, Vector2.Distance(look.Centre, middle) - look.Reach);
                return least;
            }

            // A square takes the far land's place bit by bit once it is all drawn, and gives it
            // back the same way before it is taken down.
            List<Vector2Int> gone = null;
            float step = allAtOnce ? 1f : Time.unscaledDeltaTime / FadeSeconds;
            foreach (var chunk in chunks)
            {
                bool leaving = Away(chunk) > Chunk * 2;
                float share = FarDrawnShare(chunk);
                float by = InView(chunk, Chunk) ? step : 1f;
                if (chunk != drawing) FarDrawn(chunk, leaving ? share - by : share + by);
                if (leaving && (FarDrawnShare(chunk) <= 0f || Underground)) (gone ?? (gone = new List<Vector2Int>())).Add(chunk);
            }
            // Taking down is work too, so a few at a time; the rest wait their turn.
            if (gone != null && !allAtOnce && gone.Count > DropsEachFrame) gone.RemoveRange(DropsEachFrame, gone.Count - DropsEachFrame);
            if (gone != null)
            {
                foreach (var chunk in gone) Drop(chunk);
            }

            var missing = new List<Vector2Int>();
            var found = new HashSet<Vector2Int>();
            int across = (map.Width - 1) / Chunk, up = (map.Height - 1) / Chunk;
            foreach (var (centre, reach) in looks)
            {
                for (int y = Mathf.Max(0, (int)(centre.y - reach) / Chunk); y <= Mathf.Min(up, (int)(centre.y + reach) / Chunk); y++)
                {
                    for (int x = Mathf.Max(0, (int)(centre.x - reach) / Chunk); x <= Mathf.Min(across, (int)(centre.x + reach) / Chunk); x++)
                    {
                        var chunk = new Vector2Int(x, y);
                        if (!chunks.Contains(chunk) && Away(chunk) <= 0f && found.Add(chunk)) missing.Add(chunk);
                    }
                }
            }
            // Of the squares equally far off, those the camera is moving towards come first.
            float Wanted(Vector2Int chunk) => Away(chunk) + (InView(chunk, Chunk) ? 0f : OutOfViewLater)
                + Vector2.Distance(ahead, new Vector2((chunk.x + 0.5f) * Chunk, (chunk.y + 0.5f) * Chunk)) - Vector2.Distance(lastFocus, new Vector2((chunk.x + 0.5f) * Chunk, (chunk.y + 0.5f) * Chunk));
            missing.Sort((a, b) => Wanted(a).CompareTo(Wanted(b)));
            var taken = Stopwatch.StartNew();
            int tilesDone = 0, next = 0;
            bool started = false;
            double allowed = missing.Count > HurryWhenMissing ? HurriedMillisecondsEachFrame : DrawMillisecondsEachFrame;
            while (allAtOnce || tilesDone < FewestTilesEachFrame || taken.Elapsed.TotalMilliseconds < allowed)
            {
                if (!drawing.HasValue)
                {
                    if (next >= missing.Count) break;
                    drawing = missing[next++];
                    drawnOfIt = 0;
                    chunks.Add(drawing.Value);
                    started = true;
                }
                DrawNext();
                tilesDone++;
            }
            // Industries stand on several tiles and come with the first square drawn of them.
            if (started || gone != null) industriesStale = true;

            if (allAtOnce)
            {
                foreach (var chunk in chunks)
                {
                    if (Away(chunk) <= Chunk * 2) FarDrawn(chunk, 1f);
                }
            }
            // The far land and its things take less of a frame that has already gone long on squares,
            // as the three together are felt as a stutter.
            bool busy = taken.Elapsed.TotalMilliseconds > DrawMillisecondsEachFrame;
            UpdateFar(focus, detail, allAtOnce, busy);
            UpdateFarThings(focus, allAtOnce, busy);
            SyncFades();
            TellFarShaders();
        }

        /// <summary>Draws the next tile of the square under way.</summary>
        private void DrawNext()
        {
            var chunk = drawing.Value;
            var map = simulation.Map;
            int wide = Mathf.Min(Chunk, map.Width - chunk.x * Chunk), high = Mathf.Min(Chunk, map.Height - chunk.y * Chunk);
            DrawTile(new TileCoord(chunk.x * Chunk + drawnOfIt % wide, chunk.y * Chunk + drawnOfIt / wide));
            if (++drawnOfIt < wide * high) return;
            drawing = null;
            FinishSquare(chunk);
        }

        private void Draw(Vector2Int chunk)
        {
            chunks.Add(chunk);
            var map = simulation.Map;
            for (int y = chunk.y * Chunk; y < Mathf.Min(map.Height, (chunk.y + 1) * Chunk); y++)
            {
                for (int x = chunk.x * Chunk; x < Mathf.Min(map.Width, (chunk.x + 1) * Chunk); x++) DrawTile(new TileCoord(x, y));
            }
        }

        private void Drop(Vector2Int chunk)
        {
            chunks.Remove(chunk);
            fading.Remove(chunk);
            FarDrawn(chunk, 0f);
            if (drawing == chunk) drawing = null;
            Discard(chunk);
            unmerged.Remove(chunk);
            var map = simulation.Map;
            for (int y = chunk.y * Chunk; y < Mathf.Min(map.Height, (chunk.y + 1) * Chunk); y++)
            {
                for (int x = chunk.x * Chunk; x < Mathf.Min(map.Width, (chunk.x + 1) * Chunk); x++)
                {
                    var tile = new TileCoord(x, y);
                    int index = y * map.Width + x;
                    if (tiles.TryGetValue(index, out var drawn))
                    {
                        Destroy(drawn.gameObject);
                        tiles.Remove(index);
                    }
                    if (groundMeshes.TryGetValue(tile, out var mesh))
                    {
                        Destroy(mesh);
                        groundMeshes.Remove(tile);
                    }
                    Uproot(tile);
                    lamps.Remove(tile);
                    freeLamps.Remove(tile);
                    spanLamps.Remove(tile);
                }
            }
        }

        private readonly HashSet<Vector2Int> borrowed = new HashSet<Vector2Int>();

        /// <summary>Tiles along a side of the squares that a large map is drawn in.</summary>
        public const int SquareTiles = Chunk;

        /// <summary>
        /// Draws these squares, and drops those drawn by an earlier call that are not among them.
        /// Squares the camera had drawn stay. An empty list gives back all that was borrowed.
        /// </summary>
        public void Borrow(ICollection<Vector2Int> wanted)
        {
            if (!Streamed) return;
            foreach (var chunk in new List<Vector2Int>(borrowed))
            {
                if (wanted.Contains(chunk)) continue;
                borrowed.Remove(chunk);
                Drop(chunk);
            }
            // A picture must not catch a square half drawn.
            while (drawing.HasValue) DrawNext();
            foreach (var chunk in wanted)
            {
                if (chunks.Contains(chunk)) continue;
                borrowed.Add(chunk);
                Draw(chunk);
            }
            foreach (var chunk in chunks) FarDrawn(chunk, 1f);
            SyncFades();
            TellFarShaders();
            industriesStale = true;
        }

        /// <summary>The colour of a tile seen from far off, as on the small map.</summary>
        public Color32 MapColour(TileCoord tile)
        {
            var map = simulation.Map;
            switch (map[tile])
            {
                case TileType.Aqueduct:
                case TileType.Water: return new Color32(50, 115, 190, 255);
                case TileType.Trees: return new Color32(40, 100, 45, 255);
                case TileType.House: return new Color32(190, 90, 70, 255);
                case TileType.Road: return new Color32(90, 90, 90, 255);
                case TileType.Rail: return new Color32(60, 50, 45, 255);
                case TileType.RailDepot:
                case TileType.RoadDepot: return new Color32(235, 235, 235, 255);
                case TileType.Industry: return new Color32(160, 80, 170, 255);
                case TileType.Lighthouse:
                case TileType.Transmitter: return new Color32(230, 230, 230, 255);
                case TileType.Statue: return new Color32(255, 255, 255, 255);
                default:
                    var height = map.TileHeight(tile);
                    return new Color32((byte)(90 + height * 10), (byte)(150 + height * 8), (byte)(65 + height * 8), 255);
            }
        }
    }
}
