using System;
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

        private enum Tool { Look, Road, Remove, Stop, Bus }
        private static readonly string[] ToolNames = { "Look", "Road", "Remove", "Stop", "Bus" };
        private static readonly Rect Panel = new Rect(10, 10, 300, 380);
        private Tool tool;
        private bool showFinances;
        private BusStop busFrom;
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
            GUILayout.Label($"{simulation.Calendar.Date:d MMM yyyy}");
            GUILayout.Label($"Money: {simulation.Company.Money:N0}   Buses: {simulation.Buses.Count}");
            foreach (var town in simulation.Towns)
            {
                int waiting = 0, rating = 0, count = 0;
                foreach (var stop in simulation.Stops)
                {
                    if (stop.Town != town) continue;
                    waiting += stop.Waiting;
                    rating += stop.Rating;
                    count++;
                }
                string liked = count > 0 ? $", rating {rating * 100 / (count * StationRating.Maximum)}%" : "";
                GUILayout.Label($"{town.Name}: {waiting} waiting{liked}");
            }

            var picked = (Tool)GUILayout.Toolbar((int)tool, ToolNames);
            if (picked != tool)
            {
                tool = picked;
                busFrom = null;
                message = tool == Tool.Bus ? "Click the first stop." : "";
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Pause")) speed = 0f;
            if (GUILayout.Button("1x")) speed = 1f;
            if (GUILayout.Button("4x")) speed = 4f;
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Sell newest bus")) message = simulation.SellBus().Error ?? "Bus sold.";
            if (GUILayout.Button(showFinances ? "Hide finances" : "Finances")) showFinances = !showFinances;
            if (GUILayout.Button("Restart")) NewGame();
            GUILayout.Label(message);
            GUILayout.Label("Right-drag: turn. Scroll: zoom. WASD: move.");
            GUILayout.EndArea();

            if (showFinances) message = FinancePanel.Draw(simulation) ?? message;

            HandleMapClick(Event.current);
        }

        private void HandleMapClick(Event e)
        {
            bool down = e.type == EventType.MouseDown;
            bool drag = e.type == EventType.MouseDrag;
            if ((!down && !drag) || e.button != 0 || tool == Tool.Look || Panel.Contains(e.mousePosition)) return;
            if (showFinances && FinancePanel.Area.Contains(e.mousePosition)) return;
            if (drag && tool != Tool.Road && tool != Tool.Remove) return;
            if (!TileUnder(e.mousePosition, out var tile, out var fromCentre) || (drag && tile.Equals(lastTile))) return;
            // While dragging, ignore the edges of tiles, so a diagonal drag does not catch the corners.
            if (drag && fromCentre > 0.4f) return;

            if (drag)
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
            CommandResult result;
            if (tool == Tool.Road) result = simulation.BuildRoad(tile);
            else if (tool == Tool.Remove) result = simulation.RemoveRoad(tile);
            else if (tool == Tool.Stop) result = simulation.BuildStop(tile);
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
            if (result.Ok) world.DrawAround(tile);
        }

        /// <summary>The map tile under a point given in IMGUI coordinates (origin top left).</summary>
        private bool TileUnder(Vector2 point, out TileCoord tile, out float fromCentre)
        {
            fromCentre = 0f;
            var ray = Camera.main.ScreenPointToRay(new Vector3(point.x, Screen.height - point.y, 0f));
            tile = default;
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out var distance)) return false;
            var hit = ray.GetPoint(distance);
            tile = new TileCoord(Mathf.FloorToInt(hit.x), Mathf.FloorToInt(hit.z));
            float dx = hit.x - tile.X - 0.5f, dz = hit.z - tile.Y - 0.5f;
            fromCentre = Mathf.Sqrt(dx * dx + dz * dz);
            return simulation.Map.Contains(tile);
        }
    }
}
