using UnityEngine;

namespace UnityTTD.Game
{
    /// <summary>
    /// Where the water lies in bogs: a few large pools, more of middling size and many small ones,
    /// laid out once on a square of 32 by 32 tiles that repeats over the map. The bog's shader
    /// reads it as a picture, and the reeds are stood by it.
    /// </summary>
    internal static class BogPools
    {
        /// <summary>Tiles along a side of the square.</summary>
        public const int Span = 32;
        /// <summary>Points of the picture along a tile.</summary>
        private const int Fine = 16;
        private const int Size = Span * Fine;

        /// <summary>
        /// Water keeps this far into the bog, 0.5 being its border and 1 the middle of a tile of it,
        /// and this many tiles of pool go to a step of 1. Where that cuts a pool off, the cut wanders
        /// by up to Wander tiles, which is less than it keeps in by, so that no water leaves the bog
        /// and no cut runs straight along the tiles. As in BogWater.hlsl.
        /// </summary>
        private const float Keep = 0.85f, Shrink = 3f, Wander = 0.32f, Thin = 0.14f;

        private static float[] shores, heights;
        private static Texture2D picture;

        /// <summary>
        /// Tiles from the shore at a place on the map: above 0 in the water. bog says of a tile
        /// whether it is bog, 1 or 0.
        /// </summary>
        public static float Shore(float x, float y, System.Func<int, int, float> bog)
        {
            Make();
            float pool = shores[At(x, y)], within = Reach(x, y, bog) - Keep;
            // A pool cut down to less than Thin across is left out: it would be all bank.
            float sliver = (Mathf.Max(pool, 0f) + within - Thin) * Shrink * 4f;
            return Mathf.Min(pool, Mathf.Min(within * Shrink, sliver));
        }

        /// <summary>
        /// How far into the bog a place lies: between the middles of the tiles round it, after the
        /// place has been moved about a little.
        /// </summary>
        private static float Reach(float x, float y, System.Func<int, int, float> bog)
        {
            float Move(float noise) => Mathf.Clamp((noise - 0.5f) * 3f, -1f, 1f) * Wander;
            float u = x + Move(heights[At(x * 0.5f, y * 0.5f)]) - 0.5f;
            float v = y + Move(heights[At(y * 0.5f + 11.3f, x * 0.5f + 5.7f)]) - 0.5f;
            int left = Mathf.FloorToInt(u), below = Mathf.FloorToInt(v);
            float over = u - left, up = v - below;
            return Mathf.Lerp(Mathf.Lerp(bog(left, below), bog(left + 1, below), over),
                Mathf.Lerp(bog(left, below + 1), bog(left + 1, below + 1), over), up);
        }

        private static int At(float x, float y) =>
            (Mathf.FloorToInt(y * Fine) & Size - 1) * Size + (Mathf.FloorToInt(x * Fine) & Size - 1);

        /// <summary>
        /// Red: tiles from the shore, 0.5 at it. Green: noise that makes the cut edges wander.
        /// Alpha: water or not, which the smaller copies of the picture turn into how much water.
        /// </summary>
        public static Texture2D Picture()
        {
            Make();
            if (picture != null) return picture;
            var colours = new Color32[Size * Size];
            for (int i = 0; i < colours.Length; i++)
            {
                byte shore = (byte)Mathf.RoundToInt(Mathf.Clamp01(shores[i] * 0.5f + 0.5f) * 255f);
                byte height = (byte)Mathf.RoundToInt(heights[i] * 255f);
                colours[i] = new Color32(shore, height, 0, shores[i] > 0f ? (byte)255 : (byte)0);
            }
            picture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true)
            {
                name = "Bog pools",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Repeat,
            };
            picture.SetPixels32(colours);
            picture.Apply(true, true);
            return picture;
        }

