using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The start menu, the new game and options screens, and the menu during a game.</summary>
    public partial class GameRunner
    {
        private enum Screens { None, Title, NewGame, Load, Save, Options, Pause, Multiplayer, Rules }

        private Screens screen = Screens.Title;
        /// <summary>False while the game behind the menus is only there to look at.</summary>
        private bool inGame;
        private NewGameChoices choices;
        private string seedText = "";
        private const float MenuWidth = 440f;

        /// <summary>The demo behind the title screen runs; a game of yours waits while a menu is open.</summary>
        private bool Running => !inGame || screen == Screens.None || session != null;

        private void Show(Screens next)
        {
            screen = next;
            drag.Clear();
            var view = Camera.main;
            var orbit = view != null ? view.GetComponent<OrbitCamera>() : null;
            if (orbit != null) orbit.enabled = next == Screens.None;
        }

        /// <summary>Escape opens the menu, and steps back out of it.</summary>
        private void HandleEscape(Event e)
        {
            if (e.type != EventType.KeyDown || e.keyCode != KeyCode.Escape) return;
            e.Use();
            if (screen == Screens.None) Show(Screens.Pause);
            else if (screen == Screens.Pause) Show(Screens.None);
            else if (screen != Screens.Title) Back();
        }

        private void Back()
        {
            if (screen == Screens.Options)
            {
                sounds.SaveOptions();
                SavePlayerOptions();
            }
            // Leaving the screen while still connecting gives up.
            if (screen == Screens.Multiplayer && !inGame) LeaveNetworkGame();
            Show(inGame ? Screens.Pause : Screens.Title);
        }

        private void DrawMenu()
        {
            // Larger on tall screens, so that it stays readable.
            float scale = Mathf.Max(1f, Screen.height / 720f);
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            // Pausing has the most buttons.
            float height = screen == Screens.NewGame ? 620f : screen == Screens.Load || screen == Screens.Save ? 520f : screen == Screens.Pause ? 570f : screen == Screens.Multiplayer || screen == Screens.Rules ? 560f : 540f;
            GUILayout.BeginArea(new Rect((Screen.width / scale - MenuWidth) / 2f, Mathf.Max(0f, (Screen.height / scale - height) / 2f), MenuWidth, height), GUI.skin.box);
            var title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 32, fontStyle = FontStyle.Bold };
            GUILayout.Label(GameInfo.Title, title);
            GUILayout.Space(12f);

            if (screen == Screens.Title) DrawTitle();
            else if (screen == Screens.NewGame) DrawNewGame();
            else if (screen == Screens.Load) DrawLoad();
            else if (screen == Screens.Save) DrawSave();
            else if (screen == Screens.Options) DrawOptions();
            else if (screen == Screens.Multiplayer) DrawMultiplayer();
            else if (screen == Screens.Rules) DrawRules();
            else DrawPause();

            GUILayout.EndArea();
            GUI.matrix = matrix;
        }

        private void DrawTitle()
        {
            if (MenuButton("New game")) OpenNewGame();
            if (MenuButton("Load game")) OpenSaves(Screens.Load);
            if (MenuButton("Multiplayer"))
            {
                networkNote = "";
                Show(Screens.Multiplayer);
            }
            if (MenuButton("Options")) Show(Screens.Options);
            if (MenuButton("Quit")) Quit();
        }

        private void DrawPause()
        {
            if (MenuButton("Resume")) Show(Screens.None);
            if (MenuButton("Save game")) OpenSaves(Screens.Save);
            // Someone who has joined keeps a copy by saving, and leaves before starting another.
            if (!Joined)
            {
                if (MenuButton("Load game")) OpenSaves(Screens.Load);
                if (MenuButton("New game")) OpenNewGame();
                if (MenuButton("Multiplayer")) Show(Screens.Multiplayer);
            }
            if (MenuButton("Game settings")) Show(Screens.Rules);
            if (MenuButton("Options")) Show(Screens.Options);
            if (MenuButton(Joined ? "Leave game" : "Quit to title"))
            {
                LeaveNetworkGame();
                inGame = false;
                NewGame();
                Show(Screens.Title);
            }
            if (MenuButton("Quit")) Quit();
        }

        private void OpenNewGame()
        {
            if (choices == null) choices = NewGameChoices.From(LoadSettings());
            seedText = choices.Seed.ToString();
            Show(Screens.NewGame);
        }

        private void DrawNewGame()
        {
            choices.MapSize = Choice("Map size", choices.MapSize, NewGameChoices.MapSizeNames);
            choices.Terrain = Choice("Terrain", choices.Terrain, NewGameChoices.TerrainNames);
            choices.Industries = Choice("Industries", choices.Industries, NewGameChoices.IndustryNames);
            var years = System.Array.ConvertAll(NewGameChoices.StartYears, y => y.ToString());
            choices.StartYear = Choice("Starting year", choices.StartYear, years);
            choices.Breakdowns = Choice("Vehicle breakdowns", choices.Breakdowns, NewGameChoices.BreakdownNames);

            GUILayout.Label("Map number (the same number makes the same map)");
            GUILayout.BeginHorizontal();
            seedText = GUILayout.TextField(seedText, 9, GUILayout.Height(28f));
            if (GUILayout.Button("Random", GUILayout.Width(100f), GUILayout.Height(28f))) seedText = Random.Range(1, 1000000).ToString();
            GUILayout.EndHorizontal();

            GUILayout.Space(12f);
            if (MenuButton("Start"))
            {
                if (int.TryParse(seedText, out var seed)) choices.Seed = seed;
                LeaveNetworkGame();
                NewGame(choices);
                Play();
            }
            if (MenuButton("Back")) Back();
        }

        /// <summary>Closes the menus on a game that has just been started or loaded.</summary>
        private void Play()
        {
            inGame = true;
            speed = 1f;
            pending = 0f;
            tool = Tool.Look;
            showFinances = false;
            Show(Screens.None);
        }

        private void DrawOptions()
        {
            var options = sounds.Options;
            GUILayout.Label($"Sound volume: {Mathf.RoundToInt(options.volume * 100f)}%");
            float volume = GUILayout.HorizontalSlider(options.volume, 0f, 1f);
            // Let the player hear how loud it now is.
            if (volume != options.volume)
            {
                options.volume = volume;
                sounds.Play(SoundId.Click);
            }
            GUILayout.Space(12f);
            options.buttonsAndBuilding = GUILayout.Toggle(options.buttonsAndBuilding, "Buttons and building");
            options.vehicles = GUILayout.Toggle(options.vehicles, "Vehicles and income");
            options.levelCrossings = GUILayout.Toggle(options.levelCrossings, "Level crossing bells");
            options.news = GUILayout.Toggle(options.news, "News and end of year");
            GUILayout.Space(12f);
            DrawPlayerOptions();
            GUILayout.Space(8f);
            if (MenuButton("Back")) Back();
        }

        private static int Choice(string label, int current, string[] names)
        {
            GUILayout.Label(label);
            return GUILayout.SelectionGrid(current, names, names.Length, GUILayout.Height(28f));
        }

        private bool MenuButton(string text)
        {
            if (!GUILayout.Button(text, GUILayout.Height(40f))) return false;
            sounds.Play(SoundId.Click);
            return true;
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
