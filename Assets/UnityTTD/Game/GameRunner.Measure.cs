using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>How long or large what is being dragged out is, beside the mouse.</summary>
    public partial class GameRunner
    {
        /// <summary>Where a drag that builds as it goes, such as road, began and has got to.</summary>
        private TileCoord? paintFrom;
        private TileCoord paintTo;

        private GUIStyle measureStyle;
        /// <summary>Where the box under the pointer ended this frame, or 0 if there is none.</summary>
        private float measureBottom;

        private void DrawMeasure()
        {
            var e = Event.current;
            if (e.type != EventType.Repaint) return;
            measureBottom = 0f;
            TileCoord from, to;
            bool area = tool == Tool.Station || tool == Tool.Convert;
            if (areaStart.HasValue)
            {
                from = areaStart.Value;
                to = areaEnd;
                area = true;
            }
            else if (drag.Count > 0)
            {
                from = drag[0];
                to = drag[drag.Count - 1];
            }
            else if (paintFrom.HasValue)
            {
                from = paintFrom.Value;
                to = paintTo;
            }
            else return;

            var map = simulation.Map;
            var text = Measure.Text(from, to, area, map.TileHeight(to) - map.TileHeight(from), T, playerOptions.heightInFeet);
            if (text == null) return;
            if (measureStyle == null || measureStyle.font != GUI.skin.label.font)
            {
                var yellow = Bevel(new Color32(252, 248, 128, 255));
                measureStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset(5, 5, 2, 3) };
                Ground(measureStyle, yellow, yellow, Ink);
            }
            var content = new GUIContent(text);
            var size = measureStyle.CalcSize(content);
            // Centred under the pointer in yellow, as in OpenTTD; the price goes under it.
            var mouse = e.mousePosition;
            var box = new Rect(Mathf.Clamp(mouse.x - size.x / 2f, 0f, Mathf.Max(0f, ScreenW - size.x)),
                Mathf.Min(mouse.y + 24f, ScreenH - size.y), size.x, size.y);
            GUI.Box(box, content, measureStyle);
            measureBottom = box.yMax;
        }
    }
}
