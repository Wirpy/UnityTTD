using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The tools for land: levelling, trees, buying land, signs and the headquarters, and what
    /// some tools ask about.
    /// </summary>
    public partial class GameRunner
    {
        private BridgeKind bridgeKind;
        private TileCoord? areaStart;
        private TileCoord areaEnd;
        private int levelHeight;
        private TileCoord? signTile;
        private string signText = "";

        private bool AreaTool => tool == Tool.Level || tool == Tool.Raise || tool == Tool.Lower || tool == Tool.Demolish
            || tool == Tool.Trees || tool == Tool.BuyLand;
        /// <summary>The corner of the ground nearest to where a drag began.</summary>
        private Vector2Int areaCorner;

        private string LandHint => tool == Tool.Level ? "Drag over an area. It takes the height where you start."
            : tool == Tool.Raise ? "Click a corner to raise it, or drag over an area."
            : tool == Tool.Lower ? "Click a corner to lower it, or drag over an area."
            : tool == Tool.Demolish ? "Drag over an area to clear it."
            : tool == Tool.Trees ? "Drag over grass to plant trees."
            : tool == Tool.BuyLand ? "Drag over land to buy it."
            : tool == Tool.Sign ? "Click where the sign goes, or on a sign to change it."
            : tool == Tool.Headquarters ? "Click the south-west tile of 2 by 2 open tiles." : "";

        private void ResetLandTools()
        {
            areaStart = null;
            CloseSign();
        }

        /// <summary>
        /// What a drag from one tile to another does. Raising and lowering level the area one step
        /// above or below where it began, as in OpenTTD, and on a single tile move one corner.
        /// </summary>
        private Command AreaCommand(TileCoord from, TileCoord to, bool diagonal = false)
        {
            int step = tool == Tool.Raise ? 1 : tool == Tool.Lower ? -1 : 0;
            if (step != 0 && from.Equals(to)) return new ChangeHeightCommand(areaCorner.x, areaCorner.y, step);
            if (step != 0 || tool == Tool.Level) return new LevelLandCommand(from, to, levelHeight + step) { Diagonal = diagonal };
            if (tool == Tool.Demolish) return new DemolishAreaCommand(from, to) { Diagonal = diagonal };
            if (tool == Tool.Trees) return new PlantTreesCommand(from, to) { Diagonal = diagonal, Species = treeSpecies };
            return new BuyLandCommand(from, to) { Diagonal = diagonal };
        }

        /// <summary>Level, trees and buying land work on the rectangle the mouse was dragged over.</summary>
        private void HandleAreaDrag(Event e)
        {
            if (e.type == EventType.MouseDown)
            {
                areaStart = null;
                if (OverUi(e.mousePosition) || !TileUnder(e.mousePosition, out var start)) return;
                areaStart = areaEnd = start;
                areaCorner = new Vector2Int(Mathf.RoundToInt(lastHit.x), Mathf.RoundToInt(lastHit.z));
                levelHeight = simulation.Map.CornerHeight(areaCorner.x, areaCorner.y);
            }
            else if (e.type == EventType.MouseDrag && areaStart.HasValue)
            {
                if (!TileUnder(e.mousePosition, out var tile)) return;
                areaEnd = tile;
                message = $"{Mathf.Abs(tile.X - areaStart.Value.X) + 1} by {Mathf.Abs(tile.Y - areaStart.Value.Y) + 1} tiles";
            }
            else if (e.type == EventType.MouseUp && areaStart.HasValue)
            {
                var from = areaStart.Value;
                areaStart = null;
                var to = areaEnd;
                // One corner moves its neighbours too, so it has its own redrawing.
                if ((tool == Tool.Raise || tool == Tool.Lower) && from.Equals(to))
                {
                    ChangeLand(areaCorner.x, areaCorner.y, tool == Tool.Raise ? 1 : -1);
                    return;
                }
                // As in OpenTTD, Ctrl turns the area half a right angle.
                bool diagonal = e.control || e.command;
                var command = tool == Tool.Trees && scatterForest ? new ScatterForestCommand(to, treeSpecies) : AreaCommand(from, to, diagonal);
                var around = new List<TileCoord>(diagonal ? Simulation.Area(from, to, true) : Between(from, to));
                var removed = new List<TileCoord>();
                if (tool == Tool.Demolish)
                {
                    foreach (var tile in around) if (simulation.Map.Contains(tile)) removed.AddRange(TilesRemovedWith(tile));
                }
                bool land = tool == Tool.Level || tool == Tool.Raise || tool == Tool.Lower;
                int margin = land ? Mathf.Max(levelHeight + 1, simulation.Map.HighestPoint) + 1 : 1;
                var sound = tool == Tool.Demolish ? SoundId.Demolish : SoundId.Build;
                Do(command, result =>
                {
                    message = result.Error ?? "";
                    PlayResult(result, sound);
                    if (!result.Ok) return;
                    if (command is ScatterForestCommand) DrawArea(to, to, 8);
                    else if (diagonal) foreach (var tile in around) DrawArea(tile, tile, margin);
                    else DrawArea(from, to, margin);
                    foreach (var tile in removed) world.DrawAround(tile);
                    world.Refresh();
                });
            }
        }

        private IEnumerable<TileCoord> Between(TileCoord from, TileCoord to)
        {
            for (int y = Mathf.Min(from.Y, to.Y); y <= Mathf.Max(from.Y, to.Y); y++)
            {
                for (int x = Mathf.Min(from.X, to.X); x <= Mathf.Max(from.X, to.X); x++) yield return new TileCoord(x, y);
            }
        }

        private void DrawArea(TileCoord from, TileCoord to, int margin)
        {
            for (int y = Mathf.Min(from.Y, to.Y) - margin; y <= Mathf.Max(from.Y, to.Y) + margin; y++)
            {
                for (int x = Mathf.Min(from.X, to.X) - margin; x <= Mathf.Max(from.X, to.X) + margin; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (simulation.Map.Contains(tile)) world.DrawTile(tile);
                }
            }
        }

        private void ClickWithSignTool(TileCoord tile)
        {
            signTile = tile;
            signText = simulation.SignAt(tile)?.Text ?? "";
            // Typing a W should not also move the camera.
            SetCameraEnabled(false);
        }

        private void CloseSign()
        {
            if (!signTile.HasValue) return;
            signTile = null;
            SetCameraEnabled(true);
        }

        private static void SetCameraEnabled(bool on)
        {
            var view = Camera.main;
            var orbit = view != null ? view.GetComponent<OrbitCamera>() : null;
            if (orbit != null) orbit.enabled = on;
        }

        private void ClickWithHeadquartersTool(TileCoord tile)
        {
            Do(new BuildHeadquartersCommand(tile), result =>
            {
                message = result.Error ?? "Headquarters built.";
                PlayResult(result, SoundId.Build);
                if (result.Ok) world.Refresh();
            });
        }

        private void DrawBridgeKinds()
        {
            GUILayout.Label(T("Bridge type: speed limit, tiles it can cross, price"));
            const float height = 26f, picture = 50f;
            const int tiles = 5;
            bool road = tool == Tool.RoadBridge;
            foreach (var type in BridgeType.All)
            {
                if (!simulation.CanBuild(type)) continue;
                var row = GUILayoutUtility.GetRect(10f, height, GUILayout.ExpandWidth(true));
                bool on = type.Kind == bridgeKind;
                if (GUI.Toggle(row, on, GUIContent.none, shopRow) != on) bridgeKind = type.Kind;
                if (Event.current.type != EventType.Repaint) continue;
                if (HasIcons) DrawIcon(new Rect(row.x + 2f, row.y, picture, height), "bridge:" + (int)type.Kind);
                string span = type.Longest == int.MaxValue ? (type.Shortest > 0 ? $"{type.Shortest}+" : T("any")) : $"{type.Shortest}-{type.Longest}";
                GUI.Label(new Rect(row.x + picture + 6f, row.y + 3f, row.width - picture - 8f, height - 4f),
                    $"{type.Name}: {Units.Speed(type.Speed, playerOptions.speedUnit)}, {span}, {Money(simulation.BridgePrice(type, tiles, road))}", oneLine);
            }
            GUILayout.Label(T("The price is for a bridge of 5 tiles, ends included."));
        }

        private void DrawCompany()
        {
            var company = MyCompany;
            GUILayout.Label($"Company value: {Money(simulation.CompanyValue(company))}");
            if (company.Headquarters.HasValue) GUILayout.Label($"Headquarters size {company.HeadquartersLevel + 1} of 5. Click elsewhere to move it.");
            GUILayout.Label($"Company colour: {company.Colour}");
            var names = System.Enum.GetNames(typeof(CompanyColour));
            int current = (int)company.Colour;
            int picked = GUILayout.SelectionGrid(current, names, 2);
            if (picked == current) return;
            Do(new SetCompanyColourCommand((CompanyColour)picked), result =>
            {
                message = result.Error ?? "";
                world.Refresh();
            });
        }

        private void DrawSignEditor()
        {
            var sign = simulation.SignAt(signTile.Value);
            GUILayout.Label(sign == null ? "New sign" : "Change sign");
            bool enter = EnterIn("sign text");
            signText = TextBox("sign text", signText, Sign.MaxLength);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("OK") | enter)
            {
                Command command = sign == null ? new PlaceSignCommand(signTile.Value, signText) : (Command)new RenameSignCommand(sign.Id, signText);
                Do(command, result => message = result.Error ?? "");
                CloseSign();
            }
            if (sign != null && GUILayout.Button("Remove"))
            {
                Do(new RenameSignCommand(sign.Id, ""), result => message = result.Error ?? "");
                CloseSign();
            }
            if (sign != null && GUILayout.Button(T("Move")))
            {
                int id = sign.Id;
                CloseSign();
                MoveSign(id);
            }
            if (GUILayout.Button("Cancel")) CloseSign();
            GUILayout.EndHorizontal();
        }
    }
}
