using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Building through points: pick where track, road or tramway should pass, move, add and take
    /// away points until the line is right, then build it.
    /// </summary>
    public partial class GameRunner
    {
        /// <summary>The rail, road or tramway tool is picking points.</summary>
        private bool byPoints;
        /// <summary>Kept when the tool is put down, so that a plan is not lost by a slip.</summary>
        private readonly List<TileCoord> points = new List<TileCoord>();
        private Tool pointsFor;
        /// <summary>The points whose stretch has been turned to bend one side or the other.</summary>
        private readonly Dictionary<TileCoord, int> bends = new Dictionary<TileCoord, int>();
        /// <summary>All the points are set: the line stays put, and a click off it does nothing.</summary>
        private bool pointsSet;
        /// <summary>The point the mouse is holding, or -1.</summary>
        private int movingPoint = -1;

        private bool ByPoints => byPoints && (tool == Tool.Rail || tool == Tool.Road || tool == Tool.Tramway);

        private List<TileCoord> Route() => RoutePlan.Through(RoutePlan.Bent(points, bends), tool != Tool.Rail);

        /// <summary>
        /// Turns the bend of the stretch under the mouse to the one side, the other, and back to
        /// the shortest way. False if the mouse is not on the line.
        /// </summary>
        private bool FlipStretchAt(Vector2 mouse)
        {
            if (!ByPoints || !TileUnder(mouse, out var tile)) return false;
            var source = new List<int>();
            int at = RoutePlan.StretchAt(RoutePlan.Bent(points, bends, source), tile, tool != Tool.Rail);
            if (at < 0) return false;
            FlipStretch(source[at]);
            return true;
        }

        /// <summary>
        /// The same for the point the mouse is dragging: the stretch leading to it, or the one from
        /// it if that one cannot bend.
        /// </summary>
        private void FlipHeldPoint()
        {
            bool to = movingPoint > 0 && RoutePlan.HasElbow(points[movingPoint - 1], points[movingPoint]);
            if (!to && movingPoint + 1 < points.Count) FlipStretch(movingPoint + 1);
            else if (movingPoint > 0) FlipStretch(movingPoint);
        }

        private void FlipStretch(int at)
        {
            if (!RoutePlan.HasElbow(points[at - 1], points[at]))
            {
                message = T("That stretch runs straight. Move a point to make it bend.");
                return;
            }
            bends.TryGetValue(points[at], out int way);
            bends[points[at]] = (way + 1) % 3;
            message = T("Right click the line again to bend it the other way.");
        }

        private void StartPoints(Tool kind)
        {
            byPoints = true;
            movingPoint = -1;
            // A plan for road is no plan for track.
            if (pointsFor != kind) points.Clear();
            if (points.Count == 0) bends.Clear();
            if (points.Count == 0) pointsSet = false;
            pointsFor = kind;
            message = T("Click to set points, drag to move them. Right click a point to remove it, or the line to bend it the other way. Enter builds.");
        }

        private void HandlePoints(Event e)
        {
            if (points.Count == 0) pointsSet = false;
            if (e.type == EventType.KeyDown)
            {
                if ((e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) || Typing) return;
                e.Use();
                BuildPoints();
            }
            else if (e.type == EventType.MouseDown && e.button == 0)
            {
                movingPoint = -1;
                if (OverUi(e.mousePosition) || !TileUnder(e.mousePosition, out var tile)) return;
                movingPoint = points.IndexOf(tile);
                // A double click sets the last point and stops adding.
                if (movingPoint >= 0 && e.clickCount == 2 && movingPoint == points.Count - 1) pointsSet = true;
                if (movingPoint >= 0) return;
                // On the line it goes between the two points there, otherwise at the end.
                var source = new List<int>();
                int at = RoutePlan.StretchAt(RoutePlan.Bent(points, bends, source), tile, tool != Tool.Rail);
                if (at >= 0) at = source[at];
                if (at < 0 && pointsSet)
                {
                    movingPoint = -1;
                    return;
                }
                movingPoint = at < 0 ? points.Count : at;
                points.Insert(movingPoint, tile);
            }
            else if (e.type == EventType.MouseDrag && e.button == 0 && movingPoint >= 0 && movingPoint < points.Count)
            {
                if (!TileUnder(e.mousePosition, out var tile) || tile.Equals(points[movingPoint])) return;
                // The way its stretch bends goes with the point.
                if (bends.TryGetValue(points[movingPoint], out int way))
                {
                    bends.Remove(points[movingPoint]);
                    bends[tile] = way;
                }
                points[movingPoint] = tile;
            }
            else if (e.rawType == EventType.MouseUp && e.button == 0 && movingPoint >= 0)
            {
                movingPoint = -1;
                // A point dropped on its neighbour becomes one with it.
                for (int i = points.Count - 1; i > 0; i--)
                {
                    if (points[i].Equals(points[i - 1])) points.RemoveAt(i);
                }
            }
        }

        /// <summary>Takes away the point under the mouse, if there is one.</summary>
        private bool RemovePointAt(Vector2 mouse)
        {
            if (!ByPoints || !TileUnder(mouse, out var tile)) return false;
            int at = points.LastIndexOf(tile);
            if (at < 0) return false;
            points.RemoveAt(at);
            movingPoint = -1;
            return true;
        }

        /// <summary>The line through the points, the one to the mouse if it were clicked, and the points themselves.</summary>
        private void PlanPoints(TileCoord? hovered)
        {
            var shown = new List<TileCoord>(points);
            if (!pointsSet && hovered is TileCoord over && movingPoint < 0 && points.Count > 0 && !points.Contains(over)
                && RoutePlan.StretchAt(RoutePlan.Bent(points, bends), over, tool != Tool.Rail) < 0) shown.Add(over);
            var route = RoutePlan.Through(RoutePlan.Bent(shown, bends), tool != Tool.Rail);
            if (route.Count > 1)
            {
                if (tool == Tool.Rail) foreach (var piece in simulation.PlanRailLine(route)) PlanTrack(piece.Tile, piece.Piece);
                else PlanRoad(route);
            }
            foreach (var point in points) PlanRectangle(MiddleOf(point) - Vector2.one * 0.2f, MiddleOf(point) + Vector2.one * 0.2f);
            if (points.Count == 0 && hovered is TileCoord first) PlanBox(first, first);
        }

        private void BuildPoints()
        {
            if (points.Count < 2)
            {
                message = T("Set at least two points.");
                return;
            }
            var route = Route();
            if ((tool == Tool.Rail || tool == Tool.Road) && !LevelFirst(route, DragLock.None)) return;
            Command command = tool == Tool.Rail ? (Command)new BuildRailLineCommand(route, railType) : new BuildRoadLineCommand(route, tool == Tool.Tramway);
            var sound = BuildSound();
            bool tram = tool == Tool.Tramway, rail = tool == Tool.Rail;
            int before = BuiltAlong(route, rail, tram);
            Do(command, result =>
            {
                message = result.Error ?? "";
                PlayResult(result, sound);
                // A line refused part of the way leaves what came before it, and then the points go too.
                if (result.Ok || BuiltAlong(route, rail, tram) != before)
                {
                    points.Clear();
                    world.Refresh();
                }
                foreach (var tile in route) world.DrawAround(tile);
            });
        }

        /// <summary>How much track, road or tramway there is on these tiles.</summary>
        private int BuiltAlong(List<TileCoord> tiles, bool rail, bool tram)
        {
            var map = simulation.Map;
            int built = 0;
            foreach (var tile in tiles)
            {
                if (!map.Contains(tile)) continue;
                if (rail) built += Track.Count(map.TrackAt(tile));
                else if (tram ? map.HasTram(tile) : map[tile] == TileType.Road) built++;
            }
            return built;
        }

        private void DrawPointsChoice()
        {
            GUILayout.Label($"{T("Points")}: {points.Count}");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(T("Build"))) BuildPoints();
            if (GUILayout.Button(T("Undo point")) && points.Count > 0) points.RemoveAt(points.Count - 1);
            if (GUILayout.Button(T("Clear"))) points.Clear();
            GUILayout.EndHorizontal();
            if (points.Count > 0) pointsSet = GUILayout.Toggle(pointsSet, T("Only move points"), GUI.skin.button);
        }
    }
}
