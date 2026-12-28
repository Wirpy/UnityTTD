using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Buttons with OpenGFX's icons, named when the mouse rests on them.</summary>
    public partial class GameRunner
    {
        private const float IconButton = 32f;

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
        private bool IconPressed(string icon, string name, bool on = false, float width = IconButton)
        {
            bool drawn = icon != null && HasIcons && icons.ContainsKey(icon);
            var area = GUILayoutUtility.GetRect(width, IconButton, GUILayout.Width(width), GUILayout.Height(IconButton));
            var words = drawn ? new GUIContent("", name) : new GUIContent(name, name);
            bool pressed = GUI.Toggle(area, on, words, GUI.skin.button) != on;
            if (drawn && Event.current.type == EventType.Repaint)
            {
                var sprite = icons[icon];
                // Shrunk only if it would not fit; whole pixels keep it sharp.
                float scale = Mathf.Min(1f, (area.width - 2f) / sprite.Width, (area.height - 2f) / sprite.Height);
                float w = sprite.Width * scale, h = sprite.Height * scale;
                var place = new Rect(Mathf.Round(area.center.x - w / 2f), Mathf.Round(area.center.y - h / 2f), w, h);
                var part = new Rect(sprite.X / (float)iconSheet.width, 1f - (sprite.Y + sprite.Height) / (float)iconSheet.height,
                    sprite.Width / (float)iconSheet.width, sprite.Height / (float)iconSheet.height);
                GUI.DrawTextureWithTexCoords(place, iconSheet, part);
            }
            return pressed;
        }

        /// <summary>The tools in rows, with the chosen one's name below. Returns the tool picked.</summary>
        private Tool ToolGrid(IReadOnlyList<Tool> tools, Tool chosen, int across)
        {
            var picked = chosen;
            for (int row = 0; row < tools.Count; row += across)
            {
                GUILayout.BeginHorizontal();
                for (int i = row; i < row + across && i < tools.Count; i++)
                {
                    var kind = tools[i];
                    if (IconPressed(SpriteList.ToolIcons[(int)kind], T(ToolNames[(int)kind]), kind == chosen)) picked = kind;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Label(T(ToolNames[(int)chosen]));
            return picked;
        }

        /// <summary>The name of the button under the mouse, drawn over everything else.</summary>
        private void DrawTooltip()
        {
            if (string.IsNullOrEmpty(GUI.tooltip) || Event.current.type != EventType.Repaint) return;
            var words = new GUIContent(GUI.tooltip);
            var size = GUI.skin.box.CalcSize(words);
            var mouse = Event.current.mousePosition;
            GUI.Box(new Rect(Mathf.Min(mouse.x + 12f, Screen.width - size.x - 8f), mouse.y + 18f, size.x + 8f, size.y + 4f), words);
        }
    }
}
