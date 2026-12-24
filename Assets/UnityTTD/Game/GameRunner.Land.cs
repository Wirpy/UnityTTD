using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The tools for land: levelling, trees, buying land, signs and the headquarters, and the
    /// window that goes with some tools.
    /// </summary>
    public partial class GameRunner
    {
        private static readonly Rect ToolPanel = new Rect(320, 100, 340, 520);
        private BridgeKind bridgeKind;
        private TileCoord? areaStart;
        private TileCoord areaEnd;
        private int levelHeight;
        private TileCoord? signTile;
        private string signText = "";

        private bool AreaTool => tool == Tool.Level || tool == Tool.Trees || tool == Tool.BuyLand;

        private bool ToolPanelShown => !showFinances && (tool == Tool.RoadBridge || tool == Tool.RailBridge
            || tool == Tool.Headquarters || (tool == Tool.Sign && signTile.HasValue));

        private string LandHint => tool == Tool.Level ? "Drag over an area. It takes the height where you start."
            : tool == Tool.Trees ? "Drag over grass to plant trees."
            : tool == Tool.BuyLand ? "Drag over land to buy it."
            : tool == Tool.Sign ? "Click where the sign goes, or on a sign to change it."
            : tool == Tool.Headquarters ? "Click the south-west tile of 2 by 2 open tiles." : "";

        private void ResetLandTools()
        {
            areaStart = null;
            CloseSign();
        }

        /// <summary>Level, trees and buying land work on the rectangle the mouse was dragged over.</summary>
        private void HandleAreaDrag(Event e)
        {
            if (e.type == EventType.MouseDown)
            {
                areaStart = null;
                if (OverUi(e.mousePosition) || !TileUnder(e.mousePosition, out var start)) return;
                areaStart = areaEnd = start;
                levelHeight = simulation.Map.CornerHeight(Mathf.RoundToInt(lastHit.x), Mathf.RoundToInt(lastHit.z));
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
                Command command = tool == Tool.Level ? new LevelLandCommand(from, to, levelHeight)
                    : tool == Tool.Trees ? new PlantTreesCommand(from, to)
                    : (Command)new BuyLandCommand(from, to);
                int margin = tool == Tool.Level ? Mathf.Max(levelHeight, simulation.Map.HighestPoint) + 1 : 1;
                Do(command, result =>
                {
                    message = result.Error ?? "";
                    PlayResult(result, SoundId.Build);
                    if (result.Ok) DrawArea(from, to, margin);
                });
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

        private void DrawToolPanel()
        {
            if (!ToolPanelShown) return;
            GUILayout.BeginArea(ToolPanel, GUI.skin.box);
            if (tool == Tool.Sign) DrawSignEditor();
            else if (tool == Tool.Headquarters) DrawCompany();
            else DrawBridgeKinds();
            GUILayout.EndArea();
        }

        private void DrawBridgeKinds()
        {
            GUILayout.Label("Bridge type (speed limit, tiles it can cross)");
            foreach (var type in BridgeType.All)
            {
                if (!simulation.CanBuild(type)) continue;
                string mark = type.Kind == bridgeKind ? "> " : "";
                string span = type.Longest == int.MaxValue ? (type.Shortest > 0 ? $"{type.Shortest} or more" : "any")
                    : $"{type.Shortest} to {type.Longest}";
                if (GUILayout.Button($"{mark}{type.Name}: {type.Speed} km/h, {span}")) bridgeKind = type.Kind;
            }
            int tiles = 5;
            bool road = tool == Tool.RoadBridge;
            GUILayout.Label($"This one costs {simulation.BridgePrice(BridgeType.Of(bridgeKind), tiles, road):N0} for {tiles} tiles, ends included.");
        }

        private void DrawCompany()
        {
            var company = MyCompany;
            GUILayout.Label($"Company value: {simulation.CompanyValue(company):N0}");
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
            signText = GUILayout.TextField(signText, Sign.MaxLength);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("OK"))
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
            if (GUILayout.Button("Cancel")) CloseSign();
            GUILayout.EndHorizontal();
        }

        private void DrawSignLabels()
        {
            foreach (var sign in simulation.Signs)
            {
                var middle = new Vector3(sign.Tile.X + 0.5f, 0f, sign.Tile.Y + 0.5f);
                Label(middle + Vector3.up * (world.GroundHeight(middle) + 0.3f), sign.Text);
            }
        }
    }
}