        private static void Make()
        {
            if (shores != null) return;
            var random = new System.Random(17);
            shores = new float[Size * Size];
            for (int i = 0; i < shores.Length; i++) shores[i] = -1f;
            // Shores wander, so that no pool is a circle.
            var bendX = Noise(random, 40);
            var bendY = Noise(random, 40);
            var taken = new System.Collections.Generic.List<Vector3>();
            Scatter(random, taken, 16, 1.3f, 2.2f, bendX, bendY);
            Scatter(random, taken, 44, 0.65f, 1.1f, bendX, bendY);
            Scatter(random, taken, 110, 0.28f, 0.48f, bendX, bendY);
            var waves = Noise(random, 64);
            var finer = Noise(random, 128);
            heights = new float[Size * Size];
            for (int i = 0; i < heights.Length; i++) heights[i] = waves[i] * 0.65f + finer[i] * 0.35f;
        }

        /// <summary>Lays pools of about a size where none of the others are.</summary>
        private static void Scatter(System.Random random, System.Collections.Generic.List<Vector3> taken,
            int count, float least, float most, float[] bendX, float[] bendY)
        {
            float Next(float low, float high) => low + (float)random.NextDouble() * (high - low);
            for (int made = 0, tries = 0; made < count && tries < count * 60; tries++)
            {
                float x = Next(0f, Span), y = Next(0f, Span), radius = Next(least, most);
                bool free = true;
                foreach (var other in taken)
                {
                    float dx = Mathf.Repeat(x - other.x + Span / 2f, Span) - Span / 2f;
                    float dy = Mathf.Repeat(y - other.y + Span / 2f, Span) - Span / 2f;
                    float apart = radius + other.z + 0.25f;
                    if (dx * dx + dy * dy < apart * apart) { free = false; break; }
                }
                if (!free) continue;
                made++;
                taken.Add(new Vector3(x, y, radius));
                // One round of water and one or two smaller ones run into its side.
                Stamp(x, y, radius * 0.95f, bendX, bendY);
                int lobes = 1 + random.Next(2);
                for (int lobe = 0; lobe < lobes; lobe++)
                {
                    float turn = Next(0f, Mathf.PI * 2f);
                    Stamp(x + Mathf.Cos(turn) * radius * 0.6f, y + Mathf.Sin(turn) * radius * 0.6f, radius * Next(0.4f, 0.65f), bendX, bendY);
                }
            }
        }

        private static void Stamp(float x, float y, float radius, float[] bendX, float[] bendY)
        {
            int around = Mathf.CeilToInt((radius + 1.2f) * Fine);
            int middleX = Mathf.RoundToInt(x * Fine), middleY = Mathf.RoundToInt(y * Fine);
            float bend = Mathf.Min(0.6f, radius * 0.8f);
            for (int dy = -around; dy <= around; dy++)
            {
                for (int dx = -around; dx <= around; dx++)
                {
                    int column = middleX + dx & Size - 1, row = middleY + dy & Size - 1, at = row * Size + column;
                    float px = (middleX + dx + 0.5f) / Fine + (bendX[at] - 0.5f) * bend;
                    float py = (middleY + dy + 0.5f) / Fine + (bendY[at] - 0.5f) * bend;
                    float inside = radius - Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                    if (inside > shores[at]) shores[at] = inside;
                }
            }
        }

        /// <summary>Smooth noise from 0 to 1 over the square, which wraps round.</summary>
        private static float[] Noise(System.Random random, int cells)
        {
            var points = new float[cells * cells];
            for (int i = 0; i < points.Length; i++) points[i] = (float)random.NextDouble();
            var noise = new float[Size * Size];
            for (int row = 0; row < Size; row++)
            {
                float y = row * (float)cells / Size;
                int below = (int)y;
                float up = Mathf.SmoothStep(0f, 1f, y - below);
                for (int column = 0; column < Size; column++)
                {
                    float x = column * (float)cells / Size;
                    int left = (int)x;
                    float over = Mathf.SmoothStep(0f, 1f, x - left);
                    float At(int a, int b) => points[b % cells * cells + a % cells];
                    noise[row * Size + column] = Mathf.Lerp(Mathf.Lerp(At(left, below), At(left + 1, below), over),
                        Mathf.Lerp(At(left, below + 1), At(left + 1, below + 1), over), up);
                }
            }
            return noise;
        }
    }
}
