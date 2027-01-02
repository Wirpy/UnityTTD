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
            /// <summary>The station whose callers a list of vehicles is narrowed to.</summary>
            public TileCoord? CallingAt;
            /// <summary>The cargo a list is narrowed to, or empty for all.</summary>
            public string Cargo = "";
            /// <summary>The accepted cargo the industry directory is narrowed to; <see cref="Cargo"/> is the produced one.</summary>
            public string Accepted = "";
            public bool Cities;
            /// <summary>The order picked in a list of orders, or -1.</summary>
            public int Picked = -1;
            /// <summary>The first and last car picked in a refit window, -1 for the whole train; the cargo picked, and how far the train is slid.</summary>
            public int RefitFrom = -1, RefitTo = -1;
            public string RefitCargo;
            public float RefitSlid;
            /// <summary>Whether a station's or order window also lists vehicles.</summary>
            public bool Callers;
            public bool Closed;
            /// <summary>Higher for the window that was opened or clicked more lately.</summary>
            public int Touched;
            /// <summary>What an extra view of the map looks at, and from how far and which way.</summary>
            public Vector3 Target;
            public float Distance;
            public Quaternion Angle;
            public bool MatchCase;
            /// <summary>Which stations the station list shows, and whether its cargoes are spread out.</summary>
            public StationFilter Stations;
            public bool Cargoes;
            /// <summary>The camera of a vehicle's window or an extra view.</summary>
            public VehicleView View;
            /// <summary>The size the picture of a place was last drawn at.</summary>
            public Vector2 Pictured;
            /// <summary>Rolled up, so that only its title shows.</summary>
            public bool Rolled;
            /// <summary>Kept open when all windows are shut together.</summary>
            public bool Pinned;
            /// <summary>What a list of models to buy shows and has picked.</summary>
            public ShopState Shop;
            /// <summary>The rows of a list of vehicles, worked out once for each time it is drawn.</summary>
            public List<IVehicle> Listed;
        }

        private readonly List<GameWindow> windows = new List<GameWindow>();
        /// <summary>The window being drawn.</summary>
        private GameWindow current;
        private int windowSerial = 100;

        private bool OverWindows(Vector2 point)
        {
            foreach (var open in windows)
            {
                if (!open.Closed && Covers(open).Contains(point)) return true;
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
            if (Resizes(kind) && TryWantedSize(kind, out var wanted)) size = wanted;
            // Each new window steps down and left of the ones before, so that none is quite hidden.
            int step = windows.Count % 8;
            float top = toolbarBottom + 2f;
            // The tools stand at the right, as in OpenTTD, and the rest cascade from the left.
            var area = new Rect(10f + step * 36f, top + 8f + step * 28f, size.x, Mathf.Min(size.y, ScreenH - top - StatusHeight));
            // Each further toolbar stands under the ones already there.
            int bars = windows.FindAll(w => !w.Closed && w.Kind == Window.Build).Count;
            if (kind == Window.Build) area = new Rect(ScreenW - size.x - 2f, top + bars * (BuildBarHeight + 2f), size.x, size.y);
            else if (kind == Window.Options) area = new Rect(ScreenW - size.x - 2f, top + Mathf.Max(1, bars) * (BuildBarHeight + 2f), size.x, size.y);
            else if (kind == Window.Editor) area = new Rect(10f, top + 8f, size.x, area.height);
            else if (kind == Window.Map) area = new Rect(ScreenW - size.x - 2f, Mathf.Max(top, ScreenH - size.y - StatusHeight), size.x,
                Mathf.Min(size.y, ScreenH - top - StatusHeight));
            // An industry has little to say.
            if (kind == Window.Info && about == Subject.Industry) area.height = Mathf.Min(area.height, 390f);
            windows.Add(new GameWindow { Touched = ++touches, Serial = windowSerial++, Kind = kind, Subject = about, Tile = tile, Id = id, Area = area });
        }

        private int touches;

        /// <summary>Shuts the window last opened or clicked, leaving pinned ones. False if there is none.</summary>
        private bool CloseFrontWindow()
        {
            GameWindow front = null;
            foreach (var open in windows)
            {
                if (!open.Closed && !open.Pinned && (front == null || open.Touched > front.Touched)) front = open;
            }
            if (front == null) return false;
            Shut(front);
            return true;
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
                case Window.Keys: return new Vector2(380f, 560f);
                case Window.Performance: return new Vector2(470f, 620f);
                case Window.SeeThrough: return new Vector2(380f, 330f);
                case Window.Signs: return new Vector2(380f, 360f);
                case Window.ExtraView: return new Vector2(360f, 300f);
                case Window.Finances: return new Vector2(440f, 500f);
                case Window.Orders: return new Vector2(560f, 380f);
                case Window.Graphs: return new Vector2(560f, 420f);
                case Window.Company: return new Vector2(400f, 240f);
                case Window.Infrastructure: return new Vector2(340f, 300f);
                case Window.Goals: return new Vector2(360f, 200f);
                case Window.Music: return new Vector2(380f, 420f);
                case Window.Map: return new Vector2(640f, 500f);
                case Window.Editor: return new Vector2(320f, 420f);
                case Window.Build: return new Vector2(360f, CaptionHeight + ToolButton + 7f);
                case Window.Options: return new Vector2(340f, 100f);
                case Window.Vehicle: return new Vector2(300f, 214f);
                case Window.Details: return new Vector2(480f, 600f);
                case Window.League: return new Vector2(440f, 300f);
                case Window.Authority: return new Vector2(420f, 420f);
                case Window.Rating: return new Vector2(400f, 340f);
                case Window.Refit: return new Vector2(360f, 480f);
                case Window.Replace: return new Vector2(360f, 340f);
                case Window.Depot: return new Vector2(480f, 260f);
                case Window.Buy: return new Vector2(340f, 500f);
                case Window.Vehicles: return new Vector2(400f, 380f);
                default: return new Vector2(440f, 520f);
            }
        }

        /// <summary>The smallest a window can be made and still be used.</summary>
        private static Vector2 SmallestOf(Window kind)
        {
            switch (kind)
            {
                case Window.Vehicle: return new Vector2(220f, 196f);
                case Window.Depot: return new Vector2(330f, 180f);
                case Window.Details: return new Vector2(360f, 380f);
                case Window.Buy: return new Vector2(280f, 380f);
                case Window.Vehicles: return new Vector2(320f, 200f);
                case Window.ExtraView: return new Vector2(300f, 180f);
                case Window.Map: return new Vector2(340f, 300f);
                default: return new Vector2(220f, 120f);
            }
        }

        /// <summary>The construction toolbar and the options under it fit what they hold.</summary>
        private static bool Resizes(Window kind) => kind != Window.Build && kind != Window.Options;

        /// <summary>The size this kind of window was last pulled to, which new ones open at.</summary>
        private bool TryWantedSize(Window kind, out Vector2 size)
        {
            size = default;
            foreach (var kept in playerOptions.windowSizes ?? new string[0])
            {
                var parts = kept.Split(' ');
                if (parts.Length != 3 || parts[0] != kind.ToString() || !int.TryParse(parts[1], out int width) || !int.TryParse(parts[2], out int height)) continue;
                var least = SmallestOf(kind);
                size = new Vector2(Mathf.Clamp(width, least.x, Mathf.Max(least.x, ScreenW)), Mathf.Max(height, least.y));
                return true;
            }
            return false;
        }

        private void KeepSize(Window kind, Vector2? size)
        {
            var kept = new List<string>(playerOptions.windowSizes ?? new string[0]);
            kept.RemoveAll(k => k.StartsWith(kind + " "));
            if (size.HasValue) kept.Add($"{kind} {(int)size.Value.x} {(int)size.Value.y}");
            playerOptions.windowSizes = kept.ToArray();
            SavePlayerOptions();
        }

        /// <summary>Shuts a window, putting down whatever tool came with it.</summary>
        private void Shut(GameWindow open)
        {
            open.Closed = true;
            if (open.Kind == Window.Build)
            {
                CloseBar((Bar)open.Id);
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
            CloseWindows(w => w.Kind == Window.Info || w.Kind == Window.Orders || w.Kind == Window.Vehicle || w.Kind == Window.Details
                || w.Kind == Window.Refit || w.Kind == Window.Depot || w.Kind == Window.Buy || w.Kind == Window.CargoHistory || w.Kind == Window.ExtraView
                || w.Kind == Window.Authority || w.CallingAt.HasValue);
            carried = null;
            cloning = null;
            mapIndustry = null;
            ResetPapers();
            foreach (var open in windows)
            {
                open.ListGroup = 0;
                open.Scroll = Vector2.zero;
                open.Listed = null;
            }
            DropClosedWindows();
        }

        /// <summary>The size of the screen that the windows were last placed on.</summary>
        private Vector2 placedOn;

        /// <summary>
        /// When the screen changes size, a window on the right half keeps its distance from the
        /// right edge, and every window is brought back inside.
        /// </summary>
        private void KeepWindowsOnScreen()
        {
            var screenNow = new Vector2(ScreenW, ScreenH);
            if (screenNow == placedOn) return;
            var was = placedOn;
            placedOn = screenNow;
            if (was == Vector2.zero) return;
            foreach (var open in windows)
            {
                var area = open.Area;
                if (area.center.x > was.x / 2f) area.x += screenNow.x - was.x;
                area.x = Mathf.Clamp(area.x, 0f, Mathf.Max(0f, screenNow.x - area.width));
                area.y = Mathf.Clamp(area.y, toolbarBottom, Mathf.Max(toolbarBottom, screenNow.y - StatusHeight - area.height));
                open.Area = area;
            }
        }

        private void DrawWindows()
        {
            // Only between events, so that every control keeps its place.
            if (Event.current.type == EventType.Layout)
            {
                DropClosedWindows();
                KeepWindowsOnScreen();
            }
            // Adding orders ends when their window is left.
            if (placing != null && placing(default) is AddOrderCommand && !windows.Exists(w => w.Kind == Window.Orders && !w.Closed)) placing = null;

            // A copy, as drawing one window can open another.
            foreach (var open in windows.ToArray())
            {
                var shown = open;
                if (shown.Closed) continue;
                current = shown;
                string title = TitleOf(shown);
                int owner = OwnerOf(shown);
                current = null;
                var style = owner >= 0 ? OwnedWindow(owner) : windowStyles[(int)PaintOf(shown.Kind)];
                // Those laid out by hand need no layout, which would only stretch them.
                // The title stands in the middle of its bar. The pixel letters sit higher in their line.
                style.contentOffset = new Vector2(0f, -CaptionHeight + (skin.font != null ? 3f : 0f));
                var area = shown.Area;
                if (shown.Rolled) area.height = CaptionHeight + 2f;
                var moved = shown.Rolled || OwnLayout(shown.Kind)
                    ? GUI.Window(shown.Serial, area, _ => DrawContents(shown), title, style)
                    : GUILayout.Window(shown.Serial, shown.Area, _ => DrawContents(shown), title, style,
                        GUILayout.Width(shown.Area.width), GUILayout.Height(shown.Area.height));
                // The title stays within reach, and clear of the toolbar.
                moved.x = Mathf.Clamp(moved.x, 60f - moved.width, ScreenW - 60f);
                moved.y = Mathf.Clamp(moved.y, toolbarBottom, ScreenH - StatusHeight - CaptionHeight);
                // The size only changes by its corner, not by what the layout makes of it.
                shown.Area = new Rect(moved.x, moved.y, shown.Area.width, shown.Area.height);
            }
        }

        private static bool OwnLayout(Window kind) => kind == Window.Build || kind == Window.Vehicle || kind == Window.Depot
            || kind == Window.Buy || kind == Window.Vehicles || kind == Window.ExtraView || kind == Window.Map;

        /// <summary>The part of the screen a window covers.</summary>
        private static Rect Covers(GameWindow open) =>
            open.Rolled ? new Rect(open.Area.x, open.Area.y, open.Area.width, CaptionHeight + 2f) : open.Area;

        /// <summary>The window whose corner is being pulled, and how far the mouse was from that corner.</summary>
        private GameWindow pulled;
        private Vector2 pulledFrom;
        private const float GripSize = 14f;

        /// <summary>
        /// The bottom right corner, which is pulled to change the size; pressed twice it goes back
        /// to the usual one. It takes the mouse before what is under it does.
        /// </summary>
        private void HandleGrip(GameWindow shown)
        {
            var e = Event.current;
            int control = GUIUtility.GetControlID(FocusType.Passive);
            var size = shown.Area.size;
            var grip = new Rect(size.x - GripSize, size.y - GripSize, GripSize, GripSize);
            if (e.type == EventType.MouseDown && e.button == 0 && grip.Contains(e.mousePosition))
            {
                if (e.clickCount == 2)
                {
                    shown.Area.size = SizeOf(shown.Kind);
                    KeepSize(shown.Kind, null);
                }
                else
                {
                    pulled = shown;
                    pulledFrom = size - e.mousePosition;
                    GUIUtility.hotControl = control;
                }
                e.Use();
            }
            if (pulled != shown || GUIUtility.hotControl != control) return;
            if (e.type == EventType.MouseDrag)
            {
                var least = SmallestOf(shown.Kind);
                var wanted = e.mousePosition + pulledFrom;
                shown.Area.width = Mathf.Round(Mathf.Clamp(wanted.x, least.x, Mathf.Max(least.x, ScreenW - shown.Area.x)));
                shown.Area.height = Mathf.Round(Mathf.Clamp(wanted.y, least.y, Mathf.Max(least.y, ScreenH - StatusHeight - shown.Area.y)));
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp)
            {
                pulled = null;
                GUIUtility.hotControl = 0;
                KeepSize(shown.Kind, shown.Area.size);
                e.Use();
            }
        }

        /// <summary>The company a window belongs to, whose colour its title takes, or -1.</summary>
        private int OwnerOf(GameWindow open)
        {
            switch (open.Kind)
            {
                case Window.Vehicle:
                case Window.Details:
                case Window.Refit: return SubjectVehicle()?.Owner ?? -1;
                case Window.Depot: return simulation.DepotKindAt(open.Tile).HasValue ? simulation.DepotOwner(open.Tile) : -1;
                case Window.Orders:
                case Window.Vehicles:
                case Window.Replace:
                case Window.Buy: return localCompany;
                case Window.Finances:
                case Window.Company:
                case Window.Infrastructure: return open.Id;
                case Window.Info:
                    // A stop on a town street belongs to who built it, not to who owns the road.
                    if (open.Subject == Subject.Station) return simulation.StationAt(open.Tile)?.Owner ?? -1;
                    return open.Subject == Subject.TruckStop ? simulation.TruckStopAt(open.Tile)?.Owner ?? -1 : -1;
                default: return -1;
            }
        }

        /// <summary>
        /// The boxes in the title, as in OpenTTD: shut and rename at the left; show on the map,
        /// roll up, usual size and pin at the right.
        /// </summary>
        private void DrawCaptionBoxes(GameWindow shown)
        {
            const float box = CaptionHeight - 4f;
            if (GUI.Button(new Rect(2f, 2f, box, box), "x", closeBox)) Shut(shown);
            var pin = new Rect(shown.Area.width - box - 2f, 2f, box, box);
            if (IconButtonAt(pin, shown.Pinned ? "pin_down" : "pin_up", T("Keep this window when closing all"), shown.Pinned, closeBox)) shown.Pinned = !shown.Pinned;
            var roll = new Rect(pin.x - box, 2f, box, box);
            float x = roll.x;
            if (Resizes(shown.Kind) && !shown.Rolled)
            {
                x -= box;
                var usual = new Rect(x, 2f, box, box);
                if (GUI.Button(usual, new GUIContent("", T("Back to the usual size")), closeBox))
                {
                    shown.Area.size = SizeOf(shown.Kind);
                    KeepSize(shown.Kind, null);
                }
                if (Event.current.type == EventType.Repaint)
                {
                    // Unity's own black texture is see-through, so the white one is tinted.
                    var was = GUI.color;
                    GUI.color = Ink;
                    GUI.DrawTexture(new Rect(usual.center.x - 3f, usual.center.y - 3f, 6f, 6f), Texture2D.whiteTexture);
                    GUI.color = was;
                }
            }
            var place = shown.Kind == Window.Depot && simulation.DepotKindAt(shown.Tile).HasValue ? shown.Tile : PlacePictured(shown);
            if (place.HasValue && IconButtonAt(new Rect(x - box, 2f, box, box), "locate", T("Show"), false, closeBox)) Look(place.Value);
            DrawRenameBox(shown, new Rect(2f + box, 2f, box, box));
            if (!IconButtonAt(roll, shown.Rolled ? "unshade" : "shade", T("Roll the window up or down"), shown.Rolled, closeBox)) return;
            shown.Rolled = !shown.Rolled;
        }

        /// <summary>What renaming a window's subject would begin with, or null if it cannot be renamed.</summary>
        private Action RenamingOf(GameWindow shown)
        {
            var tile = shown.Tile;
            if (shown.Kind == Window.Depot)
            {
                // A hangar goes by its airport's name.
                var kind = simulation.DepotKindAt(tile);
                if (!kind.HasValue || kind == DepotKind.Hangar || simulation.DepotOwner(tile) != localCompany) return null;
                return () =>
                {
                    renamingPlace = tile;
                    placeText = simulation.PlaceNameAt(tile);
                };
            }
            if (shown.Kind == Window.Vehicle)
            {
                var vehicle = SubjectVehicle();
                if (vehicle == null || vehicle.Owner != localCompany) return null;
                return () =>
                {
                    renaming = vehicle;
                    newName = vehicle.Name ?? "";
                };
            }
            if (shown.Kind != Window.Info) return null;
            if (shown.Subject == Subject.Town)
            {
                int town = shown.Id;
                if (localCompany != 0 || town < 0 || town >= simulation.Towns.Count) return null;
                return () =>
                {
                    renamingTown = town;
                    placeText = simulation.Towns[town].Name;
                    // The name field is at the foot of the window.
                    shown.Scroll.y = 10000f;
                };
            }
            var station = shown.Subject == Subject.Station ? simulation.StationAt(tile) : null;
            if (station == null || station.Owner != localCompany) return null;
            return () =>
            {
                renamingStation = tile;
                stationName = simulation.StationName(station);
            };
        }

        /// <summary>
        /// The pencil beside the close box of a depot or vehicle of one's own. A double click on
        /// the title renames too, there and on towns and stations.
        /// </summary>
        private void DrawRenameBox(GameWindow shown, Rect area)
        {
            if (shown.Rolled) return;
            current = shown;
            var rename = RenamingOf(shown);
            if (rename == null) return;
            var e = Event.current;
            // Between the boxes at the left and those at the right.
            var title = new Rect(area.xMax + 2f, 0f, shown.Area.width - area.xMax - 70f, CaptionHeight);
            if (e.type == EventType.MouseDown && e.button == 0 && e.clickCount == 2 && title.Contains(e.mousePosition))
            {
                rename();
                e.Use();
            }
            if (shown.Kind != Window.Depot && shown.Kind != Window.Vehicle) return;
            if (GUI.Button(area, new GUIContent("", T("Rename")), closeBox)) rename();
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(area.center.x - 5f, area.center.y - 5f, 9f, 9f), Pencil);
        }

        private static Tint PaintOf(Window kind)
        {
            switch (kind)
            {
                case Window.Build:
                case Window.Options: return Tint.Green;
                case Window.Towns:
                case Window.Authority:
                case Window.Industries:
                case Window.Subsidies:
                case Window.Chain:
                case Window.Map: return Tint.Brown;
                case Window.News: return Tint.White;
                case Window.Companies:
                case Window.League:
                case Window.Rating:
                case Window.Goals: return Tint.Cream;
                default: return Tint.Grey;
            }
        }

        private string TitleOf(GameWindow open)
        {
            if (open.Kind == Window.Finances || open.Kind == Window.Company || open.Kind == Window.Infrastructure)
            {
                string name = open.Id >= 0 && open.Id < simulation.Companies.Count ? simulation.Companies[open.Id].Name : "";
                return open.Kind == Window.Finances ? $"{name} {T("Finances")}" : open.Kind == Window.Company ? name : $"{T("Infrastructure of")} {name}";
            }
            if (open.Kind == Window.CargoHistory) return $"{T(HistoryTitle())}: {T("Cargo history")}";
            if (open.Kind == Window.Graphs) return T(GraphTitles[graph]);
            if (open.Kind == Window.Towns) return $"{T("Towns")} ({townsListed:N0} {T("of")} {simulation.Towns.Count:N0})";
            if (open.Kind == Window.Industries) return $"{T("Industries")} ({industriesListed:N0} {T("of")} {simulation.Cargo.Industries.Count:N0})";
            if (open.Kind == Window.Companies) return T("Your company");
            if (open.Kind == Window.League) return T("Company League Table");
            if (open.Kind == Window.Rating) return T("Detailed Performance Rating");
            if (open.Kind == Window.Info || open.Kind == Window.Depot) return T(InfoTitle());
            if (open.Kind == Window.Vehicle || open.Kind == Window.Details || open.Kind == Window.Refit)
            {
                var about = SubjectVehicle();
                if (about == null) return T("Vehicle");
                return open.Kind == Window.Vehicle ? Titled(about) : $"{Titled(about)} ({T(open.Kind.ToString())})";
            }
            if (open.Kind == Window.Vehicles) return $"{ListOwner(open)} - {open.Listed?.Count ?? 0} {T(ListName(open.ListKind))}";
            if (open.Kind == Window.Authority) return open.Id < simulation.Towns.Count ? $"{simulation.Towns[open.Id].Name}: {T("Local Authority")}" : T("Local Authority");
            if (open.Kind == Window.ExtraView) return $"{T("Viewport")} {open.Id}";
            if (open.Kind == Window.Replace) return $"{T("Replace")}: {T(ListName(open.ListKind))}";
            if (open.Kind == Window.Buy) return T(open.Shop != null && open.Shop.Depot.HasValue ? "New vehicles" : "Available vehicles");
            if (open.Kind == Window.Build) return T(BarName((Bar)open.Id));
            if (open.Kind == Window.Options) return OptionsTitle();
            if (open.Kind == Window.Orders)
            {
                var vehicle = OrderVehicle();
                return vehicle == null ? T("Orders") : $"{T("Orders")}: {T(vehicle.Kind.ToString())} {vehicle.Number}";
            }
            return T(TitleWords(open.Kind));
        }

        private static string TitleWords(Window kind) =>
            kind == Window.Chain ? "Industry chain" : kind == Window.SeeThrough ? "See-through options" : kind == Window.Signs ? "Sign list" : kind == Window.Keys ? "Shortcut keys" : kind == Window.Performance ? "Frame rate" : kind == Window.Editor ? "Scenario editor" : kind.ToString();

        private void DrawContents(GameWindow shown)
        {
            current = shown;
            bool was = GUI.changed;
            GUI.changed = false;
            // What it was when this event began, so that rolling it up does not change what is drawn halfway.
            bool rolled = shown.Rolled;
            if (Event.current.type == EventType.MouseDown)
            {
                shown.Touched = ++touches;
                // A right click shuts it, unless it is pinned.
                if (Event.current.button == 1 && !shown.Pinned)
                {
                    Shut(shown);
                    Event.current.Use();
                }
            }
            ForgetTooltip();
            if (!rolled && Resizes(shown.Kind)) HandleGrip(shown);
            DrawCaptionBoxes(shown);
            if (rolled) { }
            else if (shown.Kind == Window.Build) DrawBuildBar();
            else if (shown.Kind == Window.Vehicle) DrawVehicleView();
            else if (shown.Kind == Window.Depot) DrawDepotWindow();
            else if (shown.Kind == Window.Buy) DrawShop();
            else if (shown.Kind == Window.Vehicles) DrawVehicles();
            else if (shown.Kind == Window.ExtraView) DrawExtraView();
            else if (shown.Kind == Window.Map) DrawMap();
            // A train's parts scroll by themselves, between the figures and the servicing.
            else if (shown.Kind == Window.Details && SubjectVehicle() is Train) DrawDetails();
            else
            {
                shown.Scroll = GUILayout.BeginScrollView(shown.Scroll);
                switch (shown.Kind)
                {
                    case Window.Details: DrawDetails(); break;
                    case Window.Refit: DrawRefitWindow(); break;
                    case Window.Replace: DrawReplacements(); break;
                    case Window.Stations: DrawStations(); break;
                    case Window.Towns: DrawTowns(); break;
                    case Window.Authority: DrawAuthority(shown.Id); break;
                    case Window.Industries: DrawIndustries(); break;
                    case Window.Subsidies: DrawSubsidies(); break;
                    case Window.Graphs: DrawGraphs(); break;
                    case Window.News: DrawNews(); break;
                    case Window.Orders: DrawOrdersWindow(); break;
                    case Window.Info: DrawInfo(); break;
                    case Window.CargoHistory: DrawCargoHistory(); break;
                    case Window.Chain: DrawChain(); break;
                    case Window.Keys: DrawKeys(); break;
                    case Window.Performance: DrawPerformance(); break;
                    case Window.SeeThrough: DrawSeeOptions(); break;
                    case Window.Signs: DrawSignList(); break;
                    case Window.Finances: DrawFinances(); break;
                    case Window.Company: DrawCompanyView(); break;
                    case Window.Infrastructure: DrawInfrastructure(); break;
                    case Window.Companies: DrawYourCompany(); break;
                    case Window.League: DrawLeagueTable(); break;
                    case Window.Rating: DrawRating(); break;
                    case Window.Goals: DrawGoals(); break;
                    case Window.Music: DrawMusic(); break;
                    case Window.Editor: DrawEditor(); break;
                    case Window.Options: DrawToolOptions(); break;
                }
                GUILayout.EndScrollView();
            }
            if (!rolled && Resizes(shown.Kind) && Event.current.type == EventType.Repaint && HasIcons)
            {
                DrawIcon(new Rect(shown.Area.width - GripSize, shown.Area.height - GripSize, GripSize - 2f, GripSize - 2f), "resize");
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

        /// <summary>The name of the text box that was last seen to have the keyboard.</summary>
        private static string focusedBox;

        /// <summary>
        /// Whether Enter was pressed in the named text box, which then does what its button would.
        /// Asked before the box is drawn, as the box keeps the key to itself.
        /// </summary>
        private static bool EnterIn(string name)
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown || (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter)) return false;
            if (focusedBox != name || textControl == 0 || GUIUtility.keyboardControl != textControl) return false;
            e.Use();
            return true;
        }

        /// <summary>A text field that the shortcut keys and the camera leave alone while it has the keyboard.</summary>
        private static string TextBox(string name, string text, int length, params GUILayoutOption[] options)
        {
            GUI.SetNextControlName(name);
            var typed = GUILayout.TextField(text, length, options);
            // The name is only sure to be known right here, so the control is remembered.
            if (GUI.GetNameOfFocusedControl() == name) (textControl, focusedBox) = (GUIUtility.keyboardControl, name);
            return typed;
        }
    }
}
