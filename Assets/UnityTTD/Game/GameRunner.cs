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
            GUILayout.BeginArea(new Rect(10, 10, 260, 220), GUI.skin.box);
            GUILayout.Label($"Money: {simulation.Company.Money:N0}");
            GUILayout.Label($"Bus: {simulation.Bus.Passengers} / {simulation.Settings.busCapacity} passengers");
            foreach (var stop in simulation.Stops)
            {
                GUILayout.Label($"{stop.Town.Name}: {stop.Waiting} waiting");
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Pause")) speed = 0f;
            if (GUILayout.Button("1x")) speed = 1f;
            if (GUILayout.Button("4x")) speed = 4f;
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Restart")) NewGame();
            GUILayout.Label("Right-drag: turn. Scroll: zoom. WASD: move.");
            GUILayout.EndArea();
        }
    }
}
