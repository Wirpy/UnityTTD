using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The start menu, the new game and options screens, and the menu during a game.</summary>
    public partial class GameRunner
    {
        private enum Screens { None, Title, NewGame, Load, Save, Options, Pause, Multiplayer, Rules, Scores, Mods }

        private Screens screen = Screens.Title;
        /// <summary>False while the game behind the menus is only there to look at.</summary>
        private bool inGame;
        private NewGameChoices choices;
        private string seedText = "";
        private const float MenuWidth = 440f;
        /// <summary>One column of the new game screen, and the height its two columns need.</summary>
        private const float ColumnWidth = 500f, TwoColumnWidth = 2f * ColumnWidth + 70f, TwoColumnHeight = 940f;
        private bool twoColumns;

        /// <summary>The demo behind the title screen runs; a game of yours waits while a menu is open.</summary>
        private bool Running => (report == null && (!inGame || screen == Screens.None)) || session != null;

        private Vector2 menuScroll;

        private void Show(Screens next)
        {
            sure = 0;
            if (next != screen)
            {
                menuScroll = Vector2.zero;
                ruleFilter = "";
            }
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
            // While a shortcut is being changed, Esc only gives that up.
            if (listening != null) return;
            e.Use();
            // It puts down what is in the hand first, as in OpenTTD.
            if (screen == Screens.None && TakingMapShot) CancelMapShot();
            else if (screen == Screens.None && placing != null)
            {
                placing = null;
                message = "";
            }
            // The line through points goes first, and the tool stays.
            else if (screen == Screens.None && ByPoints && points.Count > 0)
            {
                points.Clear();
                movingPoint = -1;
                message = "";
            }
            else if (screen == Screens.None && playerOptions.openTtdKeys && (tool != Tool.Look || cloning.HasValue))
            {
                PickTool(Tool.Look);
                cloning = null;
            }
            // One window at a time goes before the menu comes up.
            else if (screen == Screens.None && CloseFrontWindow()) { }
            else if (screen == Screens.None) Show(Screens.Pause);
            else if (screen == Screens.Pause) Show(Screens.None);
            else if (screen == Screens.Mods) Show(Screens.Options);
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
            float scale = Mathf.Max(1f, Screen.height / 720f), width = MenuWidth;
            // The new game screen holds the most: two columns, sized to fit the window both ways,
            // or one that scrolls where the window is too narrow for two to be readable.
            if (screen == Screens.NewGame)
            {
                scale = Mathf.Min(Screen.width / TwoColumnWidth, Screen.height / TwoColumnHeight);
                twoColumns = scale >= 0.7f;
                if (twoColumns) width = TwoColumnWidth;
                else
                {
                    width = ColumnWidth + 40f;
                    scale = Mathf.Min(Screen.width / width, Mathf.Max(1f, Screen.height / 720f));
                }
            }
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            // Pausing has the most buttons.
            float height = screen == Screens.NewGame ? (twoColumns ? TwoColumnHeight : Screen.height / scale) : screen == Screens.Load || screen == Screens.Save ? 520f : screen == Screens.Pause ? 620f
                : screen == Screens.Options ? 700f : screen == Screens.Rules ? 700f : screen == Screens.Scores ? 520f : screen == Screens.Multiplayer ? 700f : screen == Screens.Mods ? 560f : 580f;
            // The two settings screens can be pulled to any size by their corner.
            bool resizable = screen == Screens.Rules || screen == Screens.Options;
            if (resizable) SizeSettings(Screen.width / scale, Screen.height / scale, ref width, ref height);
            height = Mathf.Min(height, Screen.height / scale);
            var area = new Rect((Screen.width / scale - width) / 2f, Mathf.Max(0f, (Screen.height / scale - height) / 2f), width, height);
            if (resizable) ResizeSettings(area);
            GUILayout.BeginArea(area, panels[(int)Tint.Grey]);
            var title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 32, fontStyle = FontStyle.Bold };
            GUILayout.Label(GameInfo.Title, title);
            GUILayout.Space(12f);

            if (screen == Screens.Rules) DrawRuleFilter();
            // What does not fit on the screen scrolls.
            // The new game screen only ever scrolls downwards.
            menuScroll = screen == Screens.NewGame
                ? GUILayout.BeginScrollView(menuScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar)
                : GUILayout.BeginScrollView(menuScroll);
            if (screen == Screens.Title) DrawTitle();
            else if (screen == Screens.NewGame) DrawNewGame();
            else if (screen == Screens.Load) DrawLoad();
            else if (screen == Screens.Save) DrawSave();
            else if (screen == Screens.Options) DrawOptions();
            else if (screen == Screens.Multiplayer) DrawMultiplayer();
            else if (screen == Screens.Rules) DrawRules();
            else if (screen == Screens.Scores) DrawScores();
            else if (screen == Screens.Mods) DrawMods();
            else DrawPause();
            GUILayout.EndScrollView();
            // Start and Back stay in sight, however far the choices are scrolled.
            if (screen == Screens.NewGame) DrawNewGameButtons();
            else if (screen == Screens.Rules && MenuButton("Back")) Show(Screens.Pause);

            GUILayout.EndArea();
            if (resizable) GUI.Label(Corner(area), "◢", new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight });
            GUI.matrix = matrix;
        }

        private void DrawTitle()
        {
            if (MenuButton("New game", "landscaping")) OpenNewGame();
            if (MenuButton("Load game", "save")) OpenSaves(Screens.Load);
            if (MenuButton("Play scenario", "subsidies")) OpenScenarios(edit: false);
            if (MenuButton("Scenario editor", "map")) OpenNewGame(editor: true);
            if (MenuButton("Multiplayer"))
            {
                networkNote = "";
                Show(Screens.Multiplayer);
            }
            if (MenuButton("High scores", "companies")) Show(Screens.Scores);
            if (MenuButton("Options", "menu")) Show(Screens.Options);
            if (MenuButton("Quit")) Quit();
        }

        private void DrawPause()
        {
            if (MenuButton("Resume")) Show(Screens.None);
            if (simulation.Editing)
            {
                if (MenuButton("Save scenario")) OpenSaves(Screens.Save);
            }
            else if (MenuButton("Save game")) OpenSaves(Screens.Save);
            // Someone who has joined keeps a copy by saving, and leaves before starting another.
            if (!Joined)
            {
                if (simulation.Editing)
                {
                    if (MenuButton("Edit a saved scenario")) OpenScenarios(edit: true);
                }
                else if (MenuButton("Load game")) OpenSaves(Screens.Load);
                if (MenuButton("New game")) OpenNewGame();
            }
            if (!simulation.Editing && MenuButton("Multiplayer"))
            {
                networkNote = "";
                Show(Screens.Multiplayer);
            }
            if (MenuButton("Game settings")) Show(Screens.Rules);
            if (MenuButton("High scores")) Show(Screens.Scores);
            if (MenuButton("Options")) Show(Screens.Options);
            // Taken before the buttons, so that the layout matches in the event that presses one.
            int asked = sure;
            if (MenuButton(Joined ? "Leave game" : "Quit to title") && Confirmed(1))
            {
                RecordScore();
                LeaveNetworkGame();
                inGame = false;
                NewGame();
                Show(Screens.Title);
            }
            if (asked == 1) GUILayout.Label(T("Press again to leave. What is not saved is lost."));
            if (MenuButton("Quit") && Confirmed(2)) Quit();
            if (asked == 2) GUILayout.Label(T("Press again to leave. What is not saved is lost."));
        }

        /// <summary>Which way out has been pressed once, or 0.</summary>
        private int sure;

        private bool Confirmed(int way)
        {
            if (sure == way)
            {
                sure = 0;
                return true;
            }
            sure = way;
            return false;
        }

        private void OpenNewGame(bool editor = false)
        {
            forEditor = editor;
            if (choices == null) choices = NewGameChoices.From(LoadSettings());
            seedText = choices.Seed.ToString();
            FindHeightmaps();
            Show(Screens.NewGame);
        }

        private void DrawNewGame()
        {
            if (twoColumns)
            {
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical(GUILayout.Width(ColumnWidth));
            }
            choices.Climate = Choice("Climate", choices.Climate, NewGameChoices.ClimateNames);
            choices.MapSize = Choice("Map width (tiles, west to east)", choices.MapSize, NewGameChoices.MapSizeNames);
            choices.MapHeight = Choice("Map height (south to north)", choices.MapHeight, NewGameChoices.MapSizeNames);
            choices.Towns = Choice("Towns", choices.Towns, NewGameChoices.TownNumberNames);
            if (choices.Towns == NewGameChoices.CustomTowns)
            {
                choices.TownCount = NumberField("Number of towns", choices.TownCount, 2, NewGameChoices.MostTowns);
            }
            GUILayout.Label(T("Town names"));
            choices.TownNameLanguage = Grid(choices.TownNameLanguage, TownNames.LanguageNames, 5);
            if (heightmapFile == null) choices.Landscape = Choice("Landscape", choices.Landscape, NewGameChoices.LandscapeNames);
            choices.Terrain = Choice("Terrain", choices.Terrain, NewGameChoices.TerrainNames);
            if (choices.Terrain == NewGameChoices.CustomTerrain)
            {
                choices.MountainHeight = NumberField("Highest mountains (1 to 255)", choices.MountainHeight, 1, GameMap.MaxHeight);
            }
            choices.Sea = Choice("Sea", choices.Sea, NewGameChoices.SeaNames);
            if (choices.Sea == NewGameChoices.ChosenEdges) DrawWaterEdges();
            choices.Rivers = Choice("Rivers", choices.Rivers, NewGameChoices.RiverNames);
            DrawHeightmapChoice();
            if (heightmapFile != null) choices.HeightmapTurn = Choice("Turn the heightmap", choices.HeightmapTurn, NewGameChoices.HeightmapTurnNames);
            DrawLandOptions();
            choices.Industries = Choice("Industries", choices.Industries, NewGameChoices.IndustryNames);
            if (choices.Industries == NewGameChoices.CustomIndustries)
            {
                choices.IndustryCount = NumberField("Number of industries", choices.IndustryCount, 1, NewGameChoices.MostIndustries);
            }
            DrawOtherChoices();
            if (twoColumns)
            {
                GUILayout.EndVertical();
                GUILayout.Space(16f);
                GUILayout.BeginVertical(GUILayout.Width(ColumnWidth));
            }
            DrawStartYear();
            choices.Economy = Choice("Economy", choices.Economy, NewGameChoices.EconomyNames);
            choices.TimeInMinutes = Choice("Time told in", choices.TimeInMinutes ? 1 : 0, NewGameChoices.TimeNames) == 1;
            if (choices.TimeInMinutes) choices.YearLength = Choice("A calendar year takes", choices.YearLength, NewGameChoices.YearLengthNames);
            choices.TownRoads = Choice("Town roads", choices.TownRoads, NewGameChoices.TownRoadNames);
            choices.Rivals = Choice("Computer rivals", choices.Rivals, NewGameChoices.RivalNames);
            if (choices.Rivals > 0) choices.RivalInterval = Choice("Time between rivals starting", choices.RivalInterval, NewGameChoices.RivalIntervalNames);
            choices.Breakdowns = Choice("Vehicle breakdowns", choices.Breakdowns, NewGameChoices.BreakdownNames);
            choices.LeftHandTraffic = Choice("Traffic drives on", choices.LeftHandTraffic ? 0 : 1, new[] { "Left", "Right" }) == 0;
            choices.MaxLoan = Choice("Largest loan", choices.MaxLoan, System.Array.ConvertAll(NewGameChoices.MaxLoans, amount => Money(amount)));
            choices.Interest = Choice("Loan interest a year", choices.Interest, NewGameChoices.InterestNames);
            choices.BuildingCosts = Choice("Building and vehicle prices", choices.BuildingCosts, NewGameChoices.CostNames);
            choices.RunningCosts = Choice("Running costs", choices.RunningCosts, NewGameChoices.CostNames);
            if (twoColumns)
            {
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
            }
        }

        /// <summary>The switches and the map number, which close the first column.</summary>
        private void DrawOtherChoices()
        {
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            choices.Inflation = GUILayout.Toggle(choices.Inflation, T("Inflation"));
            choices.Recessions = GUILayout.Toggle(choices.Recessions, T("Recessions"));
            choices.Disasters = GUILayout.Toggle(choices.Disasters, T("Disasters"));
            GUILayout.EndHorizontal();
            GUILayout.Label(T("Destinations (cargo picks where to go)"));
            GUILayout.BeginHorizontal();
            choices.PassengerDestinations = GUILayout.Toggle(choices.PassengerDestinations, T("Passengers"));
            choices.MailDestinations = GUILayout.Toggle(choices.MailDestinations, T("Mail"));
            choices.CargoDestinations = GUILayout.Toggle(choices.CargoDestinations, T("Other cargo"));
            GUILayout.EndHorizontal();

            GUILayout.Label(T("Map number (the same number makes the same map)"));
            GUILayout.BeginHorizontal();
            seedText = GUILayout.TextField(seedText, 9, GUILayout.Height(28f));
            if (GUILayout.Button("Random", GUILayout.Width(100f), GUILayout.Height(28f))) seedText = Random.Range(1, 1000000).ToString();
            GUILayout.EndHorizontal();
        }

        private void DrawNewGameButtons()
        {
            GUILayout.Space(8f);
            if (mapAwaited > 0) GUILayout.Label("Making the map. A very large one can take a minute or more.");
            else if (MenuButton("Start"))
            {
                ClampNumbers();
                if (int.TryParse(seedText, out var seed)) choices.Seed = seed;
                LeaveNetworkGame();
                // Making a large map holds everything up, so say so on screen first.
                if ((long)NewGameChoices.MapSizes[choices.MapSize] * NewGameChoices.MapSizes[choices.MapHeight] > 256 * 256) mapAwaited = 1;
                else if (TryNewGame(choices)) Play();
            }
            if (MenuButton("Back")) Back();
        }

        private bool landOptions;
        /// <summary>What is being typed in each number field, which may not be a number in range yet.</summary>
        private readonly Dictionary<string, string> numberTexts = new Dictionary<string, string>();

        /// <summary>A field for an exact number. What is out of range is moved into it on Start.</summary>
        private int NumberField(string label, int current, int least, int most)
        {
            if (!numberTexts.TryGetValue(label, out var text)) text = current.ToString();
            GUILayout.BeginHorizontal();
            GUILayout.Label(T(label));
            text = GUILayout.TextField(text, 5, GUILayout.Width(100f), GUILayout.Height(28f));
            GUILayout.EndHorizontal();
            numberTexts[label] = text;
            return int.TryParse(text, out var typed) ? Mathf.Clamp(typed, least, most) : current;
        }

        /// <summary>Shows in each field the number that will be used.</summary>
        private void ClampNumbers() => numberTexts.Clear();

        private void DrawWaterEdges()
        {
            GUILayout.BeginHorizontal();
            for (int edge = 0; edge < NewGameChoices.EdgeNames.Length; edge++)
            {
                bool wet = (choices.WaterEdges & 1 << edge) != 0;
                if (GUILayout.Toggle(wet, T(NewGameChoices.EdgeNames[edge])) != wet) choices.WaterEdges ^= 1 << edge;
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>The finer choices about the land, folded away until asked for.</summary>
        private void DrawLandOptions()
        {
            if (GUILayout.Button(T(landOptions ? "Fewer land options" : "More land options"), GUILayout.Height(28f))) landOptions = !landOptions;
            // A heightmap decides the land itself.
            if (!landOptions) return;
            if (heightmapFile != null)
            {
                GUILayout.Label(T("The heightmap decides the land."));
                return;
            }
            if (choices.Landscape == NewGameChoices.NaturalLandscape)
            {
                choices.Ranges = Choice("Mountain ranges", choices.Ranges, NewGameChoices.FeatureNames);
                choices.Lakes = Choice("Large lakes", choices.Lakes, NewGameChoices.FeatureNames);
                choices.Valleys = Choice("Broad river valleys", choices.Valleys, NewGameChoices.FeatureNames);
                choices.Forests = Choice("Forests", choices.Forests, NewGameChoices.ForestNames);
                // The climate is an index into NewGameChoices.Climates: deserts and Toyland have neither.
                if (choices.Climate < 2)
                {
                    choices.Moors = Choice("Bogs", choices.Moors, NewGameChoices.FeatureNames);
                    choices.Heaths = Choice("Heath", choices.Heaths, NewGameChoices.FeatureNames);
                }
                // Without a sea there is no coast for them.
                if (choices.Sea > 0) choices.Fjords = Choice("Fjords, bays and islands", choices.Fjords, NewGameChoices.FeatureNames);
            }
            choices.Smoothness = Choice("Smoothness of hills", choices.Smoothness, NewGameChoices.SmoothnessNames);
            choices.Variety = Choice("Variety (plains and mountains)", choices.Variety, NewGameChoices.VarietyNames);
            choices.SeaLevel = Choice("Sea level (share of the map that is water)", choices.SeaLevel, NewGameChoices.SeaLevelNames);
            if (choices.SeaLevel == NewGameChoices.CustomSeaLevel)
            {
                choices.SeaPercent = NumberField("Water, percent (1 to 90)", choices.SeaPercent, 1, 90);
            }
        }

        /// <summary>Frames left until the large map that was asked for is made, or 0.</summary>
        private int mapAwaited;

        private void MakeAwaitedMap()
        {
            if (mapAwaited == 0 || ++mapAwaited < 4) return;
            mapAwaited = 0;
            // Leaving the screen in the meantime calls it off.
            if (screen == Screens.NewGame && TryNewGame(choices)) Play();
        }

        private void DrawStartYear()
        {
            GUILayout.Label("Starting year");
            GUILayout.BeginHorizontal();
            int year = choices.StartYear;
            if (GUILayout.Button("-10", GUILayout.Height(28f))) year -= 10;
            if (GUILayout.Button("-1", GUILayout.Height(28f))) year -= 1;
            var middle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            GUILayout.Label(NewGameChoices.StartYears[choices.StartYear].ToString(), middle, GUILayout.Width(90f), GUILayout.Height(28f));
            if (GUILayout.Button("+1", GUILayout.Height(28f))) year += 1;
            if (GUILayout.Button("+10", GUILayout.Height(28f))) year += 10;
            GUILayout.EndHorizontal();
            choices.StartYear = Mathf.Clamp(year, 0, NewGameChoices.StartYears.Length - 1);
        }

        /// <summary>Closes the menus on a game that has just been started or loaded.</summary>
        private void Play()
        {
            inGame = true;
            speed = 1f;
            pending = 0f;
            tool = Tool.Look;
            ShowOnlyBar(simulation.Editing ? Bar.Editor : Bar.None);
            if (simulation.Editing) Open(Window.Editor);
            else if (simulation.Settings.goals.Length > 0) Open(Window.Goals);
            Show(Screens.None);
        }

        private void DrawOptions()
        {
            var options = sounds.Options;
            GUILayout.Label($"{T("Sound volume")}: {Mathf.RoundToInt(options.volume * 100f)}%");
            float volume = GUILayout.HorizontalSlider(options.volume, 0f, 1f);
            // Let the player hear how loud it now is.
            if (volume != options.volume)
            {
                options.volume = volume;
                sounds.Play(SoundId.Click);
            }
            GUILayout.Space(12f);
            options.buttonsAndBuilding = GUILayout.Toggle(options.buttonsAndBuilding, T("Buttons and building"));
            options.vehicles = GUILayout.Toggle(options.vehicles, T("Vehicles and income"));
            options.levelCrossings = GUILayout.Toggle(options.levelCrossings, T("Level crossing bells"));
            options.news = GUILayout.Toggle(options.news, T("News and end of year"));
            options.disasters = GUILayout.Toggle(options.disasters, T("Crashes and explosions"));
            options.ambient = GUILayout.Toggle(options.ambient, T("Industries and animals"));
            GUILayout.Space(12f);
            DrawPlayerOptions();
            GUILayout.Space(8f);
            options.music = GUILayout.Toggle(options.music, $"{T("Music")}: {music.Name}");
            options.musicVolume = GUILayout.HorizontalSlider(options.musicVolume, 0f, 1f);
            GUILayout.Space(8f);
            if (MenuButton("Next tune")) music.Next();
            var mods = ModFolders();
            if (MenuButton(mods.Count == 0 ? "Mods" : $"Mods ({mods.Count} on)"))
            {
                modNote = "";
                Show(Screens.Mods);
            }
            if (MenuButton("Back")) Back();
        }

        private static int Choice(string label, int current, string[] names)
        {
            GUILayout.Label(T(label));
            return Grid(current, names, names.Length);
        }

        /// <summary>
        /// Buttons side by side to pick one of, no wider together than a column. Long words are
        /// written smaller, and where that would be too small to read there are fewer to a row.
        /// </summary>
        private static int Grid(int current, string[] names, int perRow)
        {
            var words = Translated(names);
            var style = new GUIStyle(GUI.skin.button);
            if (style.fontSize == 0) style.fontSize = style.font != null ? style.font.fontSize : 13;
            int usual = style.fontSize;
            while (perRow > 1 && !Fits(words, style, ColumnWidth / perRow - style.margin.horizontal))
            {
                if (style.fontSize > SmallestWords) style.fontSize--;
                else
                {
                    perRow = (perRow + 1) / 2;
                    style.fontSize = usual;
                }
            }
            int rows = (words.Length + perRow - 1) / perRow;
            return GUILayout.SelectionGrid(current, words, perRow, style, GUILayout.Height(28f * rows + 4f * (rows - 1)));
        }

        private const int SmallestWords = 10;

        private static bool Fits(string[] words, GUIStyle style, float width)
        {
            foreach (var word in words)
            {
                if (style.CalcSize(new GUIContent(word)).x > width) return false;
            }
            return true;
        }

        private bool MenuButton(string text, string icon = null)
        {
            bool pressed = GUILayout.Button(T(text), GUILayout.Height(40f));
            // As on OpenTTD's title screen, a picture stands at the left of the words.
            if (icon != null && HasIcons && Event.current.type == EventType.Repaint)
            {
                var button = GUILayoutUtility.GetLastRect();
                DrawIcon(new Rect(button.x + 8f, button.y + 8f, 24f, button.height - 16f), icon);
            }
            if (!pressed) return false;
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
