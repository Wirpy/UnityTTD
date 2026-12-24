using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Starts the game when Play is pressed, in any scene. Everything is created from code,
    /// so there is no scene to set up.
    /// </summary>
    public partial class GameRunner : MonoBehaviour
    {
        private Simulation simulation;
        private WorldView world;
        private float pending;
        private float speed = 1f;

        private enum Tool { Look, Road, Remove, Stop, Bus, Rail, Station, Signal, Depot, Train, TruckStop, Truck, RoadDepot, Curve, Raise, Lower, RoadBridge, RailBridge, RoadTunnel, RailTunnel, Level, Trees, BuyLand, Sign, Headquarters }
        private static readonly string[] ToolNames = { "Look", "Road", "Remove", "Bus stop", "Bus", "Rail", "Station", "Signal", "Rail depot", "Train", "Truck stop", "Truck", "Road depot", "Curve", "Raise land", "Lower land", "Road bridge", "Rail bridge", "Road tunnel", "Rail tunnel", "Level land", "Plant trees", "Buy land", "Sign", "HQ, colour" };
        private static readonly Rect Panel = new Rect(10, 10, 300, 760);
        private Tool tool;
        private bool showFinances;
        private BusStop busFrom;
        private readonly List<TileCoord> drag = new List<TileCoord>();
        private TileCoord lastTile;
        private Vector3 lastHit;
        private string message = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => new GameObject("UnityTTD").AddComponent<GameRunner>();

        private void Start()
        {
            sounds = new SoundPlayer(gameObject);
            NewGame();
            Show(Screens.Title);
        }

        private static GameSettings LoadSettings()
        {
            var settings = new GameSettings();
            var file = Resources.Load<TextAsset>("settings");
            if (file != null) JsonUtility.FromJsonOverwrite(file.text, settings);
            return settings;
        }

        /// <summary>Starts a game from the settings file, changed by what was picked on the new game screen.</summary>
        private void NewGame(NewGameChoices picked = null)
        {
            var settings = LoadSettings();
            var content = LoadContent();
            picked?.Apply(settings, content);

            Begin(new Simulation(settings, content));
            message = contentProblem;
        }

        /// <summary>Puts a new or loaded game on screen in place of the current one.</summary>
        private void Begin(Simulation game)
        {
            if (world != null) Destroy(world.gameObject);

            simulation = game;
            watcher = new SoundWatcher(simulation);
            world = new GameObject("World").AddComponent<WorldView>();
            world.transform.SetParent(transform);
            world.Build(simulation);
            world.ShowCompanyColour();
            ResetLandTools();
            pending = 0f;
            busFrom = null;
            truckFrom = null;
            ResetTrainPanel();
            drag.Clear();
            message = "";

            var camera = Camera.main;
            if (camera == null)
            {
                camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            }
            var orbit = camera.GetComponent<OrbitCamera>();
            if (orbit == null) orbit = camera.gameObject.AddComponent<OrbitCamera>();
            if (FindAnyObjectByType<AudioListener>() == null) camera.gameObject.AddComponent<AudioListener>();
            float middle = simulation.Map.Size / 2f;
            orbit.Frame(new Vector3(middle, 0f, middle), simulation.Map.Size);

            if (FindAnyObjectByType<Light>() == null)
            {
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                sun.transform.SetParent(transform);
            }
        }

        private void Update()
        {
            if (Running) pending += Mathf.Min(Time.deltaTime, 0.1f) * (inGame ? speed : 1f);
            while (pending >= Simulation.StepSeconds)
            {
                simulation.Step();
                pending -= Simulation.StepSeconds;
            }
            world.Refresh();
            PlayGameSounds();
        }

        private void OnGUI()
        {
            var shown = screen;
            HandleEscape(Event.current);
            // Drawing another screen's controls in the same event upsets IMGUI's layout.
            if (screen != shown) return;
            if (screen != Screens.None)
            {
                DrawMenu();
                return;
            }

            GUI.changed = false;
            GUILayout.BeginArea(Panel, GUI.skin.box);
            GUILayout.Label($"{simulation.Calendar.Date:d MMM yyyy}");
            GUILayout.Label($"Money: {simulation.Company.Money:N0}");
            GUILayout.Label($"Buses: {simulation.Buses.Count}   Trucks: {simulation.Trucks.Count}   Trains: {simulation.Trains.Count}");
            foreach (var town in simulation.Towns)
            {
                int waiting = 0, rating = 0, count = 0;
                foreach (var station in simulation.Stations)
                {
                    if (station.Town != town) continue;
                    waiting += station.Waiting;
                    rating += station.Rating;
                    count++;
                }
                string liked = count > 0 ? $", rating {rating * 100 / (count * StationRating.Maximum)}%" : "";
                GUILayout.Label($"{town.Name}: {town.Houses} houses{(town.Growing ? ", growing" : "")}, {waiting} waiting{liked}");
                GUILayout.Label($"   Council: {town.RatingName}");
            }

            var picked = (Tool)GUILayout.SelectionGrid((int)tool, ToolNames, 4);
            if (picked != tool)
            {
                tool = picked;
                busFrom = null;
                truckFrom = null;
                ResetTrainPanel();
                drag.Clear();
                ResetLandTools();
                message = tool == Tool.Bus ? "Click the first stop." : tool == Tool.Rail ? "Drag to lay track." : tool == Tool.Curve ? "Drag ahead and to one side."
                    : tool == Tool.Station ? "Drag along the platforms." : tool == Tool.Depot ? "Click next to a track end."
                    : tool == Tool.Signal ? "Click track. Click again to turn the signal."
                    : tool == Tool.RoadBridge || tool == Tool.RailBridge ? "Drag from one end to the other."
                    : tool == Tool.RoadTunnel || tool == Tool.RailTunnel ? "Click a slope going into a hill."
                    : tool == Tool.Truck ? "Click the truck stop to load at." : LandHint;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Pause")) speed = 0f;
            if (GUILayout.Button("1x")) speed = 1f;
            if (GUILayout.Button("4x")) speed = 4f;
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Sell newest bus (via depot)")) message = simulation.SellBus().Error ?? "Bus heading to a depot to be sold.";
            fullLoad = GUILayout.Toggle(fullLoad, "New trucks wait for a full load");
            if (GUILayout.Button("Sell newest truck (via depot)")) message = simulation.SellTruck().Error ?? "Truck heading to a depot to be sold.";
            if (GUILayout.Button(showFinances ? "Hide finances" : "Finances")) showFinances = !showFinances;
            if (GUILayout.Button("Menu (Esc)")) Show(Screens.Pause);
            GUILayout.Label(message);
            var news = simulation.Cargo.News;
            if (news.Count > 0) GUILayout.Label($"News: {news[news.Count - 1]}");
            GUILayout.Label("Right-drag: turn. Scroll: zoom. WASD: move.");
            GUILayout.EndArea();
            DrawTrainPanel();

            DrawToolPanel();
            DrawCargoLabels();
            DrawSignLabels();
            if (showFinances) message = FinancePanel.Draw(simulation) ?? message;
            // A button, switch or choice was used.
            if (GUI.changed) sounds.Play(SoundId.Click);

            HandleMapClick(Event.current);
        }

        private void HandleMapClick(Event e)
        {
            if (e.button != 0) return;
            if (AreaTool)
            {
                HandleAreaDrag(e);
                return;
            }
            if (tool == Tool.Rail || tool == Tool.Station || tool == Tool.Curve || tool == Tool.RoadBridge || tool == Tool.RailBridge)
            {
                HandleDrag(e);
                return;
            }

            bool down = e.type == EventType.MouseDown;
            bool dragged = e.type == EventType.MouseDrag;
            if ((!down && !dragged) || tool == Tool.Look || OverUi(e.mousePosition)) return;
            if (dragged && tool != Tool.Road && tool != Tool.Remove) return;
            if (!TileUnder(e.mousePosition, out var tile, out var fromCentre) || (dragged && tile.Equals(lastTile))) return;
            // While dragging, ignore the edges of tiles, so a diagonal drag does not catch the corners.
            if (dragged && fromCentre > 0.4f) return;

            if (dragged)
            {
                // A fast drag skips tiles, so fill in the line from the last one.
                var step = lastTile;
                while (!step.Equals(tile))
                {
                    step = step.Offset(Math.Sign(tile.X - step.X), Math.Sign(tile.Y - step.Y));
                    Apply(step);
                }
                lastTile = tile;
                return;
            }
            lastTile = tile;

            Apply(tile);
        }

        private void Apply(TileCoord tile)
        {
            if (tool == Tool.Raise || tool == Tool.Lower)
            {
                ChangeLand();
                return;
            }
            if (tool == Tool.Sign)
            {
                ClickWithSignTool(tile);
                return;
            }
            if (tool == Tool.Headquarters)
            {
                ClickWithHeadquartersTool(tile);
                return;
            }

            CommandResult result;
            if (tool == Tool.RoadTunnel || tool == Tool.RailTunnel)
            {
                var bored = simulation.BuildTunnel(tile, tool == Tool.RoadTunnel);
                PlayResult(bored, tool == Tool.RailTunnel ? SoundId.BuildRail : SoundId.Build);
                message = bored.Error ?? "";
                if (bored.Ok) DrawSpan(tile);
                return;
            }

            var changed = new List<TileCoord> { tile };
            if (tool == Tool.Road) result = simulation.BuildRoad(tile);
            else if (tool == Tool.Remove)
            {
                foreach (var curve in simulation.Curves)
                {
                    foreach (var leg in curve.Legs) changed.Add(leg.Tile);
                }
                var station = simulation.RailStationAt(tile);
                if (station != null) changed.AddRange(station.Tiles);
                var span = simulation.Map.SpanAt(tile);
                if (span != null)
                {
                    changed.AddRange(span.Between());
                    changed.Add(span.Other(tile));
                }
                var type = simulation.Map[tile];
                result = type == TileType.House ? simulation.DemolishHouse(tile)
                    : type == TileType.OwnedLand ? simulation.SellLand(tile)
                    : type == TileType.Headquarters ? CommandResult.Fail("A headquarters can only be moved.")
                    : type == TileType.Road || type == TileType.RoadDepot ? simulation.RemoveRoad(tile) : simulation.RemoveRail(tile);
            }
            else if (tool == Tool.Stop) result = simulation.BuildStop(tile);
            else if (tool == Tool.TruckStop) result = simulation.BuildTruckStop(tile);
            else if (tool == Tool.RoadDepot) result = simulation.BuildRoadDepot(tile);
            else if (tool == Tool.Truck)
            {
                PickTruckStop(tile);
                return;
            }
            else if (tool == Tool.Signal) result = simulation.BuildSignal(tile);
            else if (tool == Tool.Depot) result = simulation.BuildDepot(tile);
            else if (tool == Tool.Train)
            {
                ClickWithTrainTool(tile);
                return;
            }
            else
            {
                var stop = simulation.StopAt(tile);
                if (stop == null) message = "Click on a bus stop.";
                else if (busFrom == null)
                {
                    busFrom = stop;
                    message = "Now click the second stop.";
                }
                else
                {
                    var bought = simulation.BuyBus(busFrom, stop);
                    PlayResult(bought, SoundId.Click);
                    message = bought.Error ?? "Bus bought.";
                    busFrom = null;
                }
                return;
            }

            message = result.Error ?? "";
            // Dragging over what is already built is not worth a complaint.
            if (result.Ok || Event.current.type == EventType.MouseDown) PlayResult(result, BuildSound());
            if (result.Ok) world.Refresh();
            foreach (var t in changed) world.DrawAround(t);
        }

        /// <summary>Track and platforms are built from where the button went down to where it came up.</summary>
        private void HandleDrag(Event e)
        {
            if (e.type == EventType.MouseDown)
            {
                drag.Clear();
                if (!OverUi(e.mousePosition) && TileUnder(e.mousePosition, out var start)) drag.Add(start);
            }
            else if (e.type == EventType.MouseDrag && drag.Count > 0)
            {
                if (TileUnder(e.mousePosition, out var tile)) ExtendDrag(tile);
            }
            else if (e.type == EventType.MouseUp && drag.Count > 0)
            {
                var result = tool == Tool.Rail ? simulation.BuildRailLine(drag)
                    : tool == Tool.Curve ? simulation.BuildCurveByDrag(drag)
                    : tool == Tool.Station ? simulation.BuildRailStation(drag[0], drag[drag.Count - 1])
                    : simulation.BuildBridge(drag[0], drag[drag.Count - 1], tool == Tool.RoadBridge, bridgeKind);
                message = result.Error ?? "";
                PlayResult(result, BuildSound());
                if (result.Ok && (tool == Tool.RoadBridge || tool == Tool.RailBridge)) DrawSpan(drag[0]);
                foreach (var t in drag) world.DrawAround(t);
                // A curve covers tiles the mouse never crossed.
                if (tool == Tool.Curve && result.Ok)
                {
                    foreach (var leg in simulation.Curves[simulation.Curves.Count - 1].Legs) world.DrawAround(leg.Tile);
                }
                if (tool == Tool.Station && result.Ok)
                {
                    foreach (var station in simulation.RailStations)
                    {
                        foreach (var t in station.Tiles) world.DrawTile(t);
                    }
                }
                drag.Clear();
            }
        }

        /// <summary>Fills in any tiles the mouse skipped, so that each is next to the one before.</summary>
        private void ExtendDrag(TileCoord tile)
        {
            var at = drag[drag.Count - 1];
            while (!at.Equals(tile))
            {
                int dx = tile.X - at.X, dy = tile.Y - at.Y;
                at = Mathf.Abs(dx) >= Mathf.Abs(dy) ? at.Offset(dx > 0 ? 1 : -1, 0) : at.Offset(0, dy > 0 ? 1 : -1);
                drag.Add(at);
            }
        }

        /// <summary>Redraws every tile of the bridge or tunnel that starts here.</summary>
        private void DrawSpan(TileCoord end)
        {
            var span = simulation.Map.SpanAt(end);
            if (span == null) return;
            world.DrawAround(span.A);
            world.DrawAround(span.B);
            foreach (var tile in span.Between()) world.DrawTile(tile);
        }

        /// <summary>Raises or lowers the tile corner nearest the last point clicked.</summary>
        private void ChangeLand()
        {
            int x = Mathf.RoundToInt(lastHit.x), y = Mathf.RoundToInt(lastHit.z);
            var result = simulation.ChangeHeight(x, y, tool == Tool.Raise ? 1 : -1);
            message = result.Error ?? "";
            PlayResult(result, SoundId.Build);
            if (!result.Ok) return;

            // Neighbouring corners may have moved too, no further out than the land is high.
            int reach = GameMap.MaxHeight + 1;
            for (int dy = -reach; dy < reach; dy++)
            {
                for (int dx = -reach; dx < reach; dx++)
                {
                    var near = new TileCoord(x + dx, y + dy);
                    if (simulation.Map.Contains(near)) world.DrawTile(near);
                }
            }
        }

        /// <summary>Follows a ray until it goes into the ground.</summary>
        private bool GroundUnder(Ray ray, out Vector3 hit)
        {
            const float step = 0.1f;
            for (float distance = 0f; distance < 500f; distance += step)
            {
                hit = ray.GetPoint(distance);
                if (hit.y <= world.GroundHeight(hit))
                {
                    return true;
                }
            }
            hit = default;
            return false;
        }

        private bool TileUnder(Vector2 point, out TileCoord tile) => TileUnder(point, out tile, out _);

        /// <summary>The map tile under a point given in IMGUI coordinates (origin top left).</summary>
        private bool TileUnder(Vector2 point, out TileCoord tile, out float fromCentre)
        {
            fromCentre = 0f;
            var ray = Camera.main.ScreenPointToRay(new Vector3(point.x, Screen.height - point.y, 0f));
            tile = default;
            if (!GroundUnder(ray, out var hit)) return false;
            lastHit = hit;
            tile = new TileCoord(Mathf.FloorToInt(hit.x), Mathf.FloorToInt(hit.z));
            float dx = hit.x - tile.X - 0.5f, dz = hit.z - tile.Y - 0.5f;
            fromCentre = Mathf.Sqrt(dx * dx + dz * dz);
            return simulation.Map.Contains(tile);
        }
    }
}
