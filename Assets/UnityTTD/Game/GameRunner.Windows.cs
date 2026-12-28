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
            return false;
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
            float top = toolbarBottom + 2f;
            // The tools stand at the right, as in OpenTTD, and the rest cascade from the left.
            var area = new Rect(10f + step * 36f, top + 8f + step * 28f, size.x, Mathf.Min(size.y, ScreenH - top - StatusHeight));
            if (kind == Window.Build) area = new Rect(ScreenW - size.x - 2f, top, size.x, size.y);
            else if (kind == Window.Options) area = new Rect(ScreenW - size.x - 2f, top + CaptionHeight + ToolButton + 9f, size.x, size.y);
            else if (kind == Window.Editor) area = new Rect(10f, top + 8f, size.x, area.height);
            else if (kind == Window.Map) area = new Rect(ScreenW - size.x - 2f, Mathf.Max(top, ScreenH - size.y - StatusHeight), size.x, size.y);
            windows.Add(new GameWindow { Serial = windowSerial++, Kind = kind, Subject = about, Tile = tile, Id = id, Area = area });
        }

        private void Toggle(Window kind)
        {
            var found = Find(kind);
            if (found != null) Shut(found);
            else Open(kind);
        }

        private static Vector2 SizeOf(Window kind)
        {
            switch (kind)
            {
                case Window.Chain: return new Vector2(720f, 520f);
                case Window.Info: return new Vector2(420f, 460f);
                case Window.Keys: return new Vector2(320f, 520f);
                case Window.Finances: return new Vector2(380f, 560f);
                case Window.Goals: return new Vector2(360f, 200f);
                case Window.Map: return new Vector2(MapPixels + 18f, 440f);
                case Window.Editor: return new Vector2(320f, 420f);
                case Window.Build: return new Vector2(360f, CaptionHeight + ToolButton + 7f);
                case Window.Options: return new Vector2(340f, 100f);
                default: return new Vector2(440f, 520f);
            }
        }

        /// <summary>Shuts a window, putting down whatever tool came with it.</summary>
        private void Shut(GameWindow open)
        {
            open.Closed = true;
            if (open.Kind == Window.Build)
            {
                bar = Bar.None;
                PickTool(Tool.Look);
            }
            else if (open.Kind == Window.Options)
            {
                if (signTile.HasValue) CloseSign();
                else PickTool(Tool.Look);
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
            CloseWindows(w => w.Kind == Window.Info || w.Kind == Window.Orders || w.Kind == Window.CargoHistory);
            foreach (var open in windows)
            {
                open.ListGroup = 0;
                open.Scroll = Vector2.zero;
            }
            DropClosedWindows();
        }

        private void DrawWindows()
        {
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
                var style = windowStyles[(int)PaintOf(shown.Kind)];
                // The bar of tools is sized by hand; the layout would only stretch it.
                var moved = shown.Kind == Window.Build
                    ? GUI.Window(shown.Serial, shown.Area, _ => DrawContents(shown), title, style)
                    : GUILayout.Window(shown.Serial, shown.Area, _ => DrawContents(shown), title, style,
                        GUILayout.Width(shown.Area.width), GUILayout.Height(shown.Area.height));
                // The title stays within reach, and clear of the toolbar.
                moved.x = Mathf.Clamp(moved.x, 60f - moved.width, ScreenW - 60f);
                moved.y = Mathf.Clamp(moved.y, toolbarBottom, ScreenH - StatusHeight - CaptionHeight);
                shown.Area = moved;
            }
        }

        private static Tint PaintOf(Window kind)
        {
            switch (kind)
            {
                case Window.Build:
                case Window.Options: return Tint.Green;
                case Window.Towns:
                case Window.Industries:
                case Window.Subsidies:
                case Window.Chain:
                case Window.Map: return Tint.Brown;
                case Window.News: return Tint.White;
                case Window.Companies:
                case Window.Goals: return Tint.Cream;
                default: return Tint.Grey;
            }
        }

        private string TitleOf(GameWindow open)
        {
            if (open.Kind == Window.Info) return T(InfoTitle());
            if (open.Kind == Window.CargoHistory) return $"{T(HistoryTitle())}: {T("Cargo history")}";
            if (open.Kind == Window.Build) return T(BarName(bar));
            if (open.Kind == Window.Options) return OptionsTitle();
            if (open.Kind == Window.Orders)
            {
                var vehicle = OrderVehicle();
                return vehicle == null ? T("Orders") : $"{T("Orders")}: {T(vehicle.Kind.ToString())} {vehicle.Number}";
            }
            return T(TitleWords(open.Kind));
        }

        private static string TitleWords(Window kind) =>
            kind == Window.Chain ? "Industry chain" : kind == Window.Keys ? "Shortcut keys" : kind == Window.Editor ? "Scenario editor" : kind.ToString();

        private void DrawContents(GameWindow shown)
        {
            current = shown;
            bool was = GUI.changed;
            GUI.changed = false;
            // The close box is at the left of the title, as in OpenTTD.
            if (GUI.Button(new Rect(2f, 2f, CaptionHeight - 4f, CaptionHeight - 4f), "x", closeBox)) Shut(shown);
            if (shown.Kind == Window.Build) DrawBuildBar();
            else
            {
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
                    case Window.CargoHistory: DrawCargoHistory(); break;
                    case Window.Chain: DrawChain(); break;
                    case Window.Keys: DrawKeys(); break;
                    case Window.Finances:
                        if (simulation.Economy.InRecession) GUILayout.Label(T("Recession: industries send out half as much."));
                        FinancePanel.Draw(simulation, MyCompany, command => Do(command, r => message = r.Error ?? (command is BorrowCommand ? "Money borrowed." : "Loan repaid.")), Money, T);
                        break;
                    case Window.Companies: DrawLeague(); break;
                    case Window.Goals: DrawGoals(); break;
                    case Window.Map: DrawMap(); break;
                    case Window.Editor: DrawEditor(); break;
                    case Window.Options: DrawToolOptions(); break;
                }
                GUILayout.EndScrollView();
            }
            if (GUI.changed) sounds.Play(SoundId.Click);
            GUI.changed = was;
            NoteTooltip();
            GUI.DragWindow(new Rect(0f, 0f, 10000f, CaptionHeight));
            current = null;
        }

        private void DrawGoals()
        {
            var goals = simulation.Settings.goals;
            if (goals.Length == 0) GUILayout.Label(T("No goals in this game."));
            for (int i = 0; i < goals.Length; i++)
            {
                var goal = goals[i];
                var state = simulation.GoalStateOf(i);
                string how = state == GoalState.Open ? goal.kind == Goal.Money ? $"{Money(simulation.GoalProgress(goal))} of {Money(goal.target)}" : $"{simulation.GoalProgress(goal):N0} of {goal.target:N0}" : state.ToString().ToLowerInvariant();
                GUILayout.Label($"{T("Goal")}: {goal.Describe(sum => Money(sum))} ({how})");
            }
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
