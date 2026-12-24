using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The windows: any number can be open at once. Each is dragged by its title, and clicking one
    /// brings it to the front.
    /// </summary>
    public partial class GameRunner
    {
        private sealed class GameWindow
        {
            public int Serial;
            public Window Kind;
            /// <summary>What an information window is about.</summary>
            public Subject Subject;
            /// <summary>Where it stands, for those that stay put.</summary>
            public TileCoord Tile;
            /// <summary>The id of the vehicle or company, or the place of the town in the list.</summary>
            public int Id;
            public Rect Area;
            public Vector2 Scroll;
            public VehicleKind ListKind;
            /// <summary>The group whose vehicles are listed, or 0 for all.</summary>
            public int ListGroup;
            public string Filter = "";
            public int Sort;
            public bool Descending;
            public bool Closed;
            /// <summary>The camera of a vehicle's window.</summary>
            public VehicleView View;
        }

        private readonly List<GameWindow> windows = new List<GameWindow>();
        /// <summary>The window being drawn.</summary>
        private GameWindow current;
        private int windowSerial = 100;

        private bool OverWindows(Vector2 point)
        {
            foreach (var open in windows)
            {
                if (!open.Closed && open.Area.Contains(point)) return true;
            }
            return showMap && MapArea.Contains(point);
        }

        private GameWindow Find(Window kind, Subject about = Subject.Vehicle, TileCoord tile = default, int id = 0) =>
            windows.Find(w => !w.Closed && w.Kind == kind && w.Subject == about && w.Tile.Equals(tile) && w.Id == id);

        /// <summary>Opens a window, or brings it to the front if it is open already.</summary>
        private void Open(Window kind, Subject about = Subject.Vehicle, TileCoord tile = default, int id = 0)
        {
            var found = Find(kind, about, tile, id);
            if (found != null)
            {
                GUI.BringWindowToFront(found.Serial);
                return;
            }
            var size = SizeOf(kind);
            // Each new window steps down and left of the ones before, so that none is quite hidden.
            int step = windows.Count % 8;
            var area = new Rect(Mathf.Max(0f, Screen.width - size.x - 10f - step * 36f), 10f + step * 32f, size.x, Mathf.Min(size.y, Screen.height - 20f));
            windows.Add(new GameWindow { Serial = windowSerial++, Kind = kind, Subject = about, Tile = tile, Id = id, Area = area });
        }

        private void Toggle(Window kind)
        {
            var found = Find(kind);
            if (found != null) found.Closed = true;
            else Open(kind);
        }

        private static Vector2 SizeOf(Window kind)
        {
            switch (kind)
            {
                case Window.Chain: return new Vector2(720f, 520f);
                case Window.Info: return new Vector2(420f, 460f);
                case Window.Keys: return new Vector2(320f, 520f);
                default: return new Vector2(440f, 520f);
            }
        }

        private void CloseWindows(Predicate<GameWindow> which)
        {
            foreach (var open in windows)
            {
                if (which(open)) open.Closed = true;
            }
        }

        private void DropClosedWindows()
        {
            for (int i = windows.Count - 1; i >= 0; i--)
            {
                if (!windows[i].Closed) continue;
                windows[i].View?.Dispose();
                windows.RemoveAt(i);
            }
        }

        private void ResetWindows()
        {
            placing = null;
            // These hold ids and tiles, which mean something else in another game.
            CloseWindows(w => w.Kind == Window.Info || w.Kind == Window.Orders);
            foreach (var open in windows)
            {
                open.ListGroup = 0;
                open.Scroll = Vector2.zero;
            }
            DropClosedWindows();
        }

        private void DrawWindows()
        {
            if (showMap) DrawMap();
            // Only between events, so that every control keeps its place.
            if (Event.current.type == EventType.Layout) DropClosedWindows();
            // Adding orders ends when their window is left.
            if (placing != null && placing(default) is AddOrderCommand && !windows.Exists(w => w.Kind == Window.Orders && !w.Closed)) placing = null;

            // A copy, as drawing one window can open another.
            foreach (var open in windows.ToArray())
            {
                var shown = open;
                if (shown.Closed) continue;
                current = shown;
                string title = TitleOf(shown);
                current = null;
                var moved = GUILayout.Window(shown.Serial, shown.Area, _ => DrawContents(shown), title,
                    GUILayout.Width(shown.Area.width), GUILayout.Height(shown.Area.height));
                // The title stays within reach.
                moved.x = Mathf.Clamp(moved.x, 60f - moved.width, Screen.width - 60f);
                moved.y = Mathf.Clamp(moved.y, 0f, Screen.height - 30f);
                shown.Area = moved;
            }
        }

        private string TitleOf(GameWindow open)
        {
            if (open.Kind == Window.Info) return T(InfoTitle());
            if (open.Kind == Window.Orders)
            {
                var vehicle = OrderVehicle();
                return vehicle == null ? T("Orders") : $"{T("Orders")}: {T(vehicle.Kind.ToString())} {vehicle.Number}";
            }
            return T(TitleWords(open.Kind));
        }

        private static string TitleWords(Window kind) =>
            kind == Window.Chain ? "Industry chain" : kind == Window.Keys ? "Shortcut keys" : kind.ToString();

        private void DrawContents(GameWindow shown)
        {
            current = shown;
            bool was = GUI.changed;
            GUI.changed = false;
            if (GUI.Button(new Rect(shown.Area.width - 26f, 2f, 22f, 18f), "x")) shown.Closed = true;
            shown.Scroll = GUILayout.BeginScrollView(shown.Scroll);
            switch (shown.Kind)
            {
                case Window.Vehicles: DrawVehicles(); break;
                case Window.Stations: DrawStations(); break;
                case Window.Towns: DrawTowns(); break;
                case Window.Industries: DrawIndustries(); break;
                case Window.Subsidies: DrawSubsidies(); break;
                case Window.Graphs: DrawGraphs(); break;
                case Window.News: DrawNews(); break;
                case Window.Orders: DrawOrdersWindow(); break;
                case Window.Info: DrawInfo(); break;
                case Window.Chain: DrawChain(); break;
                case Window.Keys: DrawKeys(); break;
            }
            GUILayout.EndScrollView();
            if (GUI.changed) sounds.Play(SoundId.Click);
            GUI.changed = was;
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
            current = null;
        }

        /// <summary>A filter box and a button for each thing a list can be sorted by.</summary>
        private void DrawSortAndFilter(params string[] keys)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("Filter"), GUILayout.ExpandWidth(false));
            current.Filter = TextBox("text filter " + current.Serial, current.Filter, 30);
            if (current.Filter.Length > 0 && Small("Clear")) current.Filter = "";
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label(T("Sort by"), GUILayout.ExpandWidth(false));
            for (int i = 0; i < keys.Length; i++)
            {
                string mark = i != current.Sort ? "" : current.Descending ? " ▼" : " ▲";
                if (!GUILayout.Button(T(keys[i]) + mark, GUILayout.ExpandWidth(false))) continue;
                current.Descending = i == current.Sort && !current.Descending;
                current.Sort = i;
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>A text field that the shortcut keys and the camera leave alone while it has the keyboard.</summary>
        private static string TextBox(string name, string text, int length, params GUILayoutOption[] options)
        {
            GUI.SetNextControlName(name);
            var typed = GUILayout.TextField(text, length, options);
            // The name is only sure to be known right here, so the control is remembered.
            if (GUI.GetNameOfFocusedControl() == name) textControl = GUIUtility.keyboardControl;
            return typed;
        }
    }
}
