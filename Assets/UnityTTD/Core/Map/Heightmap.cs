using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// A grey picture to make land from, as OpenTTD does with its heightmaps: black is sea, and
    /// the brighter a point is, the higher the ground.
    /// </summary>
    public class Heightmap
    {
        private readonly byte[] grey;

        public int Width { get; }
        public int Height { get; }

        /// <param name="grey">One byte a point, row by row from south to north.</param>
        public Heightmap(int width, int height, byte[] grey)
        {
            if (width < 1 || height < 1 || grey == null || grey.Length != width * height)
            {
                throw new ArgumentException("The heightmap is not a whole picture.");
            }
            Width = width;
            Height = height;
            this.grey = grey;
        }

        /// <summary>
        /// Sets the height of every corner of the map and floods what is at sea level. The picture
        /// keeps its shape, centred, with sea around it where the map is wider or taller.
        /// </summary>
        internal void Shape(GameMap map, int highest)
        {
            highest = Math.Max(1, Math.Min(GameMap.MaxHeight, highest));
            int columns = map.Width + 1, rows = map.Height + 1;
            double scale = Math.Min(columns / (double)Width, rows / (double)Height);
            double left = (columns - Width * scale) / 2, bottom = (rows - Height * scale) / 2;

            var height = new int[columns, rows];
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++)
                {
                    int column = (int)Math.Floor((x + 0.5 - left) / scale);
                    int row = (int)Math.Floor((y + 0.5 - bottom) / scale);
                    if (column < 0 || row < 0 || column >= Width || row >= Height) continue;
                    int value = grey[row * Width + column];
                    // Any grey at all is land; only black is sea.
                    if (value > 0) height[x, y] = 1 + (value - 1) * highest / 255;
                }
            }

            MapGenerator.LowerSteepCorners(height);
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++) map.SetCornerHeight(x, y, height[x, y]);
            }
            MapGenerator.FloodSeaLevel(map);
        }
    }
}
