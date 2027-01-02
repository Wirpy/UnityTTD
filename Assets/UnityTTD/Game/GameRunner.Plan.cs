using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// What a drag or click would build, shown on the ground before it is built, and the choices
    /// that shape it: the direction of track and road, the size of a station, the way a depot faces.
    /// </summary>
    public partial class GameRunner
    {
        /// <summary>The direction the rail tool is held to; None is autorail.</summary>
        private DragLock railLock;
        /// <summary>The curved autorail button is down: track follows the way the mouse is dragged.</summary>
        private bool curvedRail;
        /// <summary>The curve being dragged bends the other way round, after a right click.</summary>
        private bool curveFlip;
        /// <summary>The direction the road and tramway tools are held to; None is autoroad.</summary>
        private DragLock roadLock;
        /// <summary>The toolbar's Remove button is down, so the chosen tool takes away instead.</summary>
        private bool removeOn;
        /// <summary>Where in its first tile the drag began, 0 to 1 from the south-west corner.</summary>

        private bool stationByDrag = true;
        private bool stationWestEast = true;
        private int stationTracks = 1, stationLength = 4;
        private const int MostTracks = 7;
        /// <summary>The side a new rail depot opens to, as a Side; -1 to let it find the track.</summary>
        private int depotDoor = -1;

        private readonly List<(Vector2, Vector2)> planLines = new List<(Vector2, Vector2)>();
        private bool planRefused;

        /// <summary>Whether the Remove button works with this tool, as well as being one of its own.</summary>
        private static bool CanRemoveWith(Tool used) => used == Tool.Rail || used == Tool.Curve || used == Tool.Depot || used == Tool.Waypoint
            || used == Tool.Station || used == Tool.Signal || used == Tool.Road || used == Tool.Tramway || used == Tool.RoadDepot
            || used == Tool.Stop || used == Tool.TruckStop || used == Tool.TramDepot;

        private bool Removing => removeOn && CanRemoveWith(tool);

        private Vector2 Fraction(TileCoord tile) => new Vector2(lastHit.x - tile.X, lastHit.z - tile.Y);

        /// <summary>
        /// The direction a drag of rail is held to: that of its button, or with autorail the
        /// straight or diagonal way towards the mouse. None for a click with autorail.
        /// </summary>
        private DragLock RailHeld(List<TileCoord> tiles) => railLock != DragLock.None || curvedRail || tiles.Count == 0 ? railLock
            : BuildPlan.Towards(tiles[0], tiles[tiles.Count - 1]);

        /// <summary>Whether the tool takes away: by the Remove button, or with Ctrl held.</summary>
        private bool TakesAway(bool ctrl) => Removing || ctrl && (tool == Tool.Rail || tool == Tool.Signal
            || tool == Tool.Road || tool == Tool.Tramway);

        /// <summary>The track that dragging the rail tool over these tiles would lay.</summary>
        private List<PlanPiece> RailPieces(List<TileCoord> tiles)
        {
            var pieces = DraggedPieces(tiles);
            // A drag that starts or ends on bent track turns into it both ways.
            return TakesAway(CtrlHeld) ? pieces : simulation.JoinBends(pieces);
        }

        private List<PlanPiece> DraggedPieces(List<TileCoord> tiles)
        {
            TileCoord first = tiles[0], last = tiles[tiles.Count - 1];
            var at = Fraction(last);
            if (railLock != DragLock.None) return BuildPlan.Run(first, last, railLock, at.x, at.y);
            if (curvedRail && tiles.Count > 1) return simulation.PlanRailLine(tiles);
            if (!first.Equals(last))
            {
                return simulation.Autorail(first, last, at.x, at.y);
            }
            // A click with autorail takes the piece nearest the mouse.
            var all = TrackPieces.None;
            foreach (var piece in Track.All) all |= piece;
            return new List<PlanPiece> { new PlanPiece(tiles[0], Track.Nearest(all, at.x, at.y)) };
        }

        private List<TileCoord> RoadTiles(List<TileCoord> tiles)
        {
            if (roadLock != DragLock.None) return BuildPlan.Straight(tiles[0], tiles[tiles.Count - 1], roadLock);
            var line = BuildPlan.Toward(tiles[0], tiles[tiles.Count - 1]);
            line.RemoveAll(tile => !simulation.Map.Contains(tile));
            return line;
        }

        /// <summary>The corners of the station a drag, or a click with a set size, would build.</summary>
        private (TileCoord from, TileCoord to, TrackPieces axis) StationCorners(TileCoord first, TileCoord last)
        {
            if (stationByDrag) return (first, last, TrackPieces.None);
            int length = Mathf.Min(stationLength, simulation.Settings.maxPlatformLength);
            var to = stationWestEast ? first.Offset(length - 1, stationTracks - 1) : first.Offset(stationTracks - 1, length - 1);
            return (first, to, stationWestEast ? TrackPieces.WestEast : TrackPieces.SouthNorth);
        }

        private void HidePlan()
        {
            if (world != null) world.HidePlan();
        }

        /// <summary>
        /// The bridge under the mouse that the bridge tool would replace. The deck is looked for
        /// in the air, where it is seen, and the ramps on the ground.
        /// </summary>
        private Span BridgeUnder(Vector2 point)
        {
            if (tool != Tool.RoadBridge && tool != Tool.RailBridge || shaped || Removing || placing != null) return null;
            bool road = tool == Tool.RoadBridge;
            var ray = Camera.main.ScreenPointToRay(new Vector3(point.x * uiScale, Screen.height - point.y * uiScale, 0f));
            bool ground = TileUnder(point, out var on);
            Span found = null;
            float nearest = float.MaxValue;
            foreach (var span in simulation.Map.Spans)
            {
                if (span.Tunnel || span.Water || span.Road != road) continue;
                if (ground && (on.Equals(span.A) || on.Equals(span.B)) && found == null) found = span;
                float distance = (span.Level * WorldView.LevelHeight - ray.origin.y) / ray.direction.y;
                if (distance <= 0f || distance >= nearest) continue;
                var at = ray.GetPoint(distance);
                var tile = new TileCoord(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z));
                foreach (var between in span.Between())
                {
                    if (!between.Equals(tile)) continue;
                    found = span;
                    nearest = distance;
                }
            }
            return found;
        }

        /// <summary>Draws on the ground what the chosen tool would build where the mouse is.</summary>
        private void DrawPlan()
        {
            if (Event.current.type != EventType.Repaint) return;
            var mouse = Event.current.mousePosition;
            planLines.Clear();
            planRefused = false;
            bool shows = placing == null && tool != Tool.Look && tool != Tool.Query && tool != Tool.Orders
                && tool != Tool.Bus && tool != Tool.Truck && tool != Tool.Tram;
            bool over = TileUnder(mouse, out var hovered) && !OverUi(mouse);
            var bridge = shows && drag.Count == 0 && !OverUi(mouse) ? BridgeUnder(mouse) : null;
            world.TryBridge(bridge, bridgeKind);
            if (bridge != null)
            {
                PlanBox(bridge.A, bridge.A);
                PlanBox(bridge.B, bridge.B);
                world.ShowPlan(planLines, priced && !estimate.Ok && previewKey.Length > 0);
                return;
            }
            // A line through points stays in sight while the mouse is on a button.
            if (!shows || !over && !(ByPoints && points.Count > 0))
            {
                HidePlan();
                return;
            }
            if (ByPoints) PlanPoints(over ? hovered : (TileCoord?)null);
            else Plan(hovered);
            // What the trial run refused is shown red too.
            if (!simulation.Editing && priced && !estimate.Ok && previewKey.Length > 0) planRefused = true;
            bool takes = TakesAway(CtrlHeld) || tool == Tool.Remove || tool == Tool.Demolish;
            // Where it is known which tiles are in the way, only they are red.
            var bad = !takes && priced && !estimate.Ok && previewKey.Length > 0 && estimate.Bad != null && estimate.Bad.Count > 0 ? estimate.Bad : null;
            world.ShowPlan(planLines, planRefused || takes, bad);
        }

        private void Plan(TileCoord hovered)
        {
            var tiles = drag.Count > 0 ? drag : new List<TileCoord> { hovered };
            TileCoord first = tiles[0], last = tiles[tiles.Count - 1];
            if (areaStart.HasValue)
            {
                if (CtrlHeld) foreach (var tile in Simulation.Area(areaStart.Value, areaEnd, true)) PlanBox(tile, tile);
                else PlanBox(areaStart.Value, areaEnd);
                return;
            }

            switch (tool)
            {
                case Tool.Rail:
                    foreach (var piece in RailPieces(tiles)) PlanTrack(piece.Tile, piece.Piece);
                    return;
                case Tool.Curve:
                    var curve = simulation.PlanCurveByDrag(tiles, out _, curveFlip);
                    if (curve != null) foreach (var leg in curve.Legs) PlanTrack(leg.Tile, leg.Piece);
                    else PlanBox(first, first);
                    return;
                case Tool.Road:
                case Tool.Tramway:
                    PlanRoad(RoadTiles(tiles));
                    return;
                case Tool.RoadBridge:
                case Tool.RailBridge:
                case Tool.RoadTunnel:
                case Tool.RailTunnel:
                case Tool.Aqueduct:
                    PlanBox(first, first);
                    if (tiles.Count == 1) return;
                    PlanBox(last, last);
                    PlanRoad(tiles);
                    return;
                case Tool.Signal:
                    if (tiles.Count > 1) PlanRoad(tiles);
                    else PlanBox(hovered, hovered);
                    return;
                case Tool.Station:
                    var (low, high, axis) = StationCorners(first, last);
                    PlanBox(low, high);
                    if (Removing) return;
                    int width = Mathf.Abs(high.X - low.X) + 1, height = Mathf.Abs(high.Y - low.Y) + 1;
                    if (axis == TrackPieces.None) axis = height > width ? TrackPieces.SouthNorth : TrackPieces.WestEast;
                    foreach (var tile in Between(low, high)) PlanTrack(tile, axis);
                    return;
                case Tool.Convert:
                case Tool.Waypoint:
                    PlanBox(first, last);
                    return;
                case Tool.Raise:
                case Tool.Lower:
                    // One corner of the ground, the nearest.
                    var corner = new Vector2(Mathf.Round(lastHit.x), Mathf.Round(lastHit.z));
                    PlanRectangle(corner - Vector2.one * 0.18f, corner + Vector2.one * 0.18f);
                    return;
                case Tool.Airport:
                    var type = AirportType.All[airportType];
                    PlanBox(hovered, hovered.Offset(type.Width - 1, type.Depth - 1));
                    return;
                case Tool.Headquarters:
                    PlanBox(hovered, hovered.Offset(1, 1));
                    return;
                case Tool.Depot:
                    PlanBox(hovered, hovered);
                    if (!Removing) PlanArrow(hovered, depotDoor < 0 ? simulation.DepotDoor(hovered) : (Side)depotDoor);
                    return;
                case Tool.RoadDepot:
                    PlanBox(hovered, hovered);
                    if (!Removing && simulation.RoadDepotEntrance(hovered, out var road)) PlanArrow(hovered, Track.Toward(hovered, road));
                    return;
                case Tool.Stop:
                case Tool.TruckStop:
                    PlanBox(hovered, hovered);
                    // On open ground it is a bay, which opens towards the side clicked.
                    if (!Removing && simulation.Map[hovered] != TileType.Road) PlanArrow(hovered, SideClicked(hovered));
                    return;
                default:
                    PlanBox(hovered, hovered);
                    return;
            }
        }

        private void PlanLine(Vector2 from, Vector2 to) => planLines.Add((from, to));

        private static Vector2 MiddleOf(TileCoord tile) => new Vector2(tile.X + 0.5f, tile.Y + 0.5f);

        private static Vector2 Edge(TileCoord tile, Side side)
        {
            Track.Offset(side, out int x, out int y);
            return MiddleOf(tile) + new Vector2(x, y) * 0.5f;
        }

        /// <summary>Two lines side by side, a and b being where the middle of them starts and ends.</summary>
        private void PlanPair(Vector2 a, Vector2 b, float apart)
        {
            var along = (b - a).normalized;
            var across = new Vector2(-along.y, along.x) * apart;
            PlanLine(a + across, b + across);
            PlanLine(a - across, b - across);
        }

        private void PlanTrack(TileCoord tile, TrackPieces piece)
        {
            if (Track.Count(piece) != 1) return;
            Track.Ends(piece, out var a, out var b);
            PlanPair(Edge(tile, a), Edge(tile, b), 0.09f);
        }

        private void PlanRoad(List<TileCoord> tiles)
        {
            if (tiles.Count == 1) PlanBox(tiles[0], tiles[0]);
            for (int i = 0; i + 1 < tiles.Count; i++) PlanPair(MiddleOf(tiles[i]), MiddleOf(tiles[i + 1]), 0.25f);
        }

        private void PlanBox(TileCoord a, TileCoord b) => PlanRectangle(
            new Vector2(Mathf.Min(a.X, b.X) + 0.04f, Mathf.Min(a.Y, b.Y) + 0.04f),
            new Vector2(Mathf.Max(a.X, b.X) + 0.96f, Mathf.Max(a.Y, b.Y) + 0.96f));

        private void PlanRectangle(Vector2 low, Vector2 high)
        {
            var northWest = new Vector2(low.x, high.y);
            var southEast = new Vector2(high.x, low.y);
            PlanLine(low, northWest);
            PlanLine(northWest, high);
            PlanLine(high, southEast);
            PlanLine(southEast, low);
        }

        /// <summary>Points to the side something opens onto.</summary>
        private void PlanArrow(TileCoord tile, Side side)
        {
            var from = MiddleOf(tile);
            var to = Edge(tile, side);
            var along = (to - from).normalized;
            var across = new Vector2(-along.y, along.x);
            PlanLine(from, to);
            PlanLine(to, to - along * 0.18f + across * 0.18f);
            PlanLine(to, to - along * 0.18f - across * 0.18f);
        }

        /// <summary>A row of numbered buttons; returns the number picked.</summary>
        private int NumberRow(string label, int picked, int most)
        {
            GUILayout.Label(T(label));
            GUILayout.BeginHorizontal();
            for (int i = 1; i <= most; i++)
            {
                if (GUILayout.Toggle(picked == i, i.ToString(), GUI.skin.button) && picked != i) picked = i;
            }
            GUILayout.EndHorizontal();
            return picked;
        }

        /// <summary>The station window: orientation, size or drag and drop, as in OpenTTD.</summary>
        private void DrawStationChoice()
        {
            GUILayout.Label(T("Orientation"));
            GUI.enabled = !stationByDrag;
            int way = GUILayout.SelectionGrid(stationByDrag ? -1 : stationWestEast ? 0 : 1,
                new[] { T("West to east"), T("South to north") }, 2);
            if (way >= 0) stationWestEast = way == 0;
            GUI.enabled = true;
            int longest = Mathf.Min(MostTracks, simulation.Settings.maxPlatformLength);
            int tracks = NumberRow("Number of tracks", stationByDrag ? 0 : stationTracks, MostTracks);
            int length = NumberRow("Platform length", stationByDrag ? 0 : Mathf.Min(stationLength, longest), longest);
            // Picking a size leaves drag and drop, as in OpenTTD.
            if (tracks != (stationByDrag ? 0 : stationTracks) || length != (stationByDrag ? 0 : Mathf.Min(stationLength, longest)))
            {
                if (tracks > 0) stationTracks = tracks;
                if (length > 0) stationLength = length;
                stationByDrag = false;
            }
            stationByDrag = GUILayout.Toggle(stationByDrag, T("Drag and drop"), GUI.skin.button);
        }

        private void DrawDepotChoice()
        {
            GUILayout.Label(T("Orientation"));
            var names = new[] { T("Automatic"), T("East"), T("North"), T("West"), T("South") };
            depotDoor = GUILayout.SelectionGrid(depotDoor + 1, names, 3) - 1;
        }

        private StationReach coverageReach;
        private (TileCoord, TileCoord)? coverageFor;
        private string coverageAccepts, coverageSupplies;
        private float coverageAt;

        /// <summary>
        /// What a station built where the pointer last was would accept and be given, as OpenTTD's
        /// station window says under its switch.
        /// </summary>
        private void DrawCoverageCargo()
        {
            if (Event.current.type == EventType.Layout)
            {
                // The pointer leaves the map to read this, so the last place is kept.
                if (previewReach != null) coverageReach = previewReach;
                var wanted = coverageReach == null ? ((TileCoord, TileCoord)?)null : (coverageReach.Low, coverageReach.High);
                if (wanted.HasValue && (!wanted.Equals(coverageFor) || Time.unscaledTime - coverageAt > 2f))
                {
                    coverageAccepts = CargoList(simulation.AcceptedBetween(coverageReach.Low, coverageReach.High));
                    coverageSupplies = CargoList(simulation.SuppliedBetween(coverageReach.Low, coverageReach.High));
                    coverageAt = Time.unscaledTime;
                }
                coverageFor = wanted;
            }
            if (!coverageFor.HasValue)
            {
                GUILayout.Label(T("Point at the map to see what a station there would accept."));
                return;
            }
            FigureRow(T("Accepts"), "");
            GUILayout.Label(coverageAccepts);
            FigureRow(T("Supplies"), "");
            GUILayout.Label(coverageSupplies);
        }

        private void DrawCoverageChoice()
        {
            DrawCoverageCargo();
            GUILayout.Label(T("Coverage area highlight"));
            int now = playerOptions.coverageHighlight ? 1 : 0;
            int picked = GUILayout.SelectionGrid(now, new[] { T("Off"), T("On") }, 2);
            if (picked == now) return;
            playerOptions.coverageHighlight = picked == 1;
            SavePlayerOptions();
        }
    }
}
