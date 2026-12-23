using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Starts the game when Play is pressed, in any scene. Everything is created from code,
    /// so there is no scene to set up.
    /// </summary>
    public class GameRunner : MonoBehaviour
    {
        private Simulation simulation;
        private WorldView world;
        private float pending;
        private float speed = 1f;

        private enum Tool { Look, Road, Remove, Stop, Bus, Rail, Station, Train }
        private static readonly string[] ToolNames = { "Look", "Road", "Remove", "Stop", "Bus", "Rail", "Station", "Train" };
        private static readonly Rect Panel = new Rect(10, 10, 300, 400);
        private Tool tool;
        private BusStop busFrom;
        private RailStation trainFrom;
        private TileCoord lastTile;
        private string message = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => new GameObject("UnityTTD").AddComponent<GameRunner>();

        private void Start() => NewGame();

        private void NewGame()
        {
            if (world != null) Destroy(world.gameObject);

            var settings = new GameSettings();
            var file = Resources.Load<TextAsset>("settings");
            if (file != null) JsonUtility.FromJsonOverwrite(file.text, settings);

            simulation = new Simulation(settings);
            world = new GameObject("World").AddComponent<WorldView>();
            world.transform.SetParent(transform);
            world.Build(simulation);
            pending = 0f;
            busFrom = null;
            trainFrom = null;
            message = "";

            var camera = Camera.main;
            if (camera == null)
            {
                camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            }
            var orbit = camera.GetComponent<OrbitCamera>();
            if (orbit == null) orbit = camera.gameObject.AddComponent<OrbitCamera>();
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
            pending += Mathf.Min(Time.deltaTime, 0.1f) * speed;
            while (pending >= Simulation.StepSeconds)
            {
                simulation.Step();
                pending -= Simulation.StepSeconds;
            }
            world.Refresh();
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(Panel, GUI.skin.box);
            GUILayout.Label($"Money: {simulation.Company.Money:N0}   Buses: {simulation.Buses.Count}   Trains: {simulation.Trains.Count}");
            foreach (var town in simulation.Towns)
            {
                int waiting = 0;
                foreach (var stop in simulation.Stops)
                {
                    if (stop.Town == town) waiting += stop.Waiting;
                }
                foreach (var station in simulation.RailStations)
                {
                    if (station.Town == town) waiting += station.Waiting;
                }
                GUILayout.Label($"{town.Name}: {waiting} waiting");
            }

            var picked = (Tool)GUILayout.SelectionGrid((int)tool, ToolNames, 4);
            if (picked != tool)
            {
                tool = picked;
                busFrom = null;
                trainFrom = null;
                message = tool == Tool.Bus ? "Click the first stop." : tool == Tool.Train ? "Click the first station." : "";
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Pause")) speed = 0f;
            if (GUILayout.Button("1x")) speed = 1f;
            if (GUILayout.Button("4x")) speed = 4f;
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Sell newest bus")) message = simulation.SellBus().Error ?? "Bus sold.";
            if (GUILayout.Button("Sell newest train")) message = simulation.SellTrain().Error ?? "Train sold.";
            if (GUILayout.Button("Restart")) NewGame();
            GUILayout.Label(message);
            GUILayout.Label("Right-drag: turn. Scroll: zoom. WASD: move.");
            GUILayout.EndArea();

            HandleMapClick(Event.current);
        }

        private void HandleMapClick(Event e)
        {
            bool down = e.type == EventType.MouseDown;
            bool drag = e.type == EventType.MouseDrag;
            if ((!down && !drag) || e.button != 0 || tool == Tool.Look || Panel.Contains(e.mousePosition)) return;
            if (drag && tool != Tool.Road && tool != Tool.Rail && tool != Tool.Remove) return;
            if (!TileUnder(e.mousePosition, out var tile) || (drag && tile.Equals(lastTile))) return;
            lastTile = tile;

            CommandResult result;
            if (tool == Tool.Road) result = simulation.BuildRoad(tile);
            else if (tool == Tool.Rail) result = simulation.BuildRail(tile);
            else if (tool == Tool.Remove)
            {
                result = simulation.Map[tile] == TileType.Rail ? simulation.RemoveRail(tile) : simulation.RemoveRoad(tile);
            }
            else if (tool == Tool.Stop) result = simulation.BuildStop(tile);
            else if (tool == Tool.Station) result = simulation.BuildRailStation(tile);
            else if (tool == Tool.Train)
            {
                PickTrainStation(tile);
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
                    message = simulation.BuyBus(busFrom, stop).Error ?? "Bus bought.";
                    busFrom = null;
                }
                return;
            }

            message = result.Error ?? "";
            if (result.Ok) world.DrawTileAndNeighbours(tile);
        }

        private void PickTrainStation(TileCoord tile)
        {
            var station = simulation.RailStationAt(tile);
            if (station == null) message = "Click on a train station.";
            else if (trainFrom == null)
            {
                trainFrom = station;
                message = "Now click the second station.";
            }
            else
            {
                message = simulation.BuyTrain(trainFrom, station).Error ?? "Train bought.";
                trainFrom = null;
            }
        }

        /// <summary>The map tile under a point given in IMGUI coordinates (origin top left).</summary>
        private bool TileUnder(Vector2 point, out TileCoord tile)
        {
            var ray = Camera.main.ScreenPointToRay(new Vector3(point.x, Screen.height - point.y, 0f));
            tile = default;
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out var distance)) return false;
            var hit = ray.GetPoint(distance);
            tile = new TileCoord(Mathf.FloorToInt(hit.x), Mathf.FloorToInt(hit.z));
            return simulation.Map.Contains(tile);
        }
    }
}
