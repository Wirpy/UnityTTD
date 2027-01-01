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

            int? length = null;
            // A line is measured to where it snaps to, not to the mouse.
            if (!area && drag.Count > 0 && tool == Tool.Rail)
            {
                var pieces = RailPieces(drag, dragFrom);
                var piece = pieces[0].Piece;
                to = pieces[pieces.Count - 1].Tile;
                bool straight = piece == TrackPieces.WestEast || piece == TrackPieces.SouthNorth;
                length = straight ? pieces.Count : (pieces.Count + 1) / 2;
            }
            else if (!area && drag.Count > 0 && (tool == Tool.Road || tool == Tool.Tramway))
            {
                var line = RoadTiles(drag);
                to = line[line.Count - 1];
            }

            var map = simulation.Map;
            if (!map.Contains(from) || !map.Contains(to)) return;
            var text = Measure.Text(from, to, area, map.TileHeight(to) - map.TileHeight(from), T, playerOptions.heightInFeet, length);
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
