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
        private enum Tool { Look, Road, Remove, Stop, Bus, Rail, Station, Signal, Depot, Train, TruckStop, Truck, RoadDepot, Curve, Raise, Lower, RoadBridge, RailBridge, RoadTunnel, RailTunnel, Waypoint, OneWay, Convert, Orders, Tramway, TramDepot, Tram, Canal, Lock, Dock, ShipDepot, Buoy, Ship, Airport, Aircraft, Level, Trees, BuyLand, Sign, Headquarters, Query, JoinStations, Aqueduct, Demolish, Water, House, Industry }
        private static readonly string[] ToolNames = { "Look", "Road", "Remove", "Bus stop", "Bus", "Rail", "Station", "Signal", "Rail depot", "Train", "Truck stop", "Truck", "Road depot", "Curve", "Raise land", "Lower land", "Road bridge", "Rail bridge", "Road tunnel", "Rail tunnel", "Waypoint", "One-way", "Convert rail", "Orders", "Tramway", "Tram depot", "Tram", "Canal", "Lock", "Dock", "Ship depot", "Buoy", "Ship", "Airport", "Aircraft", "Level land", "Plant trees", "Buy land", "Sign", "HQ, colour", "Query", "Join stations", "Aqueduct", "Demolish", "Water", "House", "Industry" };
        /// <summary>The last tools belong to the scenario editor alone.</summary>
        private const int PlayTools = (int)Tool.Water;
        private Tool tool;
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
            LoadKeys();
            LoadSee();
            StartDiagnostics();
            ApplyLanguageAndCurrency();
            music = new MusicPlayer(gameObject, sounds.Options);
            NewGame();
            if (StartSelfTest()) return;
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
            // A game that was chosen starts with nothing built; the demo keeps its bus.
            settings.emptyStart = picked != null;

            Begin(new Simulation(settings, content, heightmap));
            message = contentProblem;
        }

        /// <summary>Puts a new or loaded game on screen in place of the current one.</summary>
        private void Begin(Simulation game, bool keepView = false)
        {
            RecordScore();
            CancelMapShot();
            if (world != null) Destroy(world.gameObject);

            underground = underground && keepView;
            simulation = game;
            timings.Clear();
            simulation.Timings = timings;
            simulation.Paid = NoteSum;
            // Someone only watching sees the first company's numbers.
            localCompany = Math.Max(0, session?.Company ?? 0);
            watcher = new SoundWatcher(simulation, localCompany) { InView = InEarshot };
            world = new GameObject("World").AddComponent<WorldView>();
            world.transform.SetParent(transform);
            world.Build(simulation);
            world.Show(see);
            menu = null;
            // A shared game that catches up keeps what the player had open.
            if (!keepView)
            {
                ShowOnlyBar(game.Editing ? Bar.Editor : Bar.None);
                tool = Tool.Look;
                CloseWindows(w => w.Kind == Window.Editor || w.Kind == Window.Goals);
            }
            previewKey = "";
            // What is still being priced belongs to the game that is gone.
            pricing = null;
            spareMap = null;
            points.Clear();
            shownReach = null;
            finalScored = 0;
            ResetLandTools();
            pending = 0f;
            busFrom = null;
            truckFrom = null;
            ResetWindows();
            autosave.Reset();
            ResetTransportPanel();
            drag.Clear();
            paintFrom = null;
            message = "";

            var camera = Camera.main;
            if (camera == null)
            {
                camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            }
            var orbit = camera.GetComponent<OrbitCamera>();
            if (orbit == null) orbit = camera.gameObject.AddComponent<OrbitCamera>();
            ApplyCameraOptions(orbit);
            orbit.OverInterface = at => screen == Screens.None && OverUi(at / uiScale);
            if (FindAnyObjectByType<AudioListener>() == null) camera.gameObject.AddComponent<AudioListener>();
            var size = simulation.Map;
            var middle = new Vector3(size.Width / 2f, 0f, size.Height / 2f);
            if (!keepView)
            {
                // A large map opens close up, and can be left until all of it is in sight.
                if (world.Streamed) orbit.Frame(middle, 64f, Mathf.Max(size.Width, size.Height) * 1.6f);
                else orbit.Frame(middle, Mathf.Max(size.Width, size.Height));
            }
            camera.farClipPlane = Mathf.Max(2000f, Mathf.Max(size.Width, size.Height) * 3f);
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
            TickDiagnostics();
            PollNetwork();
            PollDownload();
            if (Hosting != null && Hosting.Paused) pending = 0f;
            else if (Running && !TakingMapShot && !frozen) pending += Mathf.Min(Time.deltaTime, GameSpeed.LongestFrame) * (inGame ? speed : 1f);
            long stepping = FrameTimings.Now;
            while (pending >= Simulation.StepSeconds)
            {
                // A host steps the game for everyone; a player who has joined waits to be told.
                if (Hosting != null) Hosting.Step();
                else if (!Joined) simulation.Step();
                pending -= Simulation.StepSeconds;
                // A game too heavy for the speed asked for runs slower, and the screen stays usable.
                if (FrameTimings.Since(stepping) > GameSpeed.StepMilliseconds) pending %= Simulation.StepSeconds;
            }
            world.ShowCompanyColour(MyCompany.Colour, MyCompany.SecondColour);
            world.ShowEffects = playerOptions.effects;
            world.Still = speed <= 0f || Hosting != null && Hosting.Paused;
            var orbit = Camera.main != null ? Camera.main.GetComponent<OrbitCamera>() : null;
            long drawing = FrameTimings.Now;
            // While a picture of the whole map is being taken, it has the say in what is drawn.
            if (orbit != null && !TakingMapShot) world.Stream(orbit.Target, orbit.Distance, false, ExtraLooks());
            MakeAwaitedMap();
            UpdateUnderground(orbit);
            world.Refresh();
            TickMapShot();
            UpdateVehicleViews();
            timings.Gather(Timing.World, FrameTimings.Since(drawing));
            CheckFinalYear();
            PlayGameSounds();
            ShowYearEndFinances();
            if (!frozen) TickAutosave();
            music.Update(sounds.Options.music, sounds.Options.musicVolume);
        }

        private void OnGUI()
        {
            long started = FrameTimings.Now;
            DrawInterface();
            timings.Gather(Timing.Interface, FrameTimings.Since(started));
        }

        private void DrawInterface()
        {
            // A picture of the map alone has nothing drawn over it.
            if (hidePanels)
            {
                HidePlan();
                return;
            }
            if (server != null) return;
            UseSkin();
            if (report != null)
            {
                HidePlan();
                DrawReport();
                return;
            }
            pointerAt = Event.current.mousePosition;
            HandleReportKey(Event.current);
            var shown = screen;
            if (screen == Screens.None) CloseMenuOnClick(Event.current);
            HandleEscape(Event.current);
            // Drawing another screen's controls in the same event upsets IMGUI's layout.
            if (screen != shown) return;
            if (screen != Screens.None)
            {
                HidePlan();
                DrawMenu();
                return;
            }

            FitInterface();
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
            HandleShortcuts(Event.current);
            GUI.changed = false;
            StartTooltips();
            SyncToolWindows();
            // What lies on the map goes under the bars and windows.
            if (!simulation.Editing)
            {
                if (playerOptions.cargoLabels) DrawTransportLabels();
                DrawCargoLabels();
                DrawMainFlows();
                DrawMapSigns();
                DrawSums();
                DrawLoading();
            }
            DrawToolbar();
            DrawStatusBar();
            DrawPlan();
            if (!simulation.Editing)
            {
                // The measure first, as the price goes under it.
                DrawMeasure();
                DrawPreview();
                DrawChat();
            }
            NoteTooltip();
            DrawFrameCounter();
            DrawWindows();
            DrawPaper();
            SendWaiting();
            DrawCarried();
            DrawMenuList();
            DrawMapShotProgress();
            DrawTooltip();
            // A button, switch or choice was used.
            if (GUI.changed) sounds.Play(SoundId.Click);

            HandleMapClick(Event.current);
            GUI.matrix = matrix;
        }

        private static GUIStyle wrappingButton;

        /// <summary>For a button whose words may not fit on one line.</summary>
        private static bool LongButton(string words)
        {
            if (wrappingButton == null) wrappingButton = new GUIStyle(GUI.skin.button) { wordWrap = true };
            return GUILayout.Button(words, wrappingButton);
        }

        private void PickTool(Tool picked)
        {
            railLock = roadLock = DragLock.None;
            byPoints = curvedRail = false;
            if (picked != tool) removeOn = false;
            // A newly loaded game may be from before the chosen kind of rail.
            if (!simulation.Available(railType)) railType = RailType.Rail;
            if (picked != tool)
            {
                tool = picked;
                OpenBarOf(picked);
                placing = null;
                busFrom = null;
                truckFrom = null;
                    ResetOrdersPanel();
                ResetTransportPanel();
                drag.Clear();
                ResetLandTools();
                joinFrom = null;
                message = T(TransportHint(tool) ?? (tool == Tool.JoinStations ? "Click a station, then the one it is to be part of."
                    : tool == Tool.Aqueduct ? "Drag from a slope on one side to the slope facing it."
                    : tool == Tool.Stop || tool == Tool.TruckStop ? "Click straight road, or the ground beside a road for a bay."
                    : tool == Tool.Bus ? "Click the first stop." : tool == Tool.Rail ? "Drag to lay track." : tool == Tool.Curve ? "Drag to where it should end. Right click turns it the other way."
                    : tool == Tool.Station ? "Drag along the platforms." : tool == Tool.Depot ? "Click next to a track end."
                    : tool == Tool.Signal ? "Click to place or turn a signal. Drag along track for a line of them."
                    : tool == Tool.Waypoint ? "Click straight road or track. Drag across tracks side by side."
                    : tool == Tool.OneWay ? "Click straight road. Click again to turn it, then to make it two-way."
                    : tool == Tool.Convert ? "Drag over the rail to convert."
                    : tool == Tool.Orders ? "Click a bus or truck, or pick one from the list."
                    : tool == Tool.RoadBridge || tool == Tool.RailBridge || IsTunnelTool(tool) && shaped ? "Drag from one end to the other."
                    : tool == Tool.RoadTunnel || tool == Tool.RailTunnel ? "Click a slope going into a hill."
                    : tool == Tool.Query ? "Click a tile to see what it is."
                    : tool == Tool.Truck ? "Click the truck stop to load at." : LandHint));
            }
        }

        /// <summary>Where the right button went down on the map, and whether it has stayed there.</summary>
        private Vector2 rightDown;
        private bool rightStill;

        /// <summary>
        /// A short right click puts the tool away; holding and dragging moves the map, as before.
        /// While something is being dragged out, it gives up only that.
        /// </summary>
        private void HandleRightClick(Event e)
        {
            const float slack = 5f;
            if (e.type == EventType.MouseDown)
            {
                rightStill = !OverUi(e.mousePosition);
                rightDown = e.mousePosition;
                // While a point is held, the right button bends its stretch instead of removing it.
                if (ByPoints && movingPoint >= 0 && movingPoint < points.Count)
                {
                    FlipHeldPoint();
                    rightStill = false;
                    e.Use();
                    return;
                }
                // While a curve is being dragged out, the right button turns it the other way round.
                if (tool == Tool.Curve && drag.Count > 0)
                {
                    curveFlip = !curveFlip;
                    rightStill = false;
                    e.Use();
                    return;
                }
                if (!rightStill || drag.Count == 0 && !areaStart.HasValue) return;
                drag.Clear();
                ResetLandTools();
                rightStill = false;
            }
            else if (e.type == EventType.MouseDrag)
            {
                if ((e.mousePosition - rightDown).sqrMagnitude > slack * slack) rightStill = false;
            }
            else if (e.rawType == EventType.MouseUp && rightStill)
            {
                rightStill = false;
                if ((e.mousePosition - rightDown).sqrMagnitude > slack * slack) return;
                // On a point it takes that away, and the tool stays.
                if (RemovePointAt(e.mousePosition) || FlipStretchAt(e.mousePosition)) return;
                if (tool == Tool.Look && placing == null && !cloning.HasValue) return;
                // The toolbar stays open.
                PickTool(Tool.Look);
                placing = null;
                cloning = null;
                message = "";
            }
        }

        private void HandleMapClick(Event e)
        {
            if (e.button == 1) HandleRightClick(e);
            if (ByPoints && placing == null && e.type == EventType.KeyDown) HandlePoints(e);
            if (e.button != 0) return;
            if (e.rawType == EventType.MouseUp) paintFrom = null;
            if (ByPoints && placing == null)
            {
                HandlePoints(e);
                return;
            }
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
                || tool == Tool.Signal || tool == Tool.Aqueduct || tool == Tool.Waypoint || IsTunnelTool(tool) && shaped
                || tool == Tool.Road || tool == Tool.Tramway))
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
            if (dragged && tool != Tool.Remove && tool != Tool.Canal && tool != Tool.Water && tool != Tool.House) return;
            if (!TileUnder(e.mousePosition, out var tile, out var fromCentre) || (dragged && tile.Equals(lastTile))) return;
            // While dragging, ignore the edges of tiles, so a diagonal drag does not catch the corners.
            if (dragged && fromCentre > 0.4f) return;

            if (dragged)
            {
                paintTo = tile;
                // A fast drag skips tiles, so fill in the line from the last one.
                var step = lastTile;
                while (!step.Equals(tile))
                {
                    int dx = Math.Sign(tile.X - step.X), dy = Math.Sign(tile.Y - step.Y);
                    step = step.Offset(dx, dy);
                    dragAlong = dy == 0 ? TrackPieces.WestEast : dx == 0 ? TrackPieces.SouthNorth : TrackPieces.None;
                    Apply(step);
                }
                dragAlong = TrackPieces.None;
                lastTile = tile;
                return;
            }
            lastTile = tile;
            if (tool == Tool.Remove || tool == Tool.Canal) paintFrom = paintTo = tile;

            Apply(tile);
        }

        private void Apply(TileCoord tile)
        {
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

            if (IsTunnelTool(tool) && !shaped)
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

            if (!Removing && ApplyTransport(tile)) return;

            Command command;
            var changed = new List<TileCoord> { tile };
            // As in OpenTTD, the Remove button, or Ctrl with the road tool, takes away instead.
            bool removing = tool == Tool.Remove || Removing || tool == Tool.Road && CtrlHeld;
            if (removing)
            {
                changed.AddRange(TilesRemovedWith(tile));
                command = RemovalAt(tile);
            }
            else if (tool == Tool.Road) command = new BuildRoadCommand(tile);
            else if (tool == Tool.Water) command = new EditWaterCommand(tile, true);
            else if (tool == Tool.House) command = new EditHouseCommand(tile);
            else if (tool == Tool.Industry) command = new EditIndustryCommand(editorIndustry, tile);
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
            else if (tool == Tool.Depot) command = new BuildRailDepotCommand(tile, railType, depotDoor < 0 ? (Side?)null : (Side)depotDoor);
            else if (tool == Tool.OneWay) command = new ToggleOneWayCommand(tile);
            else if (tool == Tool.Orders)
            {
                ClickWithOrdersTool(tile);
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
            bool clicked = Event.current.type == EventType.MouseDown || Event.current.type == EventType.MouseUp;
            var done = removing ? SoundId.Demolish : BuildSound();
            bool clearing = removing;
            // With Ctrl, a new stop is then joined to a station that need not touch it.
            bool joinLater = CtrlHeld && (tool == Tool.Stop || tool == Tool.TruckStop);
            Do(command, result =>
            {
                if (result.Ok && clearing) world.ClearedAway(tile);
                message = result.Error ?? "";
                if (result.Ok || clicked) PlayResult(result, done);
                if (result.Ok) world.Refresh();
                foreach (var t in changed) world.DrawAround(t);
                if (result.Ok && joinLater) JoinDistant(tile);
            });
        }

        /// <summary>The straight piece that runs the way a drag is going, while one is being applied.</summary>
        private TrackPieces dragAlong;

        /// <summary>
        /// What the Remove tool takes from a tile: of several pieces of track, the one the drag
        /// runs along or else the nearest to the mouse, and otherwise whatever is on top.
        /// </summary>
        private Command RemovalAt(TileCoord tile)
        {
            var pieces = simulation.Map.TrackAt(tile);
            if (Track.Count(pieces) < 2) return new ClearTileCommand(tile);
            var piece = (pieces & dragAlong) != 0 ? dragAlong : Track.Nearest(pieces, lastHit.x - tile.X, lastHit.z - tile.Y);
            return new RemoveRailPieceCommand(tile, piece);
        }

        /// <summary>Tiles besides this one that change look when what is on it goes.</summary>
        private IEnumerable<TileCoord> TilesRemovedWith(TileCoord tile)
        {
            // A wide curve comes up whole. No other curve changes, however many the map has.
            foreach (var curve in simulation.Curves)
            {
                bool here = false;
                foreach (var leg in curve.Legs) here |= leg.Tile.Equals(tile);
                if (!here) continue;
                foreach (var leg in curve.Legs) yield return leg.Tile;
            }
            var station = simulation.RailStationAt(tile);
            if (station != null)
            {
                foreach (var part in station.Tiles) yield return part;
            }
            var span = simulation.Map.SpanAt(tile);
            if (span != null)
            {
                foreach (var between in span.Between()) yield return between;
                yield return span.Other(tile);
            }
        }

        private Command WaypointCommand(TileCoord first, TileCoord last) =>
            simulation.Map[first] == TileType.Road ? new BuildRoadWaypointCommand(first)
                : first.Equals(last) ? new BuildRailWaypointCommand(first)
                : (Command)new BuildRailWaypointLineCommand(first, last);

        /// <summary>Track and platforms are built from where the button went down to where it came up.</summary>
        private void HandleDrag(Event e)
        {
            if (e.type == EventType.MouseDown)
            {
                drag.Clear();
                curveFlip = false;
                // A click on a bridge replaces it with the kind chosen.
                if (!OverUi(e.mousePosition) && BridgeUnder(e.mousePosition) is Span old)
                {
                    Do(new BuildBridgeCommand(old.A, old.B, old.Road, bridgeKind, railType), result =>
                    {
                        message = result.Error ?? "";
                        PlayResult(result, SoundId.Build);
                        if (result.Ok) DrawSpan(old.A);
                    });
                    return;
                }
                if (!OverUi(e.mousePosition) && TileUnder(e.mousePosition, out var start))
                {
                    drag.Add(start);
                }
            }
            else if (e.type == EventType.MouseDrag && drag.Count > 0)
            {
                if (tool == Tool.Road || tool == Tool.Tramway)
                {
                    // The road runs straight to wherever the mouse is, so every part of a tile counts.
                    if (TileUnder(e.mousePosition, out var on)) ExtendRoadDrag(on);
                }
                else if (TileUnder(e.mousePosition, out var tile)) ExtendDrag(tile);
            }
            else if (e.type == EventType.MouseUp && drag.Count > 0)
            {
                // The drag is cleared below, so what is done later needs its own copy.
                var tiles = new List<TileCoord>(drag);
                var used = tool;
                TileCoord first = tiles[0], last = tiles[tiles.Count - 1];
                drag.Clear();
                bool takes = TakesAway(e.control || e.command);
                if (takes)
                {
                    RemoveDrag(tiles, used);
                    return;
                }
                if (used == Tool.Road && !LevelFirst(tiles, RailHeld(tiles))) return;
                if (used == Tool.Road || used == Tool.Tramway)
                {
                    BuildRoadDrag(RoadTiles(tiles), used == Tool.Tramway);
                    return;
                }
                if (used == Tool.Rail && !LevelFirst(tiles, RailHeld(tiles))) return;
                if (used == Tool.Rail)
                {
                    var run = RailPieces(tiles);
                    var laid = BuildSound();
                    Do(new BuildRailRunCommand(run, railType), result =>
                    {
                        message = result.Error ?? "";
                        PlayResult(result, laid);
                        foreach (var piece in run) world.DrawAround(piece.Tile);
                    });
                    return;
                }
                if (used == Tool.Station)
                {
                    var (from, to, _) = StationCorners(first, last);
                    tiles = new List<TileCoord>(Between(from, to));
                }
                bool joinLater = used == Tool.Station && (e.control || e.command);
                Command command;
                if (used == Tool.Curve) command = new BuildCurveByDragCommand(tiles, railType, curveFlip);
                else if (used == Tool.Station)
                {
                    var (from, to, axis) = StationCorners(first, last);
                    command = new BuildRailStationCommand(from, to, railType, underground, axis);
                }
                else if (used == Tool.Convert) command = new ConvertRailCommand(first, last, railType);
                else if (used == Tool.Signal) command = tiles.Count > 1 ? (Command)new BuildSignalLineCommand(tiles, signalType, signalLook, signalSpacing)
                    : new BuildSignalCommand(first, signalType, SideClicked(first), signalLook);
                else if (used == Tool.Aqueduct) command = new BuildAqueductCommand(first, last);
                else if (used == Tool.Waypoint) command = WaypointCommand(first, last);
                else if (shaped && IsRoadSpanTool(used))
                {
                    var top = simulation.TopFreeRoad(first);
                    if (tiles.Count == 1 && e.control && top != null) command = new RemoveFreeRoadCommand(first, top.Piece, top.HeightA, top.HeightB);
                    else command = new BuildFreeRoadCommand(tiles, Climb);
                }
                else if (shaped && (used == Tool.RailBridge || used == Tool.RailTunnel))
                {
                    // With Ctrl, a click lifts the highest such piece on a tile.
                    var top = simulation.TopFreeTrack(first);
                    if (tiles.Count == 1 && e.control && top != null) command = new RemoveFreeTrackCommand(first, top.Piece, top.HeightA, top.HeightB);
                    else command = new BuildFreeTrackCommand(tiles, Climb, railType);
                }
                else command = new BuildBridgeCommand(first, last, used == Tool.RoadBridge, bridgeKind, railType);
                var sound = BuildSound();
                var drawn = used == Tool.Curve ? simulation.PlanCurveByDrag(tiles, out _, curveFlip) : null;
                Do(command, result =>
                {
                    message = result.Error ?? "";
                    PlayResult(result, sound);
                    bool straight = !(shaped && IsSpanTool(used));
                    if (result.Ok && straight && (used == Tool.RoadBridge || used == Tool.RailBridge || used == Tool.Aqueduct)) DrawSpan(first);
                    foreach (var t in tiles) world.DrawAround(t);
                    // A curve covers tiles the mouse never crossed.
                    if (used == Tool.Curve && result.Ok && drawn != null)
                    {
                        foreach (var leg in drawn.Legs) world.DrawAround(leg.Tile);
                    }
                    if (used == Tool.Station && result.Ok)
                    {
                        foreach (var station in simulation.RailStations)
                        {
                            foreach (var t in station.Tiles) world.DrawTile(t);
                        }
                    }
                    if (result.Ok && joinLater) JoinDistant(first);
                });
            }
        }

        /// <summary>Takes away what the chosen tool would have built along a drag.</summary>
        private void RemoveDrag(List<TileCoord> tiles, Tool used)
        {
            if (used == Tool.Rail && RailHeld(tiles) != DragLock.None)
            {
                foreach (var piece in RailPieces(tiles))
                {
                    if (!simulation.Map.Contains(piece.Tile) || (simulation.Map.TrackAt(piece.Tile) & piece.Piece) == 0) continue;
                    TakeAway(piece.Tile, new RemoveRailPieceCommand(piece.Tile, piece.Piece));
                }
                return;
            }
            if (used == Tool.Rail || used == Tool.Signal)
            {
                RemoveAlong(tiles, used == Tool.Signal);
                return;
            }
            if (used == Tool.Station) tiles = new List<TileCoord>(Between(tiles[0], tiles[tiles.Count - 1]));
            else if (used == Tool.Road || used == Tool.Tramway) tiles = RoadTiles(tiles);
            foreach (var tile in tiles) TakeAway(tile, RemovalAt(tile));
        }

        private void TakeAway(TileCoord tile, Command command)
        {
            var changed = new List<TileCoord>(TilesRemovedWith(tile)) { tile };
            Do(command, result =>
            {
                message = result.Error ?? "";
                PlayResult(result, SoundId.Demolish);
                if (result.Ok)
                {
                    world.ClearedAway(tile);
                    world.Refresh();
                }
                foreach (var t in changed) world.DrawAround(t);
            });
        }

        private void BuildRoadDrag(List<TileCoord> tiles, bool tram)
        {
            // One tile is a click, with all that goes with one.
            if (tiles.Count == 1)
            {
                Apply(tiles[0]);
                return;
            }
            var sound = BuildSound();
            Do(new BuildRoadLineCommand(tiles, tram), result =>
            {
                message = result.Error ?? "";
                PlayResult(result, sound);
                if (result.Ok) world.Refresh();
                foreach (var tile in tiles) world.DrawAround(tile);
            });
        }

        /// <summary>Like <see cref="ExtendDrag"/>, but stepping diagonally where that is shorter.</summary>
        private void ExtendRoadDrag(TileCoord tile)
        {
            var at = drag[drag.Count - 1];
            while (!at.Equals(tile))
            {
                at = at.Offset(Math.Sign(tile.X - at.X), Math.Sign(tile.Y - at.Y));
                // Going back over the drag shortens it.
                if (drag.Count > 1 && drag[drag.Count - 2].Equals(at)) drag.RemoveAt(drag.Count - 1);
                else drag.Add(at);
            }
        }

        private static bool CtrlHeld => Event.current != null && (Event.current.control || Event.current.command);

        /// <summary>Takes up the track, or only the signals, along a stretch dragged with Ctrl.</summary>
        private void RemoveAlong(List<TileCoord> tiles, bool signalsOnly)
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                if (signalsOnly && !simulation.Signals.ContainsKey(tile)) continue;
                if (simulation.Map.TrackAt(tile) == TrackPieces.None) continue;
                if (tiles.Count > 1)
                {
                    var next = tiles[i + 1 < tiles.Count ? i + 1 : i - 1];
                    dragAlong = next.Y == tile.Y ? TrackPieces.WestEast : TrackPieces.SouthNorth;
                }
                var changed = new List<TileCoord>(TilesRemovedWith(tile)) { tile };
                Do(RemovalAt(tile), result =>
                {
                    message = result.Error ?? "";
                    PlayResult(result, SoundId.Demolish);
                    if (result.Ok) world.Refresh();
                    foreach (var t in changed) world.DrawAround(t);
                });
            }
            dragAlong = TrackPieces.None;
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

        /// <summary>Raises or lowers one corner of the ground.</summary>
        private void ChangeLand(int x, int y, int change)
        {
            Do(new ChangeHeightCommand(x, y, change), result =>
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
            var ray = Camera.main.ScreenPointToRay(new Vector3(point.x * uiScale, Screen.height - point.y * uiScale, 0f));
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
