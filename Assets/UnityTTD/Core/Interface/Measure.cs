using System;

namespace UnityTTD.Core
{
    /// <summary>How long or how large what is being dragged out is, counted as OpenTTD counts it.</summary>
    public static class Measure
    {
        /// <summary>
        /// The tiles along a line, both ends among them. A diagonal run of track passes two tiles
        /// for each one it gains, so it is counted as half as many, rounded up.
        /// </summary>
        public static int Length(TileCoord from, TileCoord to)
        {
            int dx = Math.Abs(to.X - from.X), dy = Math.Abs(to.Y - from.Y);
            int length = dx + dy + 1;
            return dx > 0 && dy > 0 && Math.Abs(dx - dy) <= 1 ? (length + 1) / 2 : length;
        }

        public static (int Width, int Depth) Area(TileCoord from, TileCoord to) =>
            (Math.Abs(to.X - from.X) + 1, Math.Abs(to.Y - from.Y) + 1);

        /// <summary>
        /// For example "Length: 7" or "Area: 3 x 4", with the climb if there is one, below nought
        /// for a line that goes down. Null for one tile.
        /// </summary>
        public static string Text(TileCoord from, TileCoord to, bool area, int climb, Func<string, string> words, bool feet = false,
            int? length = null)
        {
            if (from.Equals(to)) return null;
            var (width, depth) = Area(from, to);
            string text = area ? $"{words("Area")}: {width} x {depth}" : $"{words("Length")}: {length ?? Length(from, to)}";
            if (area) climb = Math.Abs(climb);
            return climb == 0 ? text : $"{text}\n{words("Height difference")}: {Units.Height(climb, feet)}";
        }
    }
}
