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

        private void DrawMeasure()
        {
            var e = Event.current;
            if (e.type != EventType.Repaint) return;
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
            var content = new GUIContent(text);
            var style = GUI.skin.box;
            var size = style.CalcSize(content);
            // Above the mouse, as the price is below it.
            var mouse = e.mousePosition;
            GUI.Box(new Rect(Mathf.Min(mouse.x + 18f, ScreenW - size.x), Mathf.Max(toolbarBottom, mouse.y - size.y - 6f), size.x, size.y), content, style);
        }
    }
}
