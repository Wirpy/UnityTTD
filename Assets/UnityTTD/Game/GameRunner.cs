using System;
using System.Collections.Generic;
using System.Linq;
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

        private enum Tool { Look, Road, Remove, Stop, Bus, Rail, Station, Signal, Depot, Train, TruckStop, Truck, RoadDepot, Curve, Raise, Lower, RoadBridge, RailBridge, RoadTunnel, RailTunnel, Waypoint, OneWay, Convert, Orders, Tramway, TramDepot, Tram, Canal, Lock, Dock, ShipDepot, Buoy, Ship, Airport, Aircraft, Level, Trees, BuyLand, Sign, Headquarters, Query, JoinStations, Aqueduct, Water, House, Industry }
        private static readonly string[] ToolNames = { "Look", "Road", "Remove", "Bus stop", "Bus", "Rail", "Station", "Signal", "Rail depot", "Train", "Truck stop", "Truck", "Road depot", "Curve", "Raise land", "Lower land", "Road bridge", "Rail bridge", "Road tunnel", "Rail tunnel", "Waypoint", "One-way", "Convert rail", "Orders", "Tramway", "Tram depot", "Tram", "Canal", "Lock", "Dock", "Ship depot", "Buoy", "Ship", "Airport", "Aircraft", "Level land", "Plant trees", "Buy land", "Sign", "HQ, colour", "Query", "Join stations", "Aqueduct", "Water", "House", "Industry" };
        /// <summary>The last tools belong to the scenario editor alone.</summary>
        private const int PlayTools = (int)Tool.Water;
        /// <summary>As tall as the screen; what does not fit scrolls.</summary>
        private static Rect Panel => new Rect(10, 10, 300, Mathf.Max(200, Screen.height - 20));
        private Vector2 panelScroll;
        private Tool tool;
        private bool showFinances;
        private bool showLeague;
        private BusStop busFrom;
        private readonly List<TileCoord> drag = new List<TileCoord>();
        private TileCoord lastTile;
        private Vector3 lastHit;
        private string message = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => new GameObject("UnityTTD").AddComponent<GameRunner>();

        private void Start()
        {
            if (StartDedicatedServer()) return;
            sounds = new SoundPlayer(gameObject);
            LoadPlayerOptions();
            ApplyLanguageAndCurrency();
            music = new MusicPlayer(gameObject);
            NewGame();
            Show(Screens.Title);
        }

        private static GameSettings LoadSettings()
        {
            var settings = new GameSettings();
            var file = Resources.Load<TextAsset>("settings");
            if (file != null) JsonUtility.FromJsonOverwrite(file.text, settings);
            ApplyModSettings(settings);
            return settings;
        }

        /// <summary>Starts a game from the settings file, changed by what was picked on the new game screen.</summary>
        private void NewGame(NewGameChoices picked = null, Heightmap heightmap = null, bool editing = false)
        {
            var settings = LoadSettings();
            var content = LoadContent(picked != null ? NewGameChoices.Climates[picked.Climate] : settings.climate);
            AddModScripts(settings);
            picked?.Apply(settings, content);
            settings.editing = editing;

            Begin(new Simulation(settings, content, heightmap));
            message = contentProblem;
        }

        /// <summary>Puts a new or loaded game on screen in place of the current one.</summary>
        private void Begin(Simulation game, bool keepView = false)
        {
            RecordScore();
            if (world != null) Destroy(world.gameObject);

            simulation = game;
            // Someone only watching sees the first company's numbers.
            localCompany = Math.Max(0, session?.Company ?? 0);
            watcher = new SoundWatcher(simulation, localCompany);
            world = new GameObject("World").AddComponent<WorldView>();
            world.transform.SetParent(transform);
            world.Build(simulation);
            world.SeeThrough = seeThrough;
            previewSave = null;
            previewKey = "";
            shownReach = null;
            finalScored = 0;
            ResetLandTools();
            pending = 0f;
            busFrom = null;
            truckFrom = null;
            ResetTrainPanel();
            ResetWindows();
            autosave.Reset();
            ResetTransportPanel();
            drag.Clear();
            message = "";

            var camera = Camera.main;
            if (camera == null)
            {
                camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            }
            var orbit = camera.GetComponent<OrbitCamera>();
            if (orbit == null) orbit = camera.gameObject.AddComponent<OrbitCamera>();
            ApplyCameraOptions(orbit);
            if (FindAnyObjectByType<AudioListener>() == null) camera.gameObject.AddComponent<AudioListener>();
            var size = simulation.Map;
            var middle = new Vector3(size.Width / 2f, 0f, size.Height / 2f);
            if (!keepView)
            {
                // A large map is looked at from no farther than what is drawn of it reaches.
                if (world.Streamed) orbit.Frame(middle, 64f, 110f);
                else orbit.Frame(middle, Mathf.Max(size.Width, size.Height));
            }
            camera.farClipPlane = 2000f;
            world.Stream(orbit.Target, orbit.Distance, allAtOnce: true);

            // Without this the sides turned from the sun are all but black: the scene the game
            // starts in has no baked sky light.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.38f, 0.4f, 0.44f);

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
            TickScreenshot();
            if (server != null)
            {
                TickDedicatedServer();
                return;
            }
            PollNetwork();
            PollDownload();
            if (Hosting != null && Hosting.Paused) pending = 0f;
            else if (Running) pending += Mathf.Min(Time.deltaTime, 0.1f) * (inGame ? speed : 1f);
            while (pending >= Simulation.StepSeconds)
            {
                // A host steps the game for everyone; a player who has joined waits to be told.
                if (Hosting != null) Hosting.Step();
                else if (!Joined) simulation.Step();
                pending -= Simulation.StepSeconds;
            }
            world.ShowCompanyColour(MyCompany.Colour);
            world.ShowEffects = playerOptions.effects;
            var orbit = Camera.main != null ? Camera.main.GetComponent<OrbitCamera>() : null;
            if (orbit != null) world.Stream(orbit.Target, orbit.Distance);
            MakeAwaitedMap();
            world.Refresh();
            UpdateVehicleViews();
            CheckFinalYear();
            PlayGameSounds();
            TickAutosave();
            music.Update(sounds.Options.music, sounds.Options.musicVolume);
        }

        private void OnGUI()
        {
            // A picture of the map alone has nothing drawn over it.
            if (hidePanels) return;
            if (server != null) return;
            var shown = screen;
            HandleEscape(Event.current);
            // Drawing another screen's controls in the same event upsets IMGUI's layout.
            if (screen != shown) return;
            if (screen != Screens.None)
            {
                DrawMenu();
                return;
            }

            HandleShortcuts(Event.current);
            GUI.changed = false;
            if (simulation.Editing)
            {
                DrawEditor();
                if (GUI.changed) sounds.Play(SoundId.Click);
                // The query tool opens windows here too.
                DrawWindows();
                DrawTooltip();
                HandleMapClick(Event.current);
                return;
            }
            BeginPanel();
            GUILayout.Label($"{simulation.Calendar.Date:d MMM yyyy}");
            GUILayout.Label($"{T("Money")}: {Money(MyCompany.Money)}");
            if (MyCompany.Closed)
            {
                GUILayout.Label("Your company is gone. You can watch, or start again.");
                if (GUILayout.Button("Start a new company")) Do(new RestartCompanyCommand(), r => message = r.Error ?? "A fresh start.");
            }
            GUILayout.Label($"{T("Buses")}: {simulation.Buses.Count}   {T("Trucks")}: {simulation.Trucks.Count}   {T("Trains")}: {simulation.Trains.Count}");
            GUILayout.Label($"{T("Trams")}: {simulation.Trams.Count}   {T("Ships")}: {simulation.Ships.Count}   {T("Aircraft")}: {simulation.Aircraft.Count}");
            if (simulation.Economy.InRecession) GUILayout.Label("Recession: industries send out half as much.");
            for (int i = 0; i < simulation.Settings.goals.Length; i++)
            {
                var goal = simulation.Settings.goals[i];
                var state = simulation.GoalStateOf(i);
                string how = state == GoalState.Open ? goal.kind == Goal.Money ? $"{Money(simulation.GoalProgress(goal))} of {Money(goal.target)}" : $"{simulation.GoalProgress(goal):N0} of {goal.target:N0}" : state.ToString().ToLowerInvariant();
                GUILayout.Label($"{T("Goal")}: {goal.Describe(sum => Money(sum))} ({how})");
            }
            // A map can have dozens of towns, so past a few only those you serve are listed here.
            int listed = 0;
            foreach (var town in simulation.Towns)
            {
                if (simulation.Towns.Count > MostTownsInPanel
                    && (listed == MostTownsInPanel || !simulation.Stations.Any(s => s.Town == town && s.Owner == localCompany))) continue;
                listed++;
                int waiting = 0, rating = 0, count = 0;
                foreach (var station in simulation.Stations)
                {
                    if (station.Town != town) continue;
                    waiting += station.Waiting;
                    rating += station.Rating;
                    count++;
                }
                string liked = count > 0 ? $", rating {rating * 100 / (count * StationRating.Maximum)}%" : "";
                GUILayout.Label($"{town.Name}{(town.City ? " (city)" : "")}: {town.Population:N0} people, {town.Houses} houses{(town.Growing ? ", growing" : "")}, {waiting} waiting{liked}");
                GUILayout.Label($"   Council: {Town.NameOfRating(town.RatingOf(localCompany))}");
            }

            if (listed < simulation.Towns.Count) GUILayout.Label($"{simulation.Towns.Count} towns on the map. Press Towns to see them all.");

            PickTool(ToolGrid(PlayToolList, tool, 7));

            DrawCompanies();
            if (Joined) GUILayout.Label("The host sets the speed.");
            else
            {
                GUILayout.BeginHorizontal();
                if (IconPressed("pause", T("Pause"), speed == 0f, 60f)) speed = 0f;
                if (IconPressed("play", "1x", speed == 1f, 60f)) speed = 1f;
                if (IconPressed("fast", "4x", speed == 4f, 60f)) speed = 4f;
                GUILayout.EndHorizontal();
            }
            fullLoad = GUILayout.Toggle(fullLoad, T("New trucks wait for a full load"));
            DrawWindowButtons();
            bool names = playerOptions.townNames || playerOptions.stationNames;
            if (GUILayout.Toggle(names, T("Town and station names")) != names)
            {
                playerOptions.townNames = playerOptions.stationNames = !names;
                SavePlayerOptions();
            }
            if (GUILayout.Toggle(seeThrough, T("See-through buildings")) != seeThrough) SetSeeThrough(!seeThrough);
            DrawOffer();
            DrawBusChoice();
            DrawCargoChoice();
            if (GUILayout.Button(T("Sell newest tram (via depot)"))) Do(new SellTramCommand(), r => message = r.Error ?? "Tram heading to a depot to be sold.");
            GUILayout.BeginHorizontal();
            if (IconPressed("finances", T(showFinances ? "Hide finances" : "Finances"), showFinances)) showFinances = !showFinances;
            if (IconPressed("companies", T(showLeague ? "Hide companies" : "Companies"), showLeague)) showLeague = !showLeague;
            if (IconPressed("menu", T("Menu (Esc)"))) Show(Screens.Pause);
            GUILayout.EndHorizontal();
            if (GUILayout.Button(T("Screenshot"))) TakeScreenshot(withPanels: false);
            GUILayout.Label(Units.Sums(message, currency));
            var latest = LatestNews();
            if (latest != null) GUILayout.Label($"{T("News")}: {latest}");
            GUILayout.Label(T("Right-drag: turn. Scroll: zoom. WASD: move."));
            GUILayout.Label(T("F1: shortcut keys."));
            GUILayout.Label(T("With Look, click a vehicle, name, station, depot or industry to open it."));
            EndPanel();
            DrawTrainPanel();
            DrawOrdersPanel();
            DrawBuildOptions();
            DrawTransportPanel();
            DrawTransportLabels();
            if (showLeague) DrawLeague();

            DrawToolPanel();
            DrawCargoLabels();
            DrawMapSigns();
            DrawPreview();
            if (showFinances) FinancePanel.Draw(simulation, MyCompany, command => Do(command, r => message = r.Error ?? (command is BorrowCommand ? "Money borrowed." : "Loan repaid.")), Money, T);
            DrawWindows();
            DrawChat();
            DrawTooltip();
            // A button, switch or choice was used.
            if (GUI.changed) sounds.Play(SoundId.Click);

            HandleMapClick(Event.current);
        }

        private const int MostTownsInPanel = 3;

        /// <summary>
        /// The panel scrolls up and down only. Its contents are held to its width, so that long
        /// lines wrap and nothing is pushed out to the side.
        /// </summary>
        private void BeginPanel()
        {
            GUILayout.BeginArea(Panel, GUI.skin.box);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            // Room is left for the box's edges and the scrollbar.
            GUILayout.BeginVertical(GUILayout.Width(Panel.width - 30f));
        }

        private static void EndPanel()
        {
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private static GUIStyle wrappingButton;

        /// <summary>For a button whose words may not fit on one line of the panel.</summary>
        private static bool LongButton(string words)
        {
            if (wrappingButton == null) wrappingButton = new GUIStyle(GUI.skin.button) { wordWrap = true };
            return GUILayout.Button(words, wrappingButton);
        }

        private void PickTool(Tool picked)
        {
            if (picked != tool)
            {
                tool = picked;
                placing = null;
                busFrom = null;
                truckFrom = null;
                ResetTrainPanel();
                ResetOrdersPanel();
                ResetTransportPanel();
                drag.Clear();
                ResetLandTools();
                joinFrom = null;
                message = T(TransportHint(tool) ?? (tool == Tool.JoinStations ? "Click a station, then the one it is to be part of."
                    : tool == Tool.Aqueduct ? "Drag from a slope on one side to the slope facing it."
                    : tool == Tool.Stop || tool == Tool.TruckStop ? "Click straight road, or the ground beside a road for a bay."
                    : tool == Tool.Bus ? "Click the first stop." : tool == Tool.Rail ? "Drag to lay track." : tool == Tool.Curve ? "Drag ahead and to one side."
                    : tool == Tool.Station ? "Drag along the platforms." : tool == Tool.Depot ? "Click next to a track end."
                    : tool == Tool.Signal ? "Click to place or turn a signal. Drag along track for a line of them."
                    : tool == Tool.Waypoint ? "Click straight road or track."
                    : tool == Tool.OneWay ? "Click straight road. Click again to turn it, then to make it two-way."
                    : tool == Tool.Convert ? "Drag over the rail to convert."
                    : tool == Tool.Orders ? "Click a bus or truck, or pick one from the list."
                    : tool == Tool.RoadBridge || tool == Tool.RailBridge ? "Drag from one end to the other."
                    : tool == Tool.RoadTunnel || tool == Tool.RailTunnel ? "Click a slope going into a hill."
                    : tool == Tool.Query ? "Click a tile to see what it is."
                    : tool == Tool.Truck ? "Click the truck stop to load at." : LandHint));
            }
        }

        private void HandleMapClick(Event e)
        {
            if (e.button != 0) return;
            if (tool == Tool.Query && placing == null)
            {
                if (e.type == EventType.MouseDown && !OverUi(e.mousePosition) && TileUnder(e.mousePosition, out var asked)) OpenInfo(Subject.Tile, asked);
                return;
            }
            if (LooksAtThings)
            {
                if (e.type == EventType.MouseDown && !OverUi(e.mousePosition)) OpenAt(e.mousePosition);
                return;
            }
            if (AreaTool)
            {
                HandleAreaDrag(e);
                return;
            }
            if (placing == null && (tool == Tool.Rail || tool == Tool.Station || tool == Tool.Curve || tool == Tool.RoadBridge || tool == Tool.RailBridge || tool == Tool.Convert
                || tool == Tool.Signal || tool == Tool.Aqueduct))
            {
                HandleDrag(e);
                return;
            }

            if (placing != null)
            {
                if (e.type == EventType.MouseDown && !OverUi(e.mousePosition) && TileUnder(e.mousePosition, out var spot)) Place(spot);
                return;
            }

            bool down = e.type == EventType.MouseDown;
            bool dragged = e.type == EventType.MouseDrag;
            if ((!down && !dragged) || tool == Tool.Look || OverUi(e.mousePosition)) return;
            if (dragged && tool != Tool.Road && tool != Tool.Remove && tool != Tool.Tramway && tool != Tool.Canal && tool != Tool.Water && tool != Tool.House) return;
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

            if (tool == Tool.RoadTunnel || tool == Tool.RailTunnel)
            {
                var sound = tool == Tool.RailTunnel ? SoundId.BuildRail : SoundId.Build;
                Do(new BuildTunnelCommand(tile, tool == Tool.RoadTunnel, railType), bored =>
                {
                    PlayResult(bored, sound);
                    message = bored.Error ?? "";
                    if (bored.Ok) DrawSpan(tile);
                });
                return;
            }

            if (ApplyTransport(tile)) return;

            Command command;
            var changed = new List<TileCoord> { tile };
            if (tool == Tool.Road) command = new BuildRoadCommand(tile);
            else if (tool == Tool.Water) command = new EditWaterCommand(tile, true);
            else if (tool == Tool.House) command = new EditHouseCommand(tile);
            else if (tool == Tool.Industry) command = new EditIndustryCommand(editorIndustry, tile);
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
                var removal = TransportRemoval(tile);
                if (simulation.StopAt(tile) != null || simulation.TruckStopAt(tile) != null) command = new RemoveStopCommand(tile);
                else if (station != null) command = new RemoveStationTileCommand(tile);
                else if (removal != null) command = removal;
                else if (simulation.Editing && type == TileType.Water) command = new EditWaterCommand(tile, false);
                else if (simulation.Editing && type == TileType.Industry)
                {
                    var industry = simulation.Cargo.At(tile);
                    if (industry != null) changed.AddRange(industry.Cells);
                    command = new EditRemoveIndustryCommand(tile);
                }
                else if (type == TileType.House) command = new DemolishHouseCommand(tile);
                else if (type == TileType.OwnedLand) command = new SellLandCommand(tile);
                else if (type == TileType.Headquarters)
                {
                    message = "A headquarters can only be moved.";
                    return;
                }
                else if (type == TileType.Road || type == TileType.RoadDepot) command = new RemoveRoadCommand(tile);
                else command = new RemoveRailCommand(tile);
            }
            else if (tool == Tool.Stop) command = new BuildStopCommand(tile, SideClicked(tile));
            else if (tool == Tool.TruckStop) command = new BuildTruckStopCommand(tile, SideClicked(tile));
            else if (tool == Tool.JoinStations)
            {
                PickStationToJoin(tile);
                return;
            }
            else if (tool == Tool.RoadDepot) command = new BuildRoadDepotCommand(tile);
            else if (tool == Tool.Truck)
            {
                PickTruckStop(tile);
                return;
            }
            else if (tool == Tool.Depot) command = new BuildRailDepotCommand(tile, railType);
            else if (tool == Tool.OneWay) command = new ToggleOneWayCommand(tile);
            else if (tool == Tool.Waypoint)
            {
                if (simulation.Map[tile] == TileType.Road) command = new BuildRoadWaypointCommand(tile);
                else command = new BuildRailWaypointCommand(tile);
            }
            else if (tool == Tool.Orders)
            {
                ClickWithOrdersTool(tile);
                return;
            }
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
                    Do(new BuyBusCommand(busFrom.Tile, stop.Tile, busModel), bought =>
                    {
                        PlayResult(bought, SoundId.Click);
                        message = bought.Error ?? "Bus bought.";
                    });
                    busFrom = null;
                }
                return;
            }

            // Dragging over what is already built is not worth a complaint.
            bool clicked = Event.current.type == EventType.MouseDown;
            var done = BuildSound();
            bool clearing = tool == Tool.Remove;
            Do(command, result =>
            {
                if (result.Ok && clearing) world.ClearedAway(tile);
                message = result.Error ?? "";
                if (result.Ok || clicked) PlayResult(result, done);
                if (result.Ok) world.Refresh();
                foreach (var t in changed) world.DrawAround(t);
            });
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
                // The drag is cleared below, so what is done later needs its own copy.
                var tiles = new List<TileCoord>(drag);
                var used = tool;
                TileCoord first = tiles[0], last = tiles[tiles.Count - 1];
                Command command;
                if (used == Tool.Rail) command = new BuildRailLineCommand(tiles, railType);
                else if (used == Tool.Curve) command = new BuildCurveByDragCommand(tiles, railType);
                else if (used == Tool.Station) command = new BuildRailStationCommand(first, last, railType);
                else if (used == Tool.Convert) command = new ConvertRailCommand(first, last, railType);
                else if (used == Tool.Signal) command = tiles.Count > 1 ? (Command)new BuildSignalLineCommand(tiles, signalType) : new BuildSignalCommand(first, signalType);
                else if (used == Tool.Aqueduct) command = new BuildAqueductCommand(first, last);
                else command = new BuildBridgeCommand(first, last, used == Tool.RoadBridge, bridgeKind, railType);
                var sound = BuildSound();
                Do(command, result =>
                {
                    message = result.Error ?? "";
                    PlayResult(result, sound);
                    if (result.Ok && (used == Tool.RoadBridge || used == Tool.RailBridge || used == Tool.Aqueduct)) DrawSpan(first);
                    foreach (var t in tiles) world.DrawAround(t);
                    // A curve covers tiles the mouse never crossed.
                    if (used == Tool.Curve && result.Ok)
                    {
                        foreach (var leg in simulation.Curves[simulation.Curves.Count - 1].Legs) world.DrawAround(leg.Tile);
                    }
                    if (used == Tool.Station && result.Ok)
                    {
                        foreach (var station in simulation.RailStations)
                        {
                            foreach (var t in station.Tiles) world.DrawTile(t);
                        }
                    }
                });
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
            Do(new ChangeHeightCommand(x, y, tool == Tool.Raise ? 1 : -1), result =>
            {
                message = result.Error ?? "";
                PlayResult(result, SoundId.Build);
                if (!result.Ok) return;

                // Neighbouring corners may have moved too, no further out than the land is high.
                int reach = simulation.Map.CornerHeight(x, y) + 2;
                for (int dy = -reach; dy < reach; dy++)
                {
                    for (int dx = -reach; dx < reach; dx++)
                    {
                        var near = new TileCoord(x + dx, y + dy);
                        if (simulation.Map.Contains(near)) world.DrawTile(near);
                    }
                }
            });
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
