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

        /// <summary>The toolbar that is open.</summary>
        private Bar bar;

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
                    return new[] { Tool.Rail, Tool.Curve, Tool.Remove, Tool.Depot, Tool.Waypoint, Tool.Station, Tool.Signal,
                        Tool.RailBridge, Tool.RailTunnel, Tool.Convert, gap, Tool.JoinStations };
                case Bar.Road:
                    return new[] { Tool.Road, Tool.Remove, Tool.RoadDepot, Tool.Stop, Tool.TruckStop, Tool.Waypoint,
                        Tool.RoadBridge, Tool.RoadTunnel, Tool.OneWay, gap, Tool.Bus, Tool.Truck, Tool.Orders, Tool.JoinStations };
                case Bar.Tram:
                    return new[] { Tool.Tramway, Tool.Remove, Tool.TramDepot, Tool.Stop, gap, Tool.Tram, Tool.Orders };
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
            bar = bar == which ? Bar.None : which;
            if (tool != Tool.Look && Array.IndexOf(ToolsOn(bar), tool) < 0) PickTool(Tool.Look);
        }

        /// <summary>A tool picked with its key brings its toolbar with it.</summary>
        private void OpenBarOf(Tool picked)
        {
            if (picked == Tool.Look || picked == Tool.Query || Array.IndexOf(ToolsOn(bar), picked) >= 0) return;
            if (simulation.Editing)
            {
                bar = Bar.Editor;
                return;
            }
            foreach (var (which, _) in BuildBarButtons)
            {
                if (Array.IndexOf(ToolsOn(which), picked) < 0) continue;
                bar = which;
                return;
            }
        }

        private bool HasToolOptions => signTile.HasValue || HasBuildOptions || ShowsTransportPanel || tool == Tool.RoadBridge
            || tool == Tool.Headquarters || tool == Tool.Orders || tool == Tool.Bus || tool == Tool.Truck
            || tool == Tool.Tram || tool == Tool.Industry || tool == Tool.RoadTunnel;

        private Vector2 OptionsSize()
        {
            if (signTile.HasValue) return new Vector2(320f, 130f);
            switch (tool)
            {
                case Tool.Orders: return new Vector2(360f, 540f);
                case Tool.Airport:
                case Tool.Headquarters: return new Vector2(340f, 320f);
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
            var building = Find(Window.Build);
            if (bar == Bar.None && building != null) building.Closed = true;
            else if (bar != Bar.None)
            {
                if (building == null)
                {
                    Open(Window.Build);
                    building = Find(Window.Build);
                }
                // Its width goes with its tools, and it keeps to where it was dragged.
                var tools = ToolsOn(bar);
                float width = 8f;
                foreach (var kind in tools) width += kind == Tool.Look ? ToolGap : ToolButton;
                width = Mathf.Max(width, 190f);
                var area = building.Area;
                if (area.width != width) building.Area = new Rect(area.xMax - width, area.y, width, CaptionHeight + ToolButton + 7f);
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

        private void DrawBuildBar()
        {
            float x = 4f;
            foreach (var kind in ToolsOn(bar))
            {
                if (kind == Tool.Look)
                {
                    x += ToolGap;
                    continue;
                }
                var area = new Rect(x, CaptionHeight + 3f, ToolButton, ToolButton);
                if (IconButtonAt(area, SpriteList.ToolIcons[(int)kind], T(ToolNames[(int)kind]), kind == tool, barButtons[(int)Tint.Green]))
                {
                    // A second press puts the tool down, as in OpenTTD.
                    placing = null;
                    PickTool(kind == tool ? Tool.Look : kind);
                    GUI.changed = true;
                }
                x += ToolButton;
            }
        }

        private void DrawToolOptions()
        {
            if (signTile.HasValue)
            {
                DrawSignEditor();
                return;
            }
            if (HasBuildOptions) DrawBuildOptions();
            switch (tool)
            {
                case Tool.RoadBridge:
                case Tool.RailBridge:
                    DrawShapedChoice();
                    if (!shaped) DrawBridgeKinds();
                    break;
                case Tool.RoadTunnel:
                case Tool.RailTunnel: DrawShapedChoice(); break;
                case Tool.Headquarters: DrawCompany(); break;
                case Tool.Orders: DrawOrdersPanel(); break;
                case Tool.Airport: DrawAirportChoice(); break;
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
