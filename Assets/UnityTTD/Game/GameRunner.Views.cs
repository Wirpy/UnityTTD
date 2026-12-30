using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The list of signs, moving names about, and extra views of the map.</summary>
    public partial class GameRunner
    {
        /// <summary>The next click on the map puts the sign there.</summary>
        private void MoveSign(int id)
        {
            PickTool(Tool.Look);
            placing = tile => new MoveSignCommand(id, tile);
            message = T("Click where the sign is to go.");
        }

        private void MoveStationName(TileCoord station)
        {
            PickTool(Tool.Look);
            placing = tile => new MoveStationNameCommand(station, tile);
            message = T("Click the part of the station to write its name over.");
        }

        private void MoveWaypointName(TileCoord waypoint)
        {
            PickTool(Tool.Look);
            placing = tile => new MoveWaypointNameCommand(waypoint, tile);
            message = T("Click the track of the waypoint to write its name over.");
        }

        private void DrawSignList()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("Filter"), GUILayout.ExpandWidth(false));
            current.Filter = TextBox("sign filter " + current.Serial, current.Filter, Sign.MaxLength);
            if (current.Filter.Length > 0 && Small("Clear")) current.Filter = "";
            current.MatchCase = GUILayout.Toggle(current.MatchCase, T("Match case"), GUILayout.ExpandWidth(false));
            GUILayout.EndHorizontal();

            var shown = new List<Sign>();
            foreach (var sign in simulation.Signs)
            {
                if (sign.Text.IndexOf(current.Filter, current.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase) >= 0) shown.Add(sign);
            }
            shown.Sort((a, b) =>
            {
                int order = Listing.Natural(a.Text, b.Text);
                return order != 0 ? order : a.Id.CompareTo(b.Id);
            });
            GUILayout.Label($"{shown.Count} {T("signs")}");

            // Sent after the list is drawn, so that it does not change under the loop.
            Command act = null;
            foreach (var sign in shown)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(sign.Text);
                GUILayout.FlexibleSpace();
                if (Small("Show")) Look(sign.Tile);
                if (sign.Owner == localCompany || simulation.Editing)
                {
                    if (Small("Rename"))
                    {
                        Look(sign.Tile);
                        ClickWithSignTool(sign.Tile);
                    }
                    if (Small("Move")) MoveSign(sign.Id);
                    if (Small("x")) act = new RenameSignCommand(sign.Id, "");
                }
                GUILayout.EndHorizontal();
            }
            if (act != null) Do(act, r => message = r.Error ?? "");
        }

        private const float ViewFoot = 26f;

        private static Rect ExtraRoom(GameWindow open) =>
            new Rect(4f, CaptionHeight + 4f, open.Area.width - 8f, open.Area.height - CaptionHeight - ViewFoot - 10f);

        /// <summary>Another view of the map, starting where the main one looks. Several can be open.</summary>
        private void OpenExtraView(Vector3 point)
        {
            OpenExtraView();
            var view = windows.FindLast(w => !w.Closed && w.Kind == Window.ExtraView);
            if (view != null) view.Target = point;
        }

        private void OpenExtraView()
        {
            var orbit = Orbit();
            if (orbit == null) return;
            int number = 1;
            while (Find(Window.ExtraView, id: number) != null) number++;
            Open(Window.ExtraView, id: number);
            var view = Find(Window.ExtraView, id: number);
            view.Target = orbit.Target;
            view.Distance = Mathf.Min(orbit.Distance, 60f);
            view.Angle = orbit.Angle;
        }

        private void DrawExtraView()
        {
            var shown = current;
            var room = ExtraRoom(shown);
            if (shown.View == null) shown.View = new VehicleView(transform);
            GUI.Box(room, GUIContent.none);
            GUI.DrawTexture(new Rect(room.x + 1f, room.y + 1f, room.width - 2f, room.height - 2f), shown.View.Picture);
            DragView(shown, room);

            var foot = new Rect(room.x, room.yMax + 2f, 28f, ViewFoot);
            var style = barButtons[(int)Tint.Grey];
            if (IconButtonAt(foot, "zoom_in", T("Zoom in"), false, style)) shown.Distance = Mathf.Max(5f, shown.Distance * 0.8f);
            foot.x += foot.width;
            if (IconButtonAt(foot, "zoom_out", T("Zoom out"), false, style)) shown.Distance = Mathf.Min(120f, shown.Distance * 1.25f);
            float half = (room.width - 2f * foot.width) / 2f;
            var button = new Rect(foot.xMax, foot.y, half, ViewFoot);
            var orbit = Orbit();
            if (GUI.Button(button, T("Change viewport")) && orbit != null)
            {
                shown.Target = orbit.Target;
                shown.Distance = Mathf.Min(orbit.Distance, 120f);
                shown.Angle = orbit.Angle;
            }
            button.x += half;
            if (GUI.Button(button, T("Change main view")) && orbit != null) orbit.LookAt(shown.Target, shown.Distance);
        }

        /// <summary>Dragging the picture moves what it looks at, and the wheel zooms it.</summary>
        private void DragView(GameWindow shown, Rect room)
        {
            var e = Event.current;
            int control = GUIUtility.GetControlID(FocusType.Passive);
            bool over = room.Contains(e.mousePosition);
            if (e.type == EventType.MouseDown && over)
            {
                GUIUtility.hotControl = control;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == control)
            {
                // The ground follows the mouse.
                var turn = Quaternion.Euler(0f, shown.Angle.eulerAngles.y, 0f);
                var move = turn * new Vector3(-e.delta.x, 0f, e.delta.y) * (shown.Distance / Mathf.Max(100f, room.height));
                var map = simulation.Map;
                var target = shown.Target + move;
                shown.Target = new Vector3(Mathf.Clamp(target.x, 0f, map.Width), target.y, Mathf.Clamp(target.z, 0f, map.Height));
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && GUIUtility.hotControl == control)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }
            else if (e.type == EventType.ScrollWheel && over)
            {
                shown.Distance = Mathf.Clamp(shown.Distance * (e.delta.y > 0 != playerOptions.invertZoom ? 1.1f : 0.9f), 5f, 120f);
                e.Use();
            }
        }

        private void UpdateExtraViews()
        {
            var main = Camera.main;
            foreach (var open in windows)
            {
                if (open.Kind != Window.ExtraView || open.View == null) continue;
                if (open.Closed || open.Rolled || main == null)
                {
                    open.View.Hide();
                    continue;
                }
                var room = ExtraRoom(open);
                open.View.Fit((int)(room.width * uiScale), (int)(room.height * uiScale));
                open.View.Watch(open.Target, open.Angle, open.Distance, main.fieldOfView);
            }
        }

        private readonly List<(Vector3, float)> extraLooks = new List<(Vector3, float)>();

        /// <summary>Where the small views look (extra views, windows and the newspaper), so that a large map is drawn there too.</summary>
        private List<(Vector3, float)> ExtraLooks()
        {
            extraLooks.Clear();
            foreach (var open in windows)
            {
                if (open.Closed || open.Rolled) continue;
                if (open.Kind == Window.ExtraView)
                {
                    extraLooks.Add((open.Target, open.Distance));
                    continue;
                }
                if (open.View == null) continue;
                var tile = PlacePictured(open);
                if (tile.HasValue) extraLooks.Add((new Vector3(tile.Value.X + 0.5f, 0f, tile.Value.Y + 0.5f), 5f));
                else if (open.Kind == Window.Vehicle && PlaceOf(open.Id) is Vector3 vehicle) extraLooks.Add((vehicle, 5f));
            }
            if (paperView != null && papers.Count > 0 && papers[0].Tile is TileCoord news)
                extraLooks.Add((new Vector3(news.X + 0.5f, 0f, news.Y + 0.5f), 5f));
            return extraLooks;
        }
    }
}
