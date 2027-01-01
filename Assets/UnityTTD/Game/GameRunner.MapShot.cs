using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// A picture of the whole map, seen from one fixed angle. It is put together from pieces, one
    /// each frame, so that a large map need only be drawn a little at a time. The game waits.
    /// </summary>
    public partial class GameRunner
    {
        /// <summary>The most pixels along either side of the picture.</summary>
        private const int LongestShot = 8192;
        /// <summary>The most pixels for one tile's side, on a small map.</summary>
        private const float SharpestShot = 45f;

        private sealed class MapShot
        {
            public Camera Camera;
            public RenderTexture Target;
            public Texture2D Piece;
            public Color32[] Pixels;
            public int Width, Height, Side, Next;
            /// <summary>Pixels for each unit of the world, and where the picture's lower left is as the camera sees it.</summary>
            public float Scale, Left, Bottom, Near;
            /// <summary>The part of the picture each square of a large map falls on.</summary>
            public List<(Vector2Int Square, Rect Covers)> Squares = new List<(Vector2Int, Rect)>();

            public int Across => (Width + Side - 1) / Side;
            public int Pieces => Across * ((Height + Side - 1) / Side);
        }

        private MapShot mapShot;

        private bool TakingMapShot => mapShot != null;

        private void TakeMapScreenshot()
        {
            if (mapShot != null || Camera.main == null) return;
            var map = simulation.Map;
            var angle = Quaternion.Euler(30f, 45f, 0f);
            var view = Quaternion.Inverse(angle);

            int highest = 0;
            for (int y = 0; y <= map.Height; y++)
            {
                for (int x = 0; x <= map.Width; x++) highest = Mathf.Max(highest, map.CornerHeight(x, y));
            }
            // What stands on a box of the map, as the camera sees it.
            (Vector3 Low, Vector3 High) Seen(float left, float bottom, float right, float top, float height)
            {
                var low = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                var high = -low;
                for (int corner = 0; corner < 8; corner++)
                {
                    var at = view * new Vector3((corner & 1) == 0 ? left : right, (corner & 2) == 0 ? -0.5f : height, (corner & 4) == 0 ? bottom : top);
                    low = Vector3.Min(low, at);
                    high = Vector3.Max(high, at);
                }
                return (low, high);
            }

            // Room above the highest ground for what stands on it.
            float tall = highest * WorldView.LevelHeight + 3f;
            var whole = Seen(0f, 0f, map.Width, map.Height, tall);
            var size = whole.High - whole.Low;
            var shot = new MapShot
            {
                Scale = Mathf.Min(SharpestShot, LongestShot / Mathf.Max(size.x, size.y)),
                Left = whole.Low.x,
                Bottom = whole.Low.y,
                Near = whole.Low.z - 5f,
            };
            shot.Width = Mathf.Clamp(Mathf.CeilToInt(size.x * shot.Scale), 1, LongestShot);
            shot.Height = Mathf.Clamp(Mathf.CeilToInt(size.y * shot.Scale), 1, LongestShot);
            // Small pieces on a large map, so that few squares have to be drawn for each.
            shot.Side = world.Streamed ? Mathf.Clamp(Mathf.RoundToInt(48f * shot.Scale), 128, 1024) : 1024;

            if (world.Streamed)
            {
                int tiles = WorldView.SquareTiles;
                for (int y = 0; y < map.Height; y += tiles)
                {
                    for (int x = 0; x < map.Width; x += tiles)
                    {
                        var box = Seen(x, y, Mathf.Min(map.Width, x + tiles), Mathf.Min(map.Height, y + tiles), tall);
                        var covers = Rect.MinMaxRect((box.Low.x - shot.Left) * shot.Scale, (box.Low.y - shot.Bottom) * shot.Scale,
                            (box.High.x - shot.Left) * shot.Scale, (box.High.y - shot.Bottom) * shot.Scale);
                        shot.Squares.Add((new Vector2Int(x / tiles, y / tiles), covers));
                    }
                }
            }

            try
            {
                shot.Pixels = new Color32[shot.Width * shot.Height];
                shot.Target = new RenderTexture(shot.Side, shot.Side, 24);
                shot.Piece = new Texture2D(shot.Side, shot.Side, TextureFormat.RGBA32, false);
                shot.Camera = new GameObject("Whole map picture").AddComponent<Camera>();
                shot.Camera.transform.SetParent(transform, false);
                shot.Camera.transform.rotation = angle;
                shot.Camera.enabled = false;
                shot.Camera.orthographic = true;
                shot.Camera.orthographicSize = shot.Side / 2f / shot.Scale;
                shot.Camera.aspect = 1f;
                shot.Camera.nearClipPlane = 0.1f;
                shot.Camera.farClipPlane = size.z + 20f;
                shot.Camera.clearFlags = CameraClearFlags.SolidColor;
                shot.Camera.backgroundColor = Color.black;
                shot.Camera.targetTexture = shot.Target;
                mapShot = shot;
            }
            catch (Exception error)
            {
                Release(shot);
                message = error.Message;
            }
        }

        private void TickMapShot()
        {
            var shot = mapShot;
            if (shot == null) return;
            try
            {
                if (shot.Next >= shot.Pieces)
                {
                    SaveMapShot(shot);
                    CancelMapShot();
                    message = $"{T("Picture saved in")} {ScreenshotFolder}";
                    return;
                }

                int left = shot.Next % shot.Across * shot.Side, bottom = shot.Next / shot.Across * shot.Side;
                var piece = new Rect(left, bottom, shot.Side, shot.Side);
                if (world.Streamed)
                {
                    var wanted = new HashSet<Vector2Int>();
                    foreach (var (square, covers) in shot.Squares)
                    {
                        if (covers.Overlaps(piece)) wanted.Add(square);
                    }
                    world.Borrow(wanted);
                    world.Refresh();
                }

                var middle = new Vector3(shot.Left + (left + shot.Side / 2f) / shot.Scale, shot.Bottom + (bottom + shot.Side / 2f) / shot.Scale, shot.Near);
                shot.Camera.transform.position = shot.Camera.transform.rotation * middle;
                world.DrawWoods(true);
                Draw(shot.Camera, shot.Target);
                var was = RenderTexture.active;
                RenderTexture.active = shot.Target;
                shot.Piece.ReadPixels(new Rect(0f, 0f, shot.Side, shot.Side), 0, 0);
                RenderTexture.active = was;

                var colours = shot.Piece.GetPixels32();
                for (int y = 0; y < shot.Side && bottom + y < shot.Height; y++)
                {
                    Array.Copy(colours, y * shot.Side, shot.Pixels, (bottom + y) * shot.Width + left, Mathf.Min(shot.Side, shot.Width - left));
                }
                shot.Next++;
            }
            catch (Exception error)
            {
                CancelMapShot();
                message = error.Message;
            }
        }

        /// <summary>Draws the camera's view into its picture at once.</summary>
        private static void Draw(Camera camera, RenderTexture target)
        {
            var request = new RenderPipeline.StandardRequest();
            if (RenderPipeline.SupportsRenderRequest(camera, request))
            {
                request.destination = target;
                RenderPipeline.SubmitRenderRequest(camera, request);
            }
            else camera.Render();
        }

        private void SaveMapShot(MapShot shot)
        {
            // Where nothing was drawn the camera leaves the alpha at nothing.
            for (int i = 0; i < shot.Pixels.Length; i++) shot.Pixels[i].a = 255;
            var bytes = ImageConversion.EncodeArrayToPNG(shot.Pixels, GraphicsFormat.R8G8B8A8_UNorm, (uint)shot.Width, (uint)shot.Height);
            Directory.CreateDirectory(ScreenshotFolder);
            File.WriteAllBytes(Path.Combine(ScreenshotFolder, $"{simulation.Calendar.Date:yyyy-MM-dd} map {DateTime.Now:HHmmss-fff}.png"), bytes);
        }

        private void CancelMapShot()
        {
            if (mapShot == null) return;
            Release(mapShot);
            mapShot = null;
            if (world != null) world.Borrow(new Vector2Int[0]);
        }

        private static void Release(MapShot shot)
        {
            if (shot.Camera != null) Destroy(shot.Camera.gameObject);
            if (shot.Target != null)
            {
                shot.Target.Release();
                Destroy(shot.Target);
            }
            if (shot.Piece != null) Destroy(shot.Piece);
        }

        private void DrawMapShotProgress()
        {
            if (mapShot == null) return;
            var area = new Rect((ScreenW - 360f) / 2f, ScreenH / 2f - 40f, 360f, 30f);
            GUI.Box(area, $"{T("Taking a picture of the whole map")}: {100 * mapShot.Next / mapShot.Pieces}%  (Esc)", panels[(int)Tint.Grey]);
        }
    }
}
