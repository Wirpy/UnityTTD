using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Buttons with OpenGFX's icons, named when the mouse rests on them.</summary>
    public partial class GameRunner
    {
        private Texture2D iconSheet;
        private Dictionary<string, SpriteRect> icons;

        /// <summary>False if the pictures are missing, so that buttons carry words instead.</summary>
        private bool HasIcons
        {
            get
            {
                if (icons == null)
                {
                    var list = Resources.Load<TextAsset>("OpenGFX/icons");
                    iconSheet = ModAssets.Texture("OpenGFX/icons");
                    if (iconSheet != null) iconSheet.filterMode = FilterMode.Point;
                    icons = list != null && iconSheet != null ? SpriteList.Parse(list.text) : new Dictionary<string, SpriteRect>();
                }
                return icons.Count > 0;
            }
        }

        /// <summary>
        /// A button showing an icon, or its name where there is no such icon. It stays down while
        /// <paramref name="on"/>. True when it was clicked.
        /// </summary>
        private bool IconButtonAt(Rect area, string icon, string name, bool on, GUIStyle style, string title = null, string detail = null)
        {
            bool drawn = icon != null && HasIcons && icons.ContainsKey(icon);
            var named = WithKey(name);
            var tooltip = title == null ? named : title + named.Substring(name.Length);
            if (detail != null) tooltip += "\n" + detail;
            var words = drawn ? new GUIContent("", tooltip) : new GUIContent(name, tooltip);
            bool pressed = GUI.Toggle(area, on, words, style) != on;
            if (drawn && Event.current.type == EventType.Repaint) DrawIcon(area, icon);
            return pressed;
        }

        private void DrawIcon(Rect area, string icon)
        {
            if (!icons.TryGetValue(icon, out var sprite)) return;
            // Shrunk only if it would not fit; whole pixels keep it sharp.
            float scale = Mathf.Min(1f, (area.width - 2f) / sprite.Width, (area.height - 2f) / sprite.Height);
            float w = sprite.Width * scale, h = sprite.Height * scale;
            var place = new Rect(Mathf.Round(area.center.x - w / 2f), Mathf.Round(area.center.y - h / 2f), w, h);
            var part = new Rect(sprite.X / (float)iconSheet.width, 1f - (sprite.Y + sprite.Height) / (float)iconSheet.height,
                sprite.Width / (float)iconSheet.width, sprite.Height / (float)iconSheet.height);
            GUI.DrawTextureWithTexCoords(place, iconSheet, part);
        }

        /// <summary>A line with a cargo's little picture before the words, as in OpenTTD's windows.</summary>
        private void CargoLine(string cargoId, string text)
        {
            var line = GUILayoutUtility.GetRect(100f, 18f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint && HasIcons) DrawIcon(new Rect(line.x + 4f, line.y + 2f, 16f, 14f), "cargo_" + cargoId);
            GUI.Label(new Rect(line.x + 24f, line.y, Mathf.Max(0f, line.width - 24f), line.height), text, oneLine);
        }

        /// <summary>The name of the button under the mouse, this frame and the one before.</summary>
        private string tip = "", shownTip = "";

        private void StartTooltips()
        {
            // Windows draw after everything else, so what they name is shown a frame later.
            if (Event.current.type == EventType.Layout) shownTip = tip;
            if (Event.current.type != EventType.Repaint) return;
            tip = "";
            ForgetTooltip();
        }

        /// <summary>Unity goes on holding the last name, so it is cleared before the buttons are drawn anew.</summary>
        private static void ForgetTooltip()
        {
            if (Event.current.type == EventType.Repaint) GUI.tooltip = "";
        }

        private void NoteTooltip()
        {
            if (Event.current.type == EventType.Repaint && !string.IsNullOrEmpty(GUI.tooltip)) tip = GUI.tooltip;
        }

        /// <summary>Drawn as a window, so that it lies over the others.</summary>
        private void DrawTooltip()
        {
            // Nothing is named out over the map.
            if (string.IsNullOrEmpty(shownTip) || !OverUi(Event.current.mousePosition)) return;
            var style = panels[(int)Tint.Cream];
            var words = new GUIContent(shownTip);
            var size = nameStyle.CalcSize(words);
            var mouse = Event.current.mousePosition;
            var area = new Rect(Mathf.Min(mouse.x + 12f, ScreenW - size.x - 12f), Mathf.Min(mouse.y + 18f, ScreenH - size.y - 8f), size.x + 8f, size.y + 4f);
            var label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            GUI.Window(TipWindowId, area, _ => GUI.Label(new Rect(0f, 0f, area.width, area.height), words, label), GUIContent.none, style);
            GUI.BringWindowToFront(TipWindowId);
        }
    }
}
