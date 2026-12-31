using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityTTD.Game
{
    /// <summary>
    /// A list in a scrolled window that only builds the rows in or near view, however long it is.
    /// The others are stood in for by empty space of the height they had when last seen.
    /// </summary>
    internal sealed class LongList
    {
        /// <summary>Built this far above and below what shows, so that scrolling meets no gap.</summary>
        private const float Beyond = 200f;

        private readonly Dictionary<object, float> heights = new Dictionary<object, float>();
        /// <summary>Chosen once for all the events of a frame, which have to build the same things.</summary>
        private readonly HashSet<object> built = new HashSet<object>();
        /// <summary>How far down the window's contents the first row starts.</summary>
        private float top;
        /// <summary>Taken as the height of a row not seen yet.</summary>
        private float typical = 40f;

        /// <param name="scroll">How far down the window is scrolled.</param>
        /// <param name="view">How tall what shows of it is, or more.</param>
        public void Draw<T>(IEnumerable<T> rows, Func<T, object> key, Action<T> draw, float scroll, float view)
        {
            var type = Event.current.type;
            if (type == EventType.Layout) built.Clear();
            float margin = Mathf.Max(GUI.skin.label.margin.bottom, GUI.skin.button.margin.bottom);
            float at = 0f, skipped = 0f;
            foreach (var row in rows)
            {
                var name = key(row);
                if (!heights.TryGetValue(name, out float height)) height = typical;
                float from = top + at;
                at += height;
                if (type == EventType.Layout && from + height >= scroll - Beyond && from <= scroll + view + Beyond) built.Add(name);
                if (!built.Contains(name))
                {
                    skipped += height;
                    continue;
                }
                if (skipped > 0f) GUILayout.Space(skipped);
                skipped = 0f;
                GUILayout.BeginVertical();
                draw(row);
                GUILayout.EndVertical();
                if (Event.current.type != EventType.Repaint) continue;
                var drawn = GUILayoutUtility.GetLastRect();
                heights[name] = typical = drawn.height + margin;
                top = drawn.y - (at - height);
            }
            if (skipped > 0f) GUILayout.Space(skipped);
        }
    }
}
