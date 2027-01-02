using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Picks the tile for wild ground, such as bare rock, from a sheet drawn by tools/gfx/wild.py.
    /// The pattern runs on over several tiles, and where the ground around is not as wild the edge
    /// wanders and fades into the grass, so that neither tiles nor squares show.
    /// </summary>
    internal static class WildGround
    {
        /// <summary>Tiles in a row of the sheet.</summary>
        public const int Across = 32;
        /// <summary>Tiles the pattern takes to repeat, each way.</summary>
        private const int Span = 4;

        private static readonly (int dx, int dy)[] Sides = { (-1, 0), (0, -1), (1, 0), (0, 1) };
        private static readonly (int dx, int dy)[] Corners = { (-1, -1), (1, -1), (1, 1), (-1, 1) };
        private static readonly int[] Places = Outlines();

        /// <summary>For each way the tiles around can lie, its place among the outlines in the sheet.</summary>
        private static int[] Outlines()
        {
            var places = new int[256];
            int next = 0;
            for (int mask = 0; mask < places.Length; mask++)
            {
                if (Tidy(mask) == mask) places[mask] = next++;
            }
            return places;
        }

        /// <summary>A corner counts only where both sides beside it are wild.</summary>
        private static int Tidy(int mask)
        {
            for (int corner = 0; corner < 4; corner++)
            {
                int both = 1 << corner | 1 << (corner + 1) % 4;
                if ((mask & both) != both) mask &= ~(16 << corner);
            }
            return mask;
        }

        /// <summary>
        /// How far into the wild ground a place on a tile lies: 1 in the middle, 0 at a side with
        /// other ground. u and v run from 0 to 1 over the tile. As cover() in tools/gfx/wild.py.
        /// </summary>
        public static float Reach(GameMap map, TileCoord tile, float u, float v)
        {
            var cover = map.CoverAt(tile);
            float Same(int dx, int dy)
            {
                var next = tile.Offset(dx, dy);
                return !map.Contains(next) || map[next] == TileType.Grass && map.CoverAt(next) == cover ? 1f : 0f;
            }
            // The corner of the tile's quarter, counted only where both sides beside it are wild.
            int x = u < 0.5f ? -1 : 1, y = v < 0.5f ? -1 : 1;
            float side = Same(x, 0), other = Same(0, y), corner = Same(x, y) * side * other;
            float across = Mathf.Abs(u - 0.5f) * 2f, up = Mathf.Abs(v - 0.5f) * 2f;
            return Mathf.Lerp(Mathf.Lerp(1f, side, across), Mathf.Lerp(other, corner, across), up);
        }

        /// <summary>Where the tile's south-west corner lies on the sheet. It is 1 / Across wide.</summary>
        public static Vector2 Place(GameMap map, TileCoord tile)
        {
            var cover = map.CoverAt(tile);
            // Beyond the edge of the map it goes on.
            bool Same(int dx, int dy)
            {
                var next = tile.Offset(dx, dy);
                return !map.Contains(next) || map[next] == TileType.Grass && map.CoverAt(next) == cover;
            }
            int mask = 0;
            for (int i = 0; i < 4; i++)
            {
                if (Same(Sides[i].dx, Sides[i].dy)) mask |= 1 << i;
                if (Same(Corners[i].dx, Corners[i].dy)) mask |= 16 << i;
            }
            int number = Places[Tidy(mask)] * Span * Span + tile.Y % Span * Span + tile.X % Span;
            return new Vector2(number % Across, number / Across) / Across;
        }
    }
}
