using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// What building here would cost, and what a station here would reach, shown beside the mouse
    /// before anything is built.
    /// </summary>
    public partial class GameRunner
    {
        /// <summary>How long the mouse rests before the price is worked out.</summary>
        private const float PreviewRest = 0.15f;

        private string previewKey = "";
        private float previewSince;
        private bool previewDone;
        private bool priced;
        private Estimate estimate;
        /// <summary>The price being worked out on another thread, and what it is the price of.</summary>
        private Task<(Estimate, GroundFix, GameMap)> pricing;
        private string pricingKey;
        /// <summary>The levelling shown for a refused drag, and the drag it was worked out for.</summary>
        private GroundFix groundFix;
        private List<TileCoord> fixTiles, pricingTiles;
        private DragLock fixHeld, pricingHeld;
        /// <summary>The map of the last copy, for the next to be written over.</summary>
        private GameMap spareMap;
        private StationReach previewReach;
        /// <summary>The tiles that station would stand on.</summary>
        private (TileCoord, TileCoord)? previewSite;
        /// <summary>The station whose window asked for its reach to be shown.</summary>
        private TileCoord? shownReach;

        private bool Builds => !simulation.Editing && placing == null && tool != Tool.Look && tool != Tool.Query
            && tool != Tool.Orders && tool != Tool.Bus && tool != Tool.Truck && tool != Tool.Tram
            && tool != Tool.Sign && tool != Tool.Remove && !TakesAway(CtrlHeld);

        /// <summary>The command this tool would give for a click on a tile, or a drag to it.</summary>
        private Command CommandFor(TileCoord from, TileCoord to, List<TileCoord> tiles)
        {
            switch (tool)
            {
                case Tool.Road: return new BuildRoadLineCommand(new List<TileCoord>(RoadTiles(tiles)));
                case Tool.Stop: return new BuildStopCommand(to);
                case Tool.TruckStop: return new BuildTruckStopCommand(to);
                case Tool.RoadDepot: return new BuildRoadDepotCommand(to);
                case Tool.Depot: return new BuildRailDepotCommand(to, railType, depotDoor < 0 ? (Side?)null : (Side)depotDoor);
                case Tool.Signal: return new BuildSignalCommand(to, signalType);
                case Tool.Tramway: return new BuildRoadLineCommand(new List<TileCoord>(RoadTiles(tiles)), true);
                case Tool.TramDepot: return new BuildTramDepotCommand(to);
                case Tool.Canal: return new BuildCanalCommand(to);
                case Tool.Lock: return new BuildLockCommand(to);
                case Tool.Dock: return new BuildDockCommand(to);
                case Tool.ShipDepot: return new BuildShipDepotCommand(to);
                case Tool.Buoy: return new BuildBuoyCommand(to);
                case Tool.Airport: return new BuildAirportCommand(to, AirportType.All[airportType].Id);
                case Tool.Headquarters: return new BuildHeadquartersCommand(to);
                case Tool.RoadTunnel:
                    if (shaped) return drag.Count > 0 ? new BuildFreeRoadCommand(tiles, Climb) : null;
                    return new BuildTunnelCommand(to, true, railType);
                case Tool.RailTunnel:
                    if (shaped) return drag.Count > 0 ? new BuildFreeTrackCommand(tiles, Climb, railType) : null;
                    return new BuildTunnelCommand(to, false, railType);
                case Tool.Rail:
                    return new BuildRailRunCommand(RailPieces(tiles), railType);
                case Tool.Curve: return new BuildCurveByDragCommand(tiles, railType, curveFlip);
                case Tool.Station:
                    var (first, last, axis) = StationCorners(from, to);
                    return new BuildRailStationCommand(first, last, railType, underground, axis);
                case Tool.Convert: return new ConvertRailCommand(from, to, railType);
                case Tool.RoadBridge:
                    if (shaped) return new BuildFreeRoadCommand(tiles, Climb);
                    return new BuildBridgeCommand(from, to, true, bridgeKind, railType);
                case Tool.RailBridge:
                    if (shaped) return new BuildFreeTrackCommand(tiles, Climb, railType);
                    return new BuildBridgeCommand(from, to, false, bridgeKind, railType);
                case Tool.Level: return new LevelLandCommand(from, to, levelHeight);
                // Priced only while they are being dragged.
                case Tool.Raise:
                case Tool.Lower:
                case Tool.Demolish: return areaStart.HasValue ? AreaCommand(from, to) : null;
                case Tool.Waypoint: return drag.Count > 0 ? WaypointCommand(from, to) : null;
                case Tool.Trees: return new PlantTreesCommand(from, to);
                case Tool.BuyLand: return new BuyLandCommand(from, to);
                default: return null;
            }
        }

        /// <summary>The reach of the station this tool builds, over the ground it would cover.</summary>
        private StationReach ReachFor(TileCoord from, TileCoord to)
        {
            var settings = simulation.Settings;
            switch (tool)
            {
                case Tool.Stop:
                case Tool.TruckStop: return simulation.ReachOf(to, to, settings.stopCatchmentTiles);
                case Tool.Station:
                    var (first, last, _) = StationCorners(from, to);
                    return simulation.ReachOf(first, last, settings.stationCatchmentTiles);
                case Tool.Dock: return simulation.ReachOf(to, to, settings.dockCatchmentTiles);
                case Tool.Airport:
                    var type = AirportType.All[airportType];
                    return simulation.ReachOf(to, to.Offset(type.Width - 1, type.Depth - 1), type.Catchment);
                default: return null;
            }
        }

        /// <summary>The corners of the ground the station this tool builds would take.</summary>
        private (TileCoord, TileCoord)? SiteFor(TileCoord from, TileCoord to)
        {
            switch (tool)
            {
                case Tool.Stop:
                case Tool.TruckStop:
                case Tool.Dock: return (to, to);
                case Tool.Station:
                    var (first, last, _) = StationCorners(from, to);
                    return (new TileCoord(Mathf.Min(first.X, last.X), Mathf.Min(first.Y, last.Y)),
                        new TileCoord(Mathf.Max(first.X, last.X), Mathf.Max(first.Y, last.Y)));
                case Tool.Airport:
                    var type = AirportType.All[airportType];
                    return (to, to.Offset(type.Width - 1, type.Depth - 1));
                default: return null;
            }
        }

        private void DrawPreview()
        {
            if (Event.current.type != EventType.Repaint) return;
            var mouse = Event.current.mousePosition;
            // What is dragged out has no price until the drag begins.
            bool routed = ByPoints && points.Count > 1 && movingPoint < 0;
            bool waiting = ByPoints ? !routed : drag.Count == 0 && (tool == Tool.Rail || tool == Tool.Curve || tool == Tool.RoadBridge
                || tool == Tool.RailBridge || IsTunnelTool(tool) && shaped || tool == Tool.Convert) || tool == Tool.Level && !areaStart.HasValue;
            // Over a bridge, the price of replacing it with the kind chosen is asked at once.
            var bridge = drag.Count == 0 && !OverUi(mouse) ? BridgeUnder(mouse) : null;
            if (bridge != null) waiting = false;
            bool onMap = TileUnder(mouse, out var hovered);
            if (bridge != null) (hovered, onMap) = (bridge.A, true);
            if (!Builds || waiting || OverUi(mouse) || !onMap)
            {
                previewKey = "";
                previewReach = null;
                ForgetGroundFix();
                ShowReach();
                return;
            }

            var tiles = routed ? Route() : drag.Count > 0 ? drag : new List<TileCoord> { hovered };
            bool laid = routed || drag.Count > 0;
            var from = laid ? tiles[0] : areaStart ?? hovered;
            var to = laid ? tiles[tiles.Count - 1] : bridge != null ? bridge.B : hovered;
            string key = $"{tool} {from} {to} {tiles.Count} {railType} {signalType} {bridgeKind} {airportType} {shaped} {Climb} {underground} {RailHeld(tiles)} {(tool == Tool.Rail && laid && !routed ? RailPieces(tiles)[0].Piece : TrackPieces.None)} {roadLock} {stationByDrag} {stationWestEast} {stationTracks} {stationLength} {depotDoor}";
            if (routed) key += " " + string.Join(";", Route());
            // The way a curve or a free line goes depends on the whole drag, not only its ends.
            else if (tool == Tool.Curve || tool == Tool.Rail && curvedRail) key += $" {curvedRail} {curveFlip} {string.Join(";", tiles)}";
            if (key != previewKey)
            {
                previewKey = key;
                previewSince = Time.unscaledTime;
                previewDone = false;
                priced = false;
                ForgetGroundFix();
                previewReach = ReachFor(from, to);
                previewSite = SiteFor(from, to);
            }
            ShowReach();
            // The coverage area has its own switch, and is shown with or without prices.
            if (!playerOptions.buildEstimates)
            {
                ForgetGroundFix();
                priced = false;
                return;
            }
            TakePrice();
            // One price at a time: a newer one waits for the last to be done.
            if (!previewDone && pricing == null && Time.unscaledTime - previewSince >= PreviewRest)
            {
                previewDone = true;
                var command = !routed ? CommandFor(from, to, new List<TileCoord>(tiles))
                    : tool == Tool.Rail ? new BuildRailLineCommand(new List<TileCoord>(tiles), railType)
                    : (Command)new BuildRoadLineCommand(new List<TileCoord>(tiles), tool == Tool.Tramway);
                if (command == null) return;
                // Only the snapshot reads the game. Building the copy and trying it are done aside,
                // so that a large map does not freeze the game.
                var snapshot = simulation.Snapshot(spareMap);
                spareMap = null;
                int company = localCompany;
                pricingKey = key;
                bool level = playerOptions.levelForTrack && (tool == Tool.Rail || tool == Tool.Road) && laid;
                pricingTiles = new List<TileCoord>(tiles);
                pricingHeld = routed ? DragLock.None : RailHeld(tiles);
                pricing = Task.Run(() =>
                {
                    var copy = snapshot();
                    if (!level) return (Estimate.Try(copy, command, company), null, copy.Map);
                    var found = Estimate.Try(copy.Copy(), command, company);
                    var fix = found.At.HasValue || command is BuildRoadLineCommand ? GroundFix.Find(copy, command, company) : null;
                    return (found, fix, copy.Map);
                });
            }
            if (!priced) return;
            ShowBlocked();
            float below = Mathf.Max(mouse.y + 18f, measureBottom + 2f);

            if (groundFix != null && groundFix.Ok)
            {
                var levelled = $"{T("Will level tiles")}: {groundFix.Levels.Count}\n{T("Cost")}: {Money(groundFix.Cost)}";
                if (groundFix.Cost > MyCompany.Money) levelled += $" ({T("not enough money")})";
                var fixStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, wordWrap = true };
                float tall = fixStyle.CalcHeight(new GUIContent(levelled), 260f);
                GUI.Box(new Rect(Mathf.Min(mouse.x + 18f, ScreenW - 260f), Mathf.Min(below, ScreenH - tall), 260f, tall), levelled, fixStyle);
                return;
            }

            var text = estimate.Ok ? $"{T("Cost")}: {Money(estimate.Cost)}" : Units.Sums(estimate.Error, currency);
            if (estimate.Ok && estimate.Cost > MyCompany.Money) text += $" ({T("not enough money")})";
            if (previewReach != null)
            {
                if (previewReach.Accepts.Count > 0) text += $"\n{T("Accepts")}: {Names(previewReach.Accepts)}";
                if (previewReach.Supplies.Count > 0) text += $"\n{T("Supplies")}: {Names(previewReach.Supplies)}";
            }
            var style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, wordWrap = true };
            const float width = 260f;
            float height = style.CalcHeight(new GUIContent(text), width);
            GUI.Box(new Rect(Mathf.Min(mouse.x + 18f, ScreenW - width), Mathf.Min(below, ScreenH - height), width, height), text, style);
        }

        private void ForgetGroundFix()
        {
            groundFix = null;
            if (world != null) world.HideGroundMarks();
        }

        /// <summary>Marks the ground that would be levelled, or else the tile in the way.</summary>
        private void ShowBlocked()
        {
            if (groundFix != null && groundFix.Ok) world.ShowGroundMarks(groundFix.Levels.ConvertAll(l => l.tile), false);
            else if (!estimate.Ok && estimate.At is TileCoord at) world.ShowGroundMarks(new List<TileCoord> { at }, true);
            else world.HideGroundMarks();
        }

        /// <summary>
        /// Levels the ground ahead of a drag of track, if that was shown for this very drag.
        /// False if it could not be afforded, and nothing was done.
        /// </summary>
        private bool LevelFirst(List<TileCoord> tiles, DragLock held)
        {
            var fix = groundFix;
            ForgetGroundFix();
            if (fix == null || !fix.Ok || held != fixHeld || tiles.Count != fixTiles.Count) return true;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (!tiles[i].Equals(fixTiles[i])) return true;
            }
            if (fix.Cost > MyCompany.Money)
            {
                message = T("not enough money");
                return false;
            }
            foreach (var (tile, height) in fix.Levels)
            {
                Do(new LevelLandCommand(tile, tile, height), result =>
                {
                    if (result.Ok) world.Refresh();
                    world.DrawAround(tile);
                });
            }
            return true;
        }

        /// <summary>Picks up a price that has been worked out, if the mouse still asks for it.</summary>
        private void TakePrice()
        {
            if (pricing == null || !pricing.IsCompleted) return;
            if (pricing.IsFaulted) Debug.LogException(pricing.Exception);
            else
            {
                var (found, fix, map) = pricing.Result;
                spareMap = map;
                if (pricingKey == previewKey)
                {
                    groundFix = fix;
                    fixTiles = pricingTiles;
                    fixHeld = pricingHeld;
                    estimate = found;
                    priced = true;
                }
            }
            pricing = null;
        }

        /// <summary>Outlines what the station being placed would reach, or else the one asked about.</summary>
        private void ShowReach()
        {
            if (previewReach != null && playerOptions.coverageHighlight) world.ShowReach(previewReach.Low, previewReach.High, previewSite);
            else if (shownReach.HasValue && AskedAbout(shownReach.Value) && ReachOfStation(shownReach.Value, out var low, out var high, out var site)) world.ShowReach(low, high, site);
            else if (shownZone >= 0 && shownZone < simulation.Towns.Count && windows.Exists(w => !w.Closed && (w.Kind == Window.Towns || w.Subject == Subject.Town)))
            {
                ZoneOf(simulation.Towns[shownZone], out var from, out var to);
                world.ShowReach(from, to);
            }
            else world.HideReach();
        }

        /// <summary>Whether the station's window is still open.</summary>
        private bool AskedAbout(TileCoord tile) => windows.Exists(w => !w.Closed && w.Kind == Window.Info && w.Tile.Equals(tile));

        private bool ReachOfStation(TileCoord tile, out TileCoord low, out TileCoord high, out (TileCoord, TileCoord) site)
        {
            var station = simulation.StationAt(tile);
            var cargo = station is RailStation rail ? rail.Cargo : (station as HubStation)?.Cargo ?? simulation.TruckStopAt(tile)?.Cargo;
            if (cargo != null)
            {
                site = (cargo.Low, cargo.High);
                low = cargo.Low.Offset(-cargo.Reach, -cargo.Reach);
                high = cargo.High.Offset(cargo.Reach, cargo.Reach);
                return true;
            }
            int reach = simulation.Settings.stopCatchmentTiles;
            site = (tile, tile);
            low = tile.Offset(-reach, -reach);
            high = tile.Offset(reach, reach);
            return station != null;
        }

        private void DrawReachButton(TileCoord tile)
        {
            bool shown = shownReach.HasValue && shownReach.Value.Equals(tile);
            if (Small(shown ? "Hide reach" : "Show reach")) shownReach = shown ? (TileCoord?)null : tile;
        }
    }
}
