using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The construction toolbars: a small window of tools for each way of getting about and one
    /// for the land, with another under it for whatever the chosen tool needs to be told.
    /// </summary>
    public partial class GameRunner
    {
        private enum Bar { None, Rail, Road, Tram, Water, Air, Land, Editor }

        /// <summary>The toolbar that the tool in hand, and the shortcut keys, belong to.</summary>
        private Bar bar;

        /// <summary>The toolbars that are open; as in OpenTTD there can be several, one under another.</summary>
        private readonly List<Bar> openBars = new List<Bar>();

        private void ShowOnlyBar(Bar which)
        {
            openBars.Clear();
            if (which != Bar.None) openBars.Add(which);
            bar = which;
        }

        private void CloseBar(Bar which)
        {
            openBars.Remove(which);
            if (bar == which) bar = openBars.Count > 0 ? openBars[openBars.Count - 1] : Bar.None;
            // A tool goes with its toolbar, unless another open one has it too.
            if (tool == Tool.Look || tool == Tool.Query) return;
            foreach (var other in openBars)
            {
                if (Array.IndexOf(ToolsOn(other), tool) < 0) continue;
                bar = other;
                return;
            }
            if (Array.IndexOf(ToolsOn(which), tool) >= 0) PickTool(Tool.Look);
        }

        private static readonly (Bar bar, string icon)[] BuildBarButtons =
        {
            (Bar.Rail, "build_rail"), (Bar.Road, "build_road"), (Bar.Tram, "build_tram"),
            (Bar.Water, "build_water"), (Bar.Air, "build_air"), (Bar.Land, "landscaping"),
        };

        private static string BarName(Bar which)
        {
            switch (which)
            {
                case Bar.Rail: return "Rail construction";
                case Bar.Road: return "Road construction";
                case Bar.Tram: return "Tramway construction";
                case Bar.Water: return "Waterways construction";
                case Bar.Air: return "Airports";
                case Bar.Land: return "Landscaping";
                default: return "Editing tools";
            }
        }

        /// <summary>The tools on a toolbar, in OpenTTD's order; <see cref="Tool.Look"/> marks a gap.</summary>
        private static Tool[] ToolsOn(Bar which)
        {
            const Tool gap = Tool.Look;
            switch (which)
            {
                case Bar.Rail:
                    return new[] { Tool.Rail, Tool.Curve, gap, Tool.Demolish, Tool.Depot, Tool.Waypoint, Tool.Station, Tool.Signal,
                        Tool.RailBridge, Tool.RailTunnel, Tool.Remove, Tool.Convert, gap, Tool.JoinStations };
                case Bar.Road:
                    return new[] { Tool.Road, gap, Tool.Demolish, Tool.RoadDepot, Tool.Waypoint, Tool.Stop, Tool.TruckStop, Tool.OneWay,
                        Tool.RoadBridge, Tool.RoadTunnel, Tool.Remove, gap, Tool.Bus, Tool.Truck, Tool.Orders, Tool.JoinStations };
                case Bar.Tram:
                    return new[] { Tool.Tramway, gap, Tool.Demolish, Tool.TramDepot, Tool.Stop, Tool.Remove, gap, Tool.Tram, Tool.Orders };
                case Bar.Water:
                    return new[] { Tool.Canal, Tool.Lock, Tool.Remove, Tool.ShipDepot, Tool.Dock, Tool.Buoy, Tool.Aqueduct, gap, Tool.JoinStations };
                case Bar.Air:
                    return new[] { Tool.Airport, Tool.Remove, gap, Tool.JoinStations };
                case Bar.Land:
                    return new[] { Tool.Lower, Tool.Raise, Tool.Level, Tool.Demolish, Tool.BuyLand, Tool.Trees, Tool.Sign, Tool.Headquarters };
                case Bar.Editor:
                    return new[] { Tool.Lower, Tool.Raise, Tool.Water, Tool.Trees, Tool.Road, Tool.RoadBridge, Tool.RoadTunnel,
                        Tool.House, Tool.Industry, Tool.Remove };
                default: return new Tool[0];
            }
        }

        private void ToggleBar(Bar which)
        {
            if (openBars.Contains(which)) CloseBar(which);
            else
            {
                openBars.Add(which);
                bar = which;
                if (tool != Tool.Look && Array.IndexOf(ToolsOn(bar), tool) < 0) PickTool(Tool.Look);
            }
        }

        /// <summary>A tool picked with its key brings its toolbar with it.</summary>
        private void OpenBarOf(Tool picked)
        {
            if (picked == Tool.Look || picked == Tool.Query || Array.IndexOf(ToolsOn(bar), picked) >= 0) return;
            foreach (var open in openBars)
            {
                if (Array.IndexOf(ToolsOn(open), picked) < 0) continue;
                bar = open;
                return;
            }
            var wanted = Bar.None;
            if (simulation.Editing) wanted = Bar.Editor;
            // Demolish is on several toolbars, but belongs to the land's.
            else if (picked == Tool.Demolish) wanted = Bar.Land;
            else
            {
                foreach (var (which, _) in BuildBarButtons)
                {
                    if (Array.IndexOf(ToolsOn(which), picked) < 0) continue;
                    wanted = which;
                    break;
                }
            }
            if (wanted == Bar.None) return;
            if (!openBars.Contains(wanted)) openBars.Add(wanted);
            bar = wanted;
        }

        private bool HasToolOptions => signTile.HasValue || HasBuildOptions || tool == Tool.Depot || tool == Tool.Station
            || tool == Tool.Stop || tool == Tool.TruckStop || tool == Tool.Dock || ShowsTransportPanel || tool == Tool.RoadBridge
            || tool == Tool.Headquarters || tool == Tool.Orders || tool == Tool.Bus || tool == Tool.Truck
            || tool == Tool.Tram || tool == Tool.Industry || tool == Tool.RoadTunnel || ByPoints;

        private Vector2 OptionsSize()
        {
            if (signTile.HasValue) return new Vector2(320f, 130f);
            if (ByPoints) return new Vector2(340f, HasBuildOptions ? 220f : 110f);
            switch (tool)
            {
                case Tool.Orders: return new Vector2(360f, 540f);
                case Tool.Airport: return new Vector2(340f, 470f);
                case Tool.Headquarters: return new Vector2(340f, 320f);
                case Tool.Station: return new Vector2(340f, MoreThanOneRail ? 430f : 360f);
                case Tool.Depot: return new Vector2(340f, MoreThanOneRail ? 170f : 110f);
                case Tool.Stop:
                case Tool.TruckStop:
                case Tool.Dock: return new Vector2(300f, 190f);
                case Tool.RoadBridge: return new Vector2(380f, shaped ? 190f : 460f);
                case Tool.RailBridge: return new Vector2(380f, shaped ? 190f : 510f);
                case Tool.RoadTunnel:
                case Tool.RailTunnel: return new Vector2(380f, shaped ? 190f : 130f);
                case Tool.Bus:
                case Tool.Truck: return new Vector2(360f, 240f);
                case Tool.Industry: return new Vector2(320f, 260f);
                case Tool.Tram: return new Vector2(300f, 80f);
                case Tool.Signal: return new Vector2(320f, 160f);
                default: return new Vector2(340f, 100f);
            }
        }

        /// <summary>Whether the rail bridge and tunnel tools lay track piece by piece along a drag.</summary>
        private bool shaped;
        private int bridgeClimb = 1, tunnelClimb;

        /// <summary>How many levels a shaped drag climbs, or falls if below zero.</summary>
        private int Climb => IsTunnelTool(tool) ? tunnelClimb : bridgeClimb;

        private static bool IsTunnelTool(Tool used) => used == Tool.RailTunnel || used == Tool.RoadTunnel;
        private static bool IsRoadSpanTool(Tool used) => used == Tool.RoadBridge || used == Tool.RoadTunnel;
        private static bool IsSpanTool(Tool used) => used == Tool.RoadBridge || used == Tool.RailBridge || IsTunnelTool(used);

        private void DrawShapedChoice()
        {
            shaped = GUILayout.Toggle(shaped, T("Drag any shape: bend, climb and branch"));
            if (!shaped) return;
            GUILayout.BeginHorizontal();
            GUILayout.Label(T(Climb > 0 ? "Climbs" : Climb < 0 ? "Goes down" : "Stays level") + (Climb == 0 ? "" : ": " + Mathf.Abs(Climb)));
            int change = 0;
            if (GUILayout.Button("-", GUILayout.Width(40f))) change = -1;
            if (GUILayout.Button("+", GUILayout.Width(40f))) change = 1;
            GUILayout.EndHorizontal();
            if (IsTunnelTool(tool)) tunnelClimb = Mathf.Clamp(tunnelClimb + change, -MostClimb, MostClimb);
            else bridgeClimb = Mathf.Clamp(bridgeClimb + change, -MostClimb, MostClimb);
            GUILayout.Label(T(IsRoadSpanTool(tool) ? "Drag from where the road starts. Ctrl+click lifts a piece." : "Drag from where the track starts. Ctrl+click lifts a piece."));
        }

        private const int MostClimb = 4;

        private string OptionsTitle() => T(signTile.HasValue ? "Sign" : ToolNames[(int)tool]);

        /// <summary>
        /// Opens and shuts the two windows that follow the toolbar and the tool. Only between
        /// events, so that every control keeps its place.
        /// </summary>
        private void SyncToolWindows()
        {
            if (Event.current.type != EventType.Layout) return;
            foreach (var open in windows)
            {
                if (open.Kind == Window.Build && !openBars.Contains((Bar)open.Id)) open.Closed = true;
            }
            foreach (var which in openBars)
            {
                var building = Find(Window.Build, id: (int)which);
                if (building == null)
                {
                    Open(Window.Build, id: (int)which);
                    building = Find(Window.Build, id: (int)which);
                }
                // Its width goes with its tools, and it keeps to where it was dragged.
                float width = 8f;
                foreach (var item in ItemsOn(which)) width += item.Kind == Tool.Look ? ToolGap : ToolButton;
                width = Mathf.Max(width, 190f);
                var area = building.Area;
                if (area.width != width) building.Area = new Rect(area.xMax - width, area.y, width, BuildBarHeight);
            }

            var options = Find(Window.Options);
            if (!HasToolOptions)
            {
                if (options != null) options.Closed = true;
                return;
            }
            var size = OptionsSize();
            if (options == null)
            {
                Open(Window.Options);
                options = Find(Window.Options);
            }
            var at = options.Area;
            options.Area = new Rect(at.xMax - size.x, at.y, size.x, Mathf.Min(size.y, ScreenH - at.y - StatusHeight));
        }

        private struct BarItem
        {
            public Tool Kind;
            public DragLock Held;
            /// <summary>The button that builds through points.</summary>
            public bool Points;
            /// <summary>The autorail that follows the way the mouse is dragged.</summary>
            public bool Curved;
            public string Icon, Name;
        }

        private static BarItem ItemFor(Tool kind, DragLock held = DragLock.None, string icon = null, string name = null) =>
            new BarItem { Kind = kind, Held = held, Icon = icon ?? SpriteList.ToolIcons[(int)kind], Name = name ?? ToolNames[(int)kind] };

        /// <summary>
        /// The buttons of a toolbar: its tools, with a button for each direction of track and road
        /// before the one that follows the mouse, as in OpenTTD.
        /// </summary>
        private List<BarItem> ItemsOn(Bar which)
        {
            var items = new List<BarItem>();
            foreach (var kind in ToolsOn(which))
            {
                if (kind == Tool.Rail && which == Bar.Rail)
                {
                    // In the usual view west to east runs up and to the right, so it takes that picture.
                    items.Add(ItemFor(kind, DragLock.Rising, "rail_ns", "Rail track"));
                    items.Add(ItemFor(kind, DragLock.WestEast, "rail_ne", "Rail track"));
                    items.Add(ItemFor(kind, DragLock.Falling, "rail_ew", "Rail track"));
                    items.Add(ItemFor(kind, DragLock.SouthNorth, "rail_nw", "Rail track"));
                    items.Add(ItemFor(kind, name: "Autorail"));
                    var curved = ItemFor(kind, name: "Curved autorail");
                    curved.Curved = true;
                    items.Add(curved);
                    items.Add(new BarItem { Kind = kind, Name = "Rail through points", Points = true });
                }
                else if ((kind == Tool.Road && which == Bar.Road) || kind == Tool.Tramway)
                {
                    bool road = kind == Tool.Road;
                    items.Add(ItemFor(kind, DragLock.WestEast, "road_x", road ? "Road section" : "Tramway section"));
                    items.Add(ItemFor(kind, DragLock.SouthNorth, "road_y", road ? "Road section" : "Tramway section"));
                    items.Add(ItemFor(kind, name: road ? "Autoroad" : "Autotram"));
                    items.Add(new BarItem { Kind = kind, Name = road ? "Road through points" : "Tramway through points", Points = true });
                }
                else items.Add(ItemFor(kind));
            }
            return items;
        }

        private const float BuildBarHeight = CaptionHeight + ToolButton + 7f;

        private void DrawBuildBar()
        {
            var shown = (Bar)current.Id;
            float x = 4f;
            foreach (var item in ItemsOn(shown))
            {
                var kind = item.Kind;
                if (kind == Tool.Look)
                {
                    x += ToolGap;
                    continue;
                }
                var area = new Rect(x, CaptionHeight + 3f, ToolButton, ToolButton);
                bool track = kind == Tool.Rail || kind == Tool.Road || kind == Tool.Tramway;
                // Several toolbars share some tools; the button is down on the one that was used.
                bool down = shown == bar && kind == tool && (!track || item.Held == (kind == Tool.Rail ? railLock : roadLock) && item.Points == byPoints
                    && item.Curved == (kind == Tool.Rail && curvedRail));
                if (kind == Tool.Remove) down |= Removing;
                var detail = item.Points ? "Set points, move or remove them, then build the line through them."
                    : item.Curved ? "Drag any way you like, and the track follows the mouse round bends." : TipDetail(kind, item.Held);
                bool pressed = IconButtonAt(area, item.Icon, item.Points ? " " : T(item.Name), down, barButtons[(int)Tint.Green],
                    T(item.Curved ? item.Name : TipTitle(kind, item.Held, item.Name)), detail == null ? null : T(detail));
                if (item.Points) DrawPointsIcon(area);
                if (item.Curved) DrawCurvedIcon(area);
                if (pressed)
                {
                    placing = null;
                    bar = shown;
                    // With a building tool in hand, Remove turns it to taking away, as in OpenTTD.
                    if (kind == Tool.Remove && CanRemoveWith(tool)) removeOn = !removeOn;
                    else
                    {
                        // A second press puts the tool down, as in OpenTTD.
                        PickTool(down ? Tool.Look : kind);
                        if (!down && kind == Tool.Rail) railLock = item.Held;
                        else if (!down && track) roadLock = item.Held;
                        byPoints = false;
                        curvedRail = !down && item.Curved;
                        if (!down && item.Points) StartPoints(kind);
                    }
                    GUI.changed = true;
                }
                x += ToolButton;
            }
        }

        /// <summary>A bend in the corner of the autorail picture, to tell the two apart.</summary>
        private static void DrawCurvedIcon(Rect area)
        {
            if (Event.current.type != EventType.Repaint) return;
            var was = GUI.color;
            GUI.color = new Color(0.1f, 0.1f, 0.1f);
            const int dots = 24;
            float wide = area.width * 0.42f, dot = Mathf.Max(2f, area.width * 0.08f);
            for (int i = 0; i <= dots; i++)
            {
                float turn = i / (float)dots * Mathf.PI / 2f;
                var at = new Vector2(area.xMax - 3f - wide + wide * Mathf.Sin(turn), area.y + 3f + wide - wide * Mathf.Cos(turn));
                GUI.DrawTexture(new Rect(at.x - dot / 2f, at.y - dot / 2f, dot, dot), Texture2D.whiteTexture);
            }
            GUI.color = was;
        }

        /// <summary>Three points and the line through them, drawn as there is no sprite for it.</summary>
        private static void DrawPointsIcon(Rect area)
        {
            if (Event.current.type != EventType.Repaint) return;
            var was = GUI.color;
            GUI.color = new Color(0.1f, 0.1f, 0.1f);
            Vector2 a = new Vector2(area.x + area.width * 0.22f, area.y + area.height * 0.72f);
            Vector2 b = new Vector2(area.x + area.width * 0.45f, area.y + area.height * 0.32f);
            Vector2 c = new Vector2(area.x + area.width * 0.78f, area.y + area.height * 0.5f);
            foreach (var (from, to) in new[] { (a, b), (b, c) })
            {
                for (int i = 0; i <= 16; i++)
                {
                    var p = Vector2.Lerp(from, to, i / 16f);
                    GUI.DrawTexture(new Rect(p.x - 1f, p.y - 1f, 2f, 2f), Texture2D.whiteTexture);
                }
            }
            GUI.color = Color.white;
            foreach (var p in new[] { a, b, c }) GUI.DrawTexture(new Rect(p.x - 3f, p.y - 3f, 6f, 6f), Texture2D.whiteTexture);
            GUI.color = was;
        }

        private void DrawToolOptions()
        {
            if (signTile.HasValue)
            {
                DrawSignEditor();
                return;
            }
            if (HasBuildOptions) DrawBuildOptions();
            if (ByPoints) DrawPointsChoice();
            switch (tool)
            {
                case Tool.Station:
                    DrawStationChoice();
                    DrawCoverageChoice();
                    break;
                case Tool.Depot: DrawDepotChoice(); break;
                case Tool.Stop:
                case Tool.TruckStop:
                case Tool.Dock: DrawCoverageChoice(); break;
                case Tool.RoadBridge:
                case Tool.RailBridge:
                    DrawShapedChoice();
                    if (!shaped) DrawBridgeKinds();
                    break;
                case Tool.RoadTunnel:
                case Tool.RailTunnel: DrawShapedChoice(); break;
                case Tool.Headquarters: DrawCompany(); break;
                case Tool.Orders: DrawOrdersPanel(); break;
                case Tool.Airport:
                    DrawAirportChoice();
                    DrawCoverageChoice();
                    break;
                case Tool.Bus: DrawBusChoice(); break;
                case Tool.Truck:
                    fullLoad = GUILayout.Toggle(fullLoad, T("New trucks wait for a full load"));
                    GUILayout.Label(T(truckFrom == null ? "Click the truck stop to load at." : "Now click where to deliver."));
                    DrawCargoChoice();
                    break;
                case Tool.Tram:
                    if (GUILayout.Button(T("Sell newest tram (via depot)"))) Do(new SellTramCommand(), r => message = r.Error ?? "Tram heading to a depot to be sold.");
                    break;
                case Tool.Industry: DrawIndustryChoice(); break;
            }
        }
    }
}
