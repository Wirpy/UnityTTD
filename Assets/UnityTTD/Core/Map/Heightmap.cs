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
        internal void Shape(GameMap map, int highest, int turn = 0)
        {
            turn &= 3;
            // The picture's size once it has been turned.
            int wide = turn % 2 == 0 ? Width : Height, tall = turn % 2 == 0 ? Height : Width;
            highest = Math.Max(1, Math.Min(GameMap.MaxHeight, highest));
            int columns = map.Width + 1, rows = map.Height + 1;
            double scale = Math.Min(columns / (double)wide, rows / (double)tall);
            double left = (columns - wide * scale) / 2, bottom = (rows - tall * scale) / 2;

            var height = new int[columns, rows];
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++)
                {
                    int column = (int)Math.Floor((x + 0.5 - left) / scale);
                    int row = (int)Math.Floor((y + 0.5 - bottom) / scale);
                    if (column < 0 || row < 0 || column >= wide || row >= tall) continue;
                    int value = Turned(column, row, turn);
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

        /// <summary>A point of the picture after so many quarter turns clockwise. Rows run from south to north.</summary>
        private byte Turned(int column, int row, int turn)
        {
            switch (turn)
            {
                case 1: return grey[column * Width + (Width - 1 - row)];
                case 2: return grey[(Height - 1 - row) * Width + (Width - 1 - column)];
                case 3: return grey[(Height - 1 - column) * Width + row];
                default: return grey[row * Width + column];
            }
        }
    }
}
