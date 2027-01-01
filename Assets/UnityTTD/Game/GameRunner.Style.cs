using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The look of the controls, after OpenTTD: flat colours with a light edge above and to the
    /// left, a dark one below and to the right, and pressed buttons the other way round.
    /// The pictures are made here, so there are no files to keep.
    /// </summary>
    public partial class GameRunner
    {
        private enum Tint { Grey, Brown, Green, White, Cream }

        private static readonly Color32[] Paints =
        {
            new Color32(140, 140, 140, 255),
            new Color32(176, 148, 116, 255),
            new Color32(112, 144, 92, 255),
            new Color32(212, 212, 208, 255),
            new Color32(204, 188, 140, 255),
        };

        private static readonly Color32[] Captions =
        {
            new Color32(100, 100, 100, 255),
            new Color32(112, 84, 56, 255),
            new Color32(60, 92, 44, 255),
            new Color32(128, 128, 124, 255),
            new Color32(136, 116, 68, 255),
        };

        private static readonly Color32 Ink = new Color32(16, 16, 16, 255);
        private const int CaptionHeight = 20;

        /// <summary>How many pixels of the screen one unit of the interface takes.</summary>
        private static float uiScale = 1f;
        private static float ScreenW => Screen.width / uiScale;
        private static float ScreenH => Screen.height / uiScale;

        private GUISkin skin;
        private GUIStyle[] windowStyles, barButtons, panels;
        private static GUIStyle mapText, nameStyle;
        private GUIStyle townNear, townNearShadow, townFar, townFarShadow;
        private GUIStyle closeBox, shopRow, oneLine, paper, paperDate, headline;

        private Font pixelFont;
        private bool lookedForFont;

        /// <summary>OpenTTD's font, if it is wanted and there.</summary>
        private bool UsesPixelFont
        {
            get
            {
                if (!lookedForFont) pixelFont = Resources.Load<Font>("Fonts/OpenTTD-Sans");
                lookedForFont = true;
                return playerOptions.pixelFont && pixelFont != null;
            }
        }

        /// <summary>The menus, which are not drawn larger on a large screen, keep the plain font.</summary>
        private void UseFont(bool playing)
        {
            bool pixels = playing && UsesPixelFont;
            // Styles without a font of their own take the skin's, at the size it was imported with.
            skin.font = pixels ? pixelFont : null;
            headline.fontSize = pixels ? 20 : 18;
            // Raised to twice its size the letters should stay squares; the sheet is remade as letters are added.
            if (pixels && pixelFont.material != null && pixelFont.material.mainTexture != null) pixelFont.material.mainTexture.filterMode = FilterMode.Point;
        }

        private void FitInterface()
        {
            float chosen = playerOptions.interfaceScale;
            // By itself it grows with the height of the screen, while the toolbar still fits across.
            // Pixel letters are only sharp at whole sizes.
            uiScale = chosen > 0f ? chosen
                : UsesPixelFont ? Mathf.Clamp(Mathf.Round(Mathf.Min(Screen.height / 800f, Screen.width / 1000f)), 1f, 4f)
                : Mathf.Clamp(Mathf.Min(Mathf.Floor(Screen.height / 800f * 4f) / 4f, Screen.width / 1000f), 1f, 3f);
        }

        private static Color32 Lighter(Color32 c) => Color32.Lerp(c, new Color32(255, 255, 255, 255), 0.45f);
        private static Color32 Darker(Color32 c) => Color32.Lerp(c, new Color32(0, 0, 0, 255), 0.45f);

        private static Texture2D Picture(int width, int height, Func<int, int, Color32> at)
        {
            var picture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            // Rows are counted from the top, textures from the bottom.
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++) picture.SetPixel(x, height - 1 - y, at(x, y));
            }
            picture.Apply();
            return picture;
        }

        private static Color32 Edge(int x, int y, int width, int height, Color32 face, bool sunk)
        {
            Color32 light = sunk ? Darker(face) : Lighter(face), dark = sunk ? Lighter(face) : Darker(face);
            if (x == width - 1 || y == height - 1) return dark;
            return x == 0 || y == 0 ? light : face;
        }

        private static Texture2D Bevel(Color32 face, bool sunk = false) =>
            Picture(6, 6, (x, y) => Edge(x, y, 6, 6, face, sunk));

        private static void Ground(GUIStyle style, Texture2D up, Texture2D down, Color text)
        {
            foreach (var state in new[] { style.normal, style.hover, style.focused })
            {
                state.background = up;
                state.textColor = text;
#if UNITY_EDITOR
                // Only there in the editor, where the built-in skin has sharper pictures of its own.
                state.scaledBackgrounds = new Texture2D[0];
#endif
            }
            foreach (var state in new[] { style.active, style.onNormal, style.onHover, style.onActive, style.onFocused })
            {
                state.background = down;
                state.textColor = text;
#if UNITY_EDITOR
                // Only there in the editor, where the built-in skin has sharper pictures of its own.
                state.scaledBackgrounds = new Texture2D[0];
#endif
            }
            style.border = new RectOffset(2, 2, 2, 2);
        }

        private static void Words(GUIStyle style, Color colour)
        {
            foreach (var state in new[] { style.normal, style.hover, style.active, style.focused, style.onNormal, style.onHover, style.onActive, style.onFocused })
            {
                state.textColor = colour;
            }
        }

        private GUIStyle WindowStyle(Color32 face, Color32 caption)
        {
            var frame = Picture(6, CaptionHeight + 6, (x, y) => y < CaptionHeight
                ? Edge(x, y, 6, CaptionHeight, caption, false)
                : Edge(x, y - CaptionHeight, 6, 6, face, false));
            var window = new GUIStyle(skin.window)
            {
                alignment = TextAnchor.UpperCenter,
                padding = new RectOffset(4, 4, CaptionHeight + 3, 4),
                contentOffset = new Vector2(0f, -(CaptionHeight + 1)),
                clipping = TextClipping.Clip,
            };
            Ground(window, frame, frame, Color.white);
            window.border = new RectOffset(2, 2, CaptionHeight + 2, 2);
            return window;
        }

        private readonly Dictionary<Color32, GUIStyle> ownedWindows = new Dictionary<Color32, GUIStyle>();
        private readonly Dictionary<Color32, GUIStyle> boards = new Dictionary<Color32, GUIStyle>();

        /// <summary>A grey window whose title is in its company's colour, as in OpenTTD.</summary>
        private GUIStyle OwnedWindow(int company)
        {
            if (company < 0 || company >= simulation.Companies.Count) return windowStyles[(int)Tint.Grey];
            Color32 colour = WorldView.CompanyColours[(int)simulation.Companies[company].Colour];
            if (!ownedWindows.TryGetValue(colour, out var style))
            {
                // Deep enough that the white title can be read on the light colours too.
                ownedWindows[colour] = style = WindowStyle(Paints[(int)Tint.Grey], Color32.Lerp(colour, new Color32(0, 0, 0, 255), 0.25f));
            }
            return style;
        }

        /// <summary>The colour of a name's board: its company's, lifted so that black words show on it.</summary>
        private static Color32 BoardColour(Color? owner) =>
            owner.HasValue ? (Color32)Color.Lerp(owner.Value, Color.white, 0.3f) : new Color32(168, 168, 168, 255);

        private GUIStyle BoardStyle(Color? owner)
        {
            var colour = BoardColour(owner);
            if (!boards.TryGetValue(colour, out var style))
            {
                var face = Bevel(colour);
                boards[colour] = style = new GUIStyle(nameStyle);
                Ground(style, face, face, Ink);
            }
            return style;
        }

        /// <summary>
        /// A name on its board. Seen through, it loses the board and is written in its colour, as
        /// in OpenTTD. Drawn straight from the style, as a name takes no clicks.
        /// </summary>
        private void DrawBoard(Rect area, string text, Color? owner)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (see[SeeKind.Signs] == SeeMode.SeeThrough) Shadowed(area, text, BoardColour(owner), nameStyle, false);
            else BoardStyle(owner).Draw(area, text, false, false, false, false);
        }

        private GUIStyle shadowed;

        /// <summary>Coloured words over a black shadow, which reads on grey and on the map.</summary>
        private void Shadowed(Rect area, string text, Color colour, GUIStyle like, bool wrap)
        {
            if (shadowed == null) shadowed = new GUIStyle();
            shadowed.font = like.font;
            shadowed.fontSize = like.fontSize;
            shadowed.fontStyle = like.fontStyle;
            shadowed.alignment = like.alignment;
            shadowed.padding = like.padding;
            shadowed.clipping = TextClipping.Clip;
            shadowed.wordWrap = wrap;
            var words = new GUIContent(text);
            shadowed.normal.textColor = Color.black;
            GUI.Label(new Rect(area.x + 1f, area.y + 1f, area.width, area.height), words, shadowed);
            shadowed.normal.textColor = colour;
            GUI.Label(area, words, shadowed);
        }

        private static readonly Color ValueColour = new Color(1f, 0.82f, 0.1f), StoppedColour = new Color(1f, 0.25f, 0.2f);

        /// <summary>A figure in OpenTTD's manner: its name in black, then what it is in colour.</summary>
        private void Figure(Rect area, string name, string value)
        {
            var label = name.Length > 0 ? $"{name}: " : "";
            GUI.Label(area, label, oneLine);
            float used = oneLine.CalcSize(new GUIContent(label)).x - oneLine.padding.right;
            Shadowed(new Rect(area.x + used, area.y, Mathf.Max(0f, area.width - used), area.height), value, ValueColour, oneLine, false);
        }

        /// <summary>The same in a window that lays itself out.</summary>
        private void FigureRow(string name, string value) => Figure(GUILayoutUtility.GetRect(100f, 18f, GUILayout.ExpandWidth(true)), name, value);

        private Texture2D pencil;

        /// <summary>The little pencil on the button that renames.</summary>
        private Texture2D Pencil => pencil != null ? pencil : pencil = Picture(9, 9, (x, y) =>
        {
            int along = x - y + 8, across = x + y - 8;
            if (Mathf.Abs(across) > 2 || along < 1 || along > 15) return new Color32(0, 0, 0, 0);
            return Mathf.Abs(across) == 2 || along < 4 ? Ink : new Color32(236, 236, 236, 255);
        });

        /// <summary>Puts the look on. Called inside OnGUI, where the built-in skin can be copied.</summary>
        private void UseSkin()
        {
            if (skin == null) MakeSkin();
            UseFont(screen == Screens.None);
            GUI.skin = skin;
        }

        private void MakeSkin()
        {
            skin = Instantiate(GUI.skin);
            skin.hideFlags = HideFlags.HideAndDontSave;
            var grey = Paints[(int)Tint.Grey];

            Words(skin.label, Ink);
            Words(skin.toggle, Ink);
            Ground(skin.button, Bevel(grey), Bevel(Darker(Lighter(grey)), true), Ink);
            // Tight, as OpenTTD's windows are.
            skin.button.padding = new RectOffset(5, 5, 1, 2);
            skin.button.margin = new RectOffset(1, 1, 1, 1);
            skin.label.padding = new RectOffset(2, 2, 1, 1);
            skin.label.margin = new RectOffset(3, 3, 0, 0);
            Ground(skin.box, Bevel(grey), Bevel(grey), Ink);
            var field = Bevel(new Color32(232, 232, 224, 255), true);
            Ground(skin.textField, field, field, Ink);
            skin.settings.cursorColor = Ink;

            var trough = Bevel(new Color32(128, 128, 128, 255), true);
            var thumb = Bevel(Paints[(int)Tint.White]);
            Ground(skin.verticalScrollbar, trough, trough, Ink);
            Ground(skin.verticalScrollbarThumb, thumb, thumb, Ink);
            Ground(skin.horizontalScrollbar, trough, trough, Ink);
            Ground(skin.horizontalScrollbarThumb, thumb, thumb, Ink);
            Ground(skin.horizontalSlider, trough, trough, Ink);
            Ground(skin.horizontalSliderThumb, thumb, thumb, Ink);

            windowStyles = new GUIStyle[Paints.Length];
            barButtons = new GUIStyle[Paints.Length];
            panels = new GUIStyle[Paints.Length];
            for (int i = 0; i < Paints.Length; i++)
            {
                Color32 face = Paints[i], caption = Captions[i];
                windowStyles[i] = WindowStyle(face, caption);

                var button = new GUIStyle(skin.button) { padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
                Ground(button, Bevel(face), Bevel(Darker(Lighter(face)), true), Ink);
                barButtons[i] = button;

                var panel = new GUIStyle(skin.box) { padding = new RectOffset(0, 0, 0, 0) };
                Ground(panel, Bevel(face), Bevel(face), Ink);
                panels[i] = panel;
            }

            closeBox = new GUIStyle(barButtons[(int)Tint.Grey]) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

            // Rows of a list: bare until picked.
            var bare = Picture(2, 2, (x, y) => new Color32(0, 0, 0, 0));
            var chosen = Picture(2, 2, (x, y) => new Color32(0, 0, 0, 70));
            shopRow = new GUIStyle(skin.label) { padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
            Ground(shopRow, bare, chosen, Ink);
            shopRow.border = new RectOffset(0, 0, 0, 0);
            oneLine = new GUIStyle(skin.label) { wordWrap = false, clipping = TextClipping.Clip };

            var newsprint = Bevel(new Color32(236, 232, 218, 255));
            paper = new GUIStyle(skin.box) { padding = new RectOffset(0, 0, 0, 0) };
            Ground(paper, newsprint, newsprint, Ink);
            paperDate = new GUIStyle(skin.label) { wordWrap = false };
            headline = new GUIStyle(skin.label) { alignment = TextAnchor.UpperCenter, wordWrap = true, fontStyle = FontStyle.Bold };

            var shade = Picture(2, 2, (x, y) => new Color32(0, 0, 0, 150));
            nameStyle = new GUIStyle(skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(5, 5, 1, 2),
                margin = new RectOffset(0, 0, 0, 0),
                wordWrap = false,
            };
            Ground(nameStyle, shade, shade, Color.white);
            nameStyle.border = new RectOffset(0, 0, 0, 0);

            mapText = new GUIStyle(skin.label) { alignment = TextAnchor.LowerCenter };
            Words(mapText, Color.white);

            townNear = new GUIStyle(mapText) { alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset(2, 3, 1, 2) };
            townNearShadow = new GUIStyle(townNear);
            Words(townNearShadow, Color.black);
            townFar = new GUIStyle(townNear) { fontSize = 10 };
            townFarShadow = new GUIStyle(townNearShadow) { fontSize = 10 };
        }
    }
}
