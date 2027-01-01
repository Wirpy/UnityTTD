using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// Drawing on a picture of the screen for a bug report. The picture is four bytes a pixel
    /// (red, green, blue, alpha) with the bottom row first, as Unity keeps it.
    /// </summary>
    public static class Markup
    {
        /// <summary>
        /// A straight stroke with round ends from one point to another, counted from the top left.
        /// What falls outside the picture is left out.
        /// </summary>
        public static void Line(byte[] pixels, int width, int height, float fromX, float fromY, float toX, float toY,
            float radius, byte red, byte green, byte blue)
        {
            int left = Math.Max(0, (int)Math.Floor(Math.Min(fromX, toX) - radius));
            int right = Math.Min(width - 1, (int)Math.Ceiling(Math.Max(fromX, toX) + radius));
            int top = Math.Max(0, (int)Math.Floor(Math.Min(fromY, toY) - radius));
            int bottom = Math.Min(height - 1, (int)Math.Ceiling(Math.Max(fromY, toY) + radius));
            float alongX = toX - fromX, alongY = toY - fromY, length = alongX * alongX + alongY * alongY;
            for (int y = top; y <= bottom; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    float px = x + 0.5f - fromX, py = y + 0.5f - fromY;
                    float part = length > 0f ? Math.Max(0f, Math.Min(1f, (px * alongX + py * alongY) / length)) : 0f;
                    float dx = px - part * alongX, dy = py - part * alongY;
                    if (dx * dx + dy * dy > radius * radius) continue;
                    int at = ((height - 1 - y) * width + x) * 4;
                    pixels[at] = red;
                    pixels[at + 1] = green;
                    pixels[at + 2] = blue;
                    pixels[at + 3] = 255;
                }
            }
        }

        /// <summary>
        /// The picture as Windows keeps one on the clipboard (a device independent bitmap):
        /// a header of 40 bytes, then blue, green, red and alpha, bottom row first.
        /// </summary>
        public static byte[] Bitmap(byte[] pixels, int width, int height)
        {
            const int header = 40;
            var bitmap = new byte[header + width * height * 4];
            void Put(int at, int value)
            {
                for (int i = 0; i < 4; i++) bitmap[at + i] = (byte)(value >> (8 * i));
            }
            Put(0, header);
            Put(4, width);
            Put(8, height);
            bitmap[12] = 1; // planes
            bitmap[14] = 32; // bits a pixel
            Put(20, width * height * 4);
            for (int i = 0; i < width * height * 4; i += 4)
            {
                bitmap[header + i] = pixels[i + 2];
                bitmap[header + i + 1] = pixels[i + 1];
                bitmap[header + i + 2] = pixels[i];
                // What the screen leaves see-through would paste as a hole.
                bitmap[header + i + 3] = 255;
            }
            return bitmap;
        }
    }
}
