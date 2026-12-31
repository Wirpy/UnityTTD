using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Reporting a bug: one key holds the picture on the screen still, the player draws on it,
    /// and it is copied with the place on the map written under it, ready to paste.
    /// </summary>
    public partial class GameRunner
    {
        private const string ReportName = "Report a bug";
        private const float ReportBar = 34f;

        private static readonly (string name, Color32 colour)[] Pens =
        {
            ("Red", new Color32(255, 30, 30, 255)), ("Yellow", new Color32(255, 230, 0, 255)),
            ("Blue", new Color32(40, 140, 255, 255)), ("White", new Color32(255, 255, 255, 255)),
        };

        private sealed class BugReport
        {
            public Texture2D Picture;
            /// <summary>The picture as it was, for taking strokes back.</summary>
            public byte[] Clean;
            public byte[] Pixels;
            public readonly List<(int pen, List<Vector2> points)> Strokes = new List<(int, List<Vector2>)>();
            public bool Drawing, Changed;
            public int Pen;
            public string Where, Details, Note = "Draw on the picture to show what is wrong.";
        }

        private BugReport report;
        /// <summary>The words on the bar, light enough to be read on its dark ground.</summary>
        private GUIStyle reportNote;
        private bool reportAsked;
        /// <summary>Where the pointer was last, in screen pixels from the top left.</summary>
        private Vector2 pointerAt;

        private static string ReportFolder => Path.Combine(Application.persistentDataPath, "bugs");

        private void AskForReport()
        {
            if (reportAsked || report != null || TakingMapShot) return;
            reportAsked = true;
            StartCoroutine(FreezeScreen());
        }

        /// <summary>The key works in the menus too, where the other shortcuts are not heard.</summary>
        private void HandleReportKey(Event e)
        {
            if (e.type != EventType.KeyDown || e.keyCode == KeyCode.None || listening != null || screen == Screens.None) return;
            string chord = Chord(Plain(e.keyCode), e.shift, e.control || e.command);
            if (!Bound.Any(one => one.Name == ReportName && bindings.KeyOf(one.Entry) == chord)) return;
            AskForReport();
            e.Use();
        }

        private IEnumerator FreezeScreen()
        {
            // The screen is only whole at the end of a frame.
            yield return new WaitForEndOfFrame();
            reportAsked = false;
            var shown = ScreenCapture.CaptureScreenshotAsTexture();
            var picture = new Texture2D(shown.width, shown.height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            picture.SetPixels32(shown.GetPixels32());
            Destroy(shown);
            var clean = picture.GetRawTextureData();
            // Whatever the screen says is see-through is shown solid.
            for (int i = 3; i < clean.Length; i += 4) clean[i] = 255;
            picture.LoadRawTextureData(clean);
            picture.Apply();
            report = new BugReport
            {
                Picture = picture,
                Clean = clean,
                Pixels = (byte[])clean.Clone(),
                Where = WhereAmI(),
                Details = DiagnosticsReport(),
            };
            Typing = false;
            drag.Clear();
            HidePlan();
            SetCamera(false);
        }

        private void SetCamera(bool on)
        {
            var orbit = Camera.main != null ? Camera.main.GetComponent<OrbitCamera>() : null;
            if (orbit != null) orbit.enabled = on;
        }

        private void CloseReport()
        {
            Destroy(report.Picture);
            report = null;
            SetCamera(screen == Screens.None);
        }

        private string WhereAmI()
        {
            var text = new StringBuilder();
            text.Append($"{(Application.isEditor ? "Editor" : "Build")}. Map {simulation.Map.Width} x {simulation.Map.Height}, number {simulation.Settings.seed}, date {simulation.Calendar.Date:yyyy-MM-dd}.");
            if (screen != Screens.None) text.Append($" In the menu: {screen}.");
            else
            {
                if (TileUnder(pointerAt / uiScale, out var tile)) text.Append($" Pointer on tile {tile.X}, {tile.Y}.");
                var orbit = Camera.main != null ? Camera.main.GetComponent<OrbitCamera>() : null;
                if (orbit != null)
                {
                    var angle = orbit.Angle.eulerAngles;
                    text.Append($" View on {orbit.Target.x:0}, {orbit.Target.z:0}, distance {orbit.Distance:0}, turn {angle.y:0}, tilt {angle.x:0}.");
                }
                text.Append($" Tool: {ToolNames[(int)tool]}.");
            }
            text.Append($" Errors: {problemCount}.");
            return text.ToString();
        }

        /// <summary>The tiles in the middle of what was drawn, so that a circle round something names it.</summary>
        private string MarkedTiles()
        {
            if (screen != Screens.None) return "";
            var tiles = new List<string>();
            foreach (var (_, points) in report.Strokes)
            {
                float left = points.Min(p => p.x), right = points.Max(p => p.x), top = points.Min(p => p.y), bottom = points.Max(p => p.y);
                var middle = new Vector2((left + right) / 2f, (top + bottom) / 2f) / uiScale;
                if (OverUi(middle) || !TileUnder(middle, out var tile)) continue;
                string name = $"({tile.X}, {tile.Y})";
                if (!tiles.Contains(name)) tiles.Add(name);
            }
            return tiles.Count == 0 ? "" : $" Marked tiles: {string.Join(" ", tiles.Take(8))}.";
        }

        private void DrawReport()
        {
            var e = Event.current;
            var picture = report.Picture;
            float scale = Mathf.Max(1f, uiScale), top = ReportBar * scale;
            float fit = Mathf.Min(Screen.width / (float)picture.width, (Screen.height - top) / picture.height);
            var area = new Rect((Screen.width - picture.width * fit) / 2f, top, picture.width * fit, picture.height * fit);

            if (e.type == EventType.KeyDown)
            {
                bool ctrl = e.control || e.command;
                if (e.keyCode == KeyCode.Escape) CloseReport();
                else if (ctrl && e.keyCode == KeyCode.Z) Undo();
                else if (ctrl && e.keyCode == KeyCode.C) StartCoroutine(Copy());
                e.Use();
                if (report == null) return;
            }
            var at = (e.mousePosition - area.position) / fit;
            if (e.type == EventType.MouseDown && e.button == 0 && area.Contains(e.mousePosition))
            {
                report.Drawing = true;
                report.Strokes.Add((report.Pen, new List<Vector2> { at }));
                Paint(report.Pen, at, at);
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && report.Drawing)
            {
                var (pen, points) = report.Strokes[report.Strokes.Count - 1];
                Paint(pen, points[points.Count - 1], at);
                points.Add(at);
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp) report.Drawing = false;

            if (e.type == EventType.Repaint)
            {
                if (report.Changed)
                {
                    picture.LoadRawTextureData(report.Pixels);
                    picture.Apply();
                    report.Changed = false;
                }
                var colour = GUI.color;
                GUI.color = new Color(0.08f, 0.08f, 0.08f, 1f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = colour;
                GUI.DrawTexture(area, picture, ScaleMode.StretchToFill, false);
            }

            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUILayout.BeginArea(new Rect(4f, 4f, Screen.width / scale - 8f, ReportBar - 6f));
            GUILayout.BeginHorizontal();
            for (int i = 0; i < Pens.Length; i++)
            {
                if (GUILayout.Toggle(report.Pen == i, Pens[i].name, GUI.skin.button, GUILayout.ExpandWidth(false))) report.Pen = i;
            }
            GUILayout.Space(10f);
            if (GUILayout.Button("Undo", GUILayout.ExpandWidth(false))) Undo();
            if (GUILayout.Button("Copy picture", GUILayout.ExpandWidth(false))) StartCoroutine(Copy());
            bool details = GUILayout.Button("Copy details", GUILayout.ExpandWidth(false));
            bool close = GUILayout.Button("Close (Esc)", GUILayout.ExpandWidth(false));
            GUILayout.Space(10f);
            if (reportNote == null) reportNote = new GUIStyle(GUI.skin.label) { normal = { textColor = Color.white }, hover = { textColor = Color.white } };
            GUILayout.Label(report.Note, reportNote);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            GUI.matrix = matrix;

            if (details)
            {
                GUIUtility.systemCopyBuffer = FullReport();
                report.Note = "Details copied. Paste them after the picture.";
            }
            if (close) CloseReport();
        }

        private void Paint(int pen, Vector2 from, Vector2 to)
        {
            var picture = report.Picture;
            var colour = Pens[pen].colour;
            float radius = Mathf.Max(2f, picture.height / 320f);
            Markup.Line(report.Pixels, picture.width, picture.height, from.x, from.y, to.x, to.y, radius, colour.r, colour.g, colour.b);
            report.Changed = true;
        }

        private void Undo()
        {
            if (report.Strokes.Count == 0) return;
            report.Strokes.RemoveAt(report.Strokes.Count - 1);
            report.Drawing = false;
            Array.Copy(report.Clean, report.Pixels, report.Clean.Length);
            foreach (var (pen, points) in report.Strokes)
            {
                Paint(pen, points[0], points[0]);
                for (int i = 1; i < points.Count; i++) Paint(pen, points[i - 1], points[i]);
            }
            report.Changed = true;
        }

        private string FullReport() => report.Where + MarkedTiles() + Environment.NewLine + report.Details;

        /// <summary>Writes where it was under the picture, keeps both on disk and copies the picture.</summary>
        private IEnumerator Copy()
        {
            yield return new WaitForEndOfFrame();
            if (report == null) yield break;
            report.Picture.LoadRawTextureData(report.Pixels);
            report.Picture.Apply();
            var whole = WithCaption(report.Picture, report.Where + MarkedTiles());
            try
            {
                Directory.CreateDirectory(ReportFolder);
                var file = Path.Combine(ReportFolder, $"{DateTime.Now:yyyy-MM-dd HHmmss}");
                File.WriteAllBytes(file + ".png", whole.EncodeToPNG());
                File.WriteAllText(file + ".txt", FullReport());
                report.Note = WindowsClipboard.SetBitmap(Markup.Bitmap(whole.GetRawTextureData(), whole.width, whole.height))
                    ? "Picture copied. Paste it in the chat with Ctrl+V."
                    : $"Could not copy. The picture is saved in {ReportFolder}";
            }
            catch (Exception error)
            {
                report.Note = error.Message;
            }
            Destroy(whole);
        }

        /// <summary>The picture with a dark band under it and these words on the band.</summary>
        private static Texture2D WithCaption(Texture2D picture, string words)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            int size = Mathf.Max(14, picture.height / 60), width = picture.width;
            font.RequestCharactersInTexture(words, size);

            // Broken into lines between words.
            var lines = new List<string> { "" };
            float Wide(string text) => text.Sum(c => font.GetCharacterInfo(c, out var info, size) ? info.advance : 0);
            foreach (var word in words.Split(' '))
            {
                var line = lines[lines.Count - 1];
                var longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length == 0 || Wide(longer) <= width - 16) lines[lines.Count - 1] = longer;
                else lines.Add(word);
            }

            int step = size * 4 / 3, band = lines.Count * step + 10, height = picture.height + band;
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            RenderTexture.active = target;
            GL.Clear(true, true, new Color(0.1f, 0.1f, 0.1f, 1f));
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, width, height, 0f);
            Graphics.DrawTexture(new Rect(0f, 0f, width, picture.height), picture);
            font.material.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(Color.white);
            for (int row = 0; row < lines.Count; row++)
            {
                float x = 8f, baseline = picture.height + 5 + size + row * step;
                foreach (var c in lines[row])
                {
                    if (!font.GetCharacterInfo(c, out var letter, size)) continue;
                    float left = x + letter.minX, right = x + letter.maxX, top = baseline - letter.maxY, bottom = baseline - letter.minY;
                    GL.TexCoord(letter.uvTopLeft); GL.Vertex3(left, top, 0f);
                    GL.TexCoord(letter.uvTopRight); GL.Vertex3(right, top, 0f);
                    GL.TexCoord(letter.uvBottomRight); GL.Vertex3(right, bottom, 0f);
                    GL.TexCoord(letter.uvBottomLeft); GL.Vertex3(left, bottom, 0f);
                    x += letter.advance;
                }
            }
            GL.End();
            GL.PopMatrix();

            var whole = new Texture2D(width, height, TextureFormat.RGBA32, false);
            whole.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            whole.Apply();
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            return whole;
        }
    }
}
