using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Paints a manager's face from its number.</summary>
    public partial class GameRunner
    {
        private const int FaceWidth = 46, FaceHeight = 56;
        private readonly Dictionary<int, Texture2D> faces = new Dictionary<int, Texture2D>();

        private static readonly Color32[] Skins =
            { new Color32(247, 211, 180, 255), new Color32(232, 184, 144, 255), new Color32(196, 142, 102, 255), new Color32(150, 100, 68, 255), new Color32(96, 64, 46, 255) };
        private static readonly Color32[] Hairs =
            { new Color32(30, 24, 22, 255), new Color32(92, 56, 30, 255), new Color32(160, 100, 40, 255), new Color32(226, 190, 96, 255), new Color32(176, 60, 30, 255), new Color32(190, 190, 192, 255) };
        private static readonly Color32[] Cloths =
            { new Color32(44, 52, 92, 255), new Color32(60, 60, 64, 255), new Color32(110, 40, 46, 255), new Color32(44, 92, 62, 255), new Color32(120, 90, 56, 255), new Color32(70, 110, 150, 255) };

        private Texture2D FacePicture(int face)
        {
            if (faces.TryGetValue(face, out var made)) return made;
            // Trying one face after another would otherwise keep them all.
            if (faces.Count > 64)
            {
                foreach (var old in faces.Values) Destroy(old);
                faces.Clear();
            }

            var pixels = new Color32[FaceWidth * FaceHeight];
            // Rows are counted from the top here, and the picture's from the bottom.
            void Dot(int x, int y, Color32 colour)
            {
                if (x >= 0 && y >= 0 && x < FaceWidth && y < FaceHeight) pixels[(FaceHeight - 1 - y) * FaceWidth + x] = colour;
            }
            void Box(int left, int top, int width, int height, Color32 colour)
            {
                for (int y = top; y < top + height; y++)
                {
                    for (int x = left; x < left + width; x++) Dot(x, y, colour);
                }
            }
            void Oval(float cx, float cy, float rx, float ry, Color32 colour, int from = 0, int to = FaceHeight)
            {
                for (int y = from; y < to; y++)
                {
                    for (int x = 0; x < FaceWidth; x++)
                    {
                        float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                        if (dx * dx + dy * dy <= 1f) Dot(x, y, colour);
                    }
                }
            }

            int Part(int part) => ManagerFace.Get(face, part);
            var skin = Skins[Part(0)];
            var shade = Color32.Lerp(skin, new Color32(60, 30, 20, 255), 0.3f);
            var hair = Hairs[Part(2)];
            var cloth = Cloths[Part(8)];
            var white = new Color32(245, 245, 245, 255);
            var dark = new Color32(35, 30, 30, 255);
            int hairStyle = Part(1);

            Box(0, 0, FaceWidth, FaceHeight, new Color32(150, 170, 180, 255));
            // Long hair falls behind the shoulders.
            if (hairStyle == 4 || hairStyle == 5) Box(8, 18, 30, hairStyle == 5 ? 34 : 24, hair);
            if (hairStyle == 6) Oval(23f, 9f, 7f, 6f, hair);
            Oval(23f, 58f, 22f, 13f, cloth);
            Box(19, 38, 8, 9, shade);
            for (int i = 0; i < 7; i++) Box(20 - i / 3, 46 + i, 6 + 2 * (i / 3), 1, white);
            Box(22, 47, 2, 9, Color32.Lerp(cloth, new Color32(220, 40, 40, 255), 0.7f));
            Oval(11f, 27f, 3f, 4f, shade);
            Oval(35f, 27f, 3f, 4f, shade);
            Oval(23f, 26f, 12.5f, 16f, skin);

            if (hairStyle == 1) Oval(23f, 17f, 12.5f, 7f, hair, 0, 17);
            else if (hairStyle == 2 || hairStyle == 5 || hairStyle == 6) Oval(23f, 19f, 13.5f, 11f, hair, 0, 18);
            else if (hairStyle == 3)
            {
                Oval(20f, 17f, 13f, 10f, hair, 0, 17);
                Box(10, 16, 4, 6, hair);
            }
            else if (hairStyle == 4) Oval(23f, 20f, 14f, 12f, hair, 0, 20);
            else if (hairStyle == 7)
            {
                for (int i = 0; i < 7; i++) Oval(11f + i * 4f, 15f - 3f * Mathf.Sin(i / 6f * Mathf.PI), 3.6f, 3.6f, hair);
            }
            if (hairStyle != 0 && hairStyle != 1)
            {
                Box(10, 17, 3, 9, hair);
                Box(33, 17, 3, 9, hair);
            }

            int eyes = Part(3);
            var iris = eyes == 0 ? dark : eyes == 1 ? new Color32(70, 110, 180, 255) : eyes == 2 ? new Color32(70, 130, 80, 255) : new Color32(110, 70, 40, 255);
            foreach (int x in new[] { 15, 26 })
            {
                Box(x, 24, 5, 3, white);
                Box(x + 2, 24, 2, 3, iris);
                Box(x, 21, 5, 1, hair);
            }
            int nose = Part(4);
            Box(22, 27, 2, nose == 1 ? 7 : 5, shade);
            if (nose >= 2) Box(nose == 2 ? 21 : 20, 31, nose == 2 ? 4 : 6, 2, shade);

            var lips = new Color32(150, 60, 60, 255);
            int mouth = Part(5);
            if (mouth == 0) Box(19, 36, 8, 1, lips);
            else if (mouth == 1)
            {
                Box(19, 36, 8, 1, lips);
                Box(18, 35, 1, 1, lips);
                Box(27, 35, 1, 1, lips);
            }
            else if (mouth == 2) Box(19, 35, 8, 3, lips);
            else if (mouth == 3)
            {
                Box(18, 35, 10, 3, lips);
                Box(19, 36, 8, 1, white);
            }
            else Box(20, 36, 6, 2, lips);

            int beard = Part(7);
            if (beard == 1 || beard == 3) Box(17, 33, 12, 2, hair);
            if (beard == 2 || beard == 3)
            {
                Oval(23f, 41f, 8f, 4f, hair, 38, FaceHeight);
                if (beard == 3) Box(20, 37, 6, 2, hair);
            }
            if (beard == 4)
            {
                Oval(23f, 31f, 12.5f, 13f, hair, 33, FaceHeight);
                Box(19, 36, 8, 2, lips);
            }

            int glasses = Part(6);
            if (glasses > 0)
            {
                var frame = glasses == 1 ? dark : new Color32(190, 150, 60, 255);
                foreach (int x in new[] { 13, 25 })
                {
                    Box(x, 22, 9, 1, frame);
                    Box(x, 28, 9, 1, frame);
                    Box(x, 22, 1, 7, frame);
                    Box(x + 8, 22, 1, 7, frame);
                }
                Box(22, 24, 3, 1, frame);
            }

            var picture = new Texture2D(FaceWidth, FaceHeight, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            picture.SetPixels32(pixels);
            picture.Apply();
            faces[face] = picture;
            return picture;
        }
    }
}
