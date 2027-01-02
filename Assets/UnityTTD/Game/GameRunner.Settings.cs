using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The player's own preferences, the rules of the running game, and autosave.</summary>
    public partial class GameRunner
    {
        private const string PlayerPrefsKey = "UnityTTD.player";
        private readonly PlayerOptions playerOptions = new PlayerOptions();
        private readonly Autosave autosave = new Autosave();

        private static readonly int[] AutosaveMinutes = { 0, 5, 10, 30 };
        private static readonly string[] AutosaveNames = { "Off", "5 min", "10 min", "30 min" };

        private void LoadPlayerOptions()
        {
            var saved = PlayerPrefs.GetString(PlayerPrefsKey, "");
            if (saved != "") JsonUtility.FromJsonOverwrite(saved, playerOptions);
        }

        private void SavePlayerOptions()
        {
            PlayerPrefs.SetString(PlayerPrefsKey, JsonUtility.ToJson(playerOptions));
            PlayerPrefs.Save();
        }

        private void TickAutosave()
        {
            if (!inGame || !Running || speed <= 0f) return;
            if (!autosave.Due(Time.unscaledDeltaTime, playerOptions.autosaveMinutes)) return;
            var name = Autosave.NextName(Slots);
            message = SaveGameAs(name) ?? $"Saved as {name}.";
        }

        private void DrawPlayerOptions()
        {
            DrawDisplayOptions();
            GUILayout.Label(T("Autosave"));
            int at = Math.Max(0, Array.IndexOf(AutosaveMinutes, playerOptions.autosaveMinutes));
            playerOptions.autosaveMinutes = AutosaveMinutes[GUILayout.SelectionGrid(at, Translated(AutosaveNames), AutosaveNames.Length)];

            playerOptions.yearEndFinances = GUILayout.Toggle(playerOptions.yearEndFinances, T("Show finances at the end of the year"));

            GUILayout.Label(T("News to show"));
            var kinds = (NewsKind[])Enum.GetValues(typeof(NewsKind));
            if (playerOptions.news == null || playerOptions.news.Length != kinds.Length || playerOptions.tickerOnly == null || playerOptions.tickerOnly.Length != kinds.Length)
            {
                var all = new bool[kinds.Length];
                var ticker = new bool[kinds.Length];
                for (int i = 0; i < all.Length; i++)
                {
                    all[i] = playerOptions.Shows((NewsKind)i);
                    ticker[i] = playerOptions.TickerOnly((NewsKind)i);
                }
                playerOptions.news = all;
                playerOptions.tickerOnly = ticker;
            }
            GUILayout.BeginHorizontal();
            for (int i = 0; i < kinds.Length; i++)
            {
                if (i > 0 && i % 3 == 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
                // Off, in the status bar only, or in the newspaper too.
                int how = !playerOptions.news[i] ? 0 : playerOptions.tickerOnly[i] ? 1 : 2;
                if (GUILayout.Button($"{T(kinds[i].ToString())}: {T(NewsWays[how])}"))
                {
                    how = (how + 1) % NewsWays.Length;
                    playerOptions.news[i] = how > 0;
                    playerOptions.tickerOnly[i] = how == 1;
                }
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>Full screen and resolution, which Unity itself remembers.</summary>
        private void DrawScreenOptions()
        {
            bool full = GUILayout.Toggle(Screen.fullScreen, T("Full screen"));
            if (full != Screen.fullScreen) Screen.fullScreen = full;
            var sizes = new List<Vector2Int>();
            foreach (var one in Screen.resolutions)
            {
                var size = new Vector2Int(one.width, one.height);
                if (!sizes.Contains(size)) sizes.Add(size);
            }
            if (sizes.Count == 0) return;
            int at = sizes.IndexOf(new Vector2Int(Screen.width, Screen.height));
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{T("Resolution")}: {Screen.width} x {Screen.height}");
            int step = Small("<") ? -1 : Small(">") ? 1 : 0;
            GUILayout.EndHorizontal();
            if (step == 0) return;
            var picked = sizes[Mathf.Clamp(at < 0 ? sizes.Count - 1 : at + step, 0, sizes.Count - 1)];
            Screen.SetResolution(picked.x, picked.y, Screen.fullScreen);
        }

        private static readonly string[] NewsWays = { "off", "ticker", "full" };

        private static readonly float[] InterfaceSizes = { 0f, 1f, 1.5f, 2f, 3f };
        private static readonly string[] InterfaceSizeNames = { "Automatic", "1x", "1.5x", "2x", "3x" };

        private static readonly float[] CameraSpeeds = { 0.5f, 1f, 2f, 4f };

        private void DrawDisplayOptions()
        {
            var options = playerOptions;
            int language = Math.Max(0, Array.IndexOf(LanguageFiles, options.language));
            GUILayout.Label(T("Language"));
            int picked = GUILayout.SelectionGrid(language, LanguageNames, LanguageNames.Length);
            options.language = LanguageFiles[picked];

            var codes = Array.ConvertAll(Currency.All, c => c.Code);
            GUILayout.Label(T("Currency"));
            options.currency = codes[GUILayout.SelectionGrid(Math.Max(0, Array.IndexOf(codes, options.currency)), codes, codes.Length)];
            GUILayout.Label(T("Speed and power"));
            options.speedUnit = (SpeedUnit)GUILayout.SelectionGrid((int)options.speedUnit, new[] { "km/h, kW", "mph, hp", "m/s, kW" }, 3);
            GUILayout.Label(T("Weight and height"));
            options.weightUnit = GUILayout.SelectionGrid(options.weightUnit, new[] { "tons", "t", "kg" }, 3);
            options.heightInFeet = GUILayout.SelectionGrid(options.heightInFeet ? 1 : 0, new[] { "m", "ft" }, 2) == 1;
            ApplyLanguageAndCurrency();
            DrawScreenOptions();

            GUILayout.BeginHorizontal();
            options.townNames = GUILayout.Toggle(options.townNames, T("Town names"));
            options.stationNames = GUILayout.Toggle(options.stationNames, T("Station names"));
            GUILayout.EndHorizontal();
            GUILayout.Label(T("Town names that would overlap"));
            options.allTownNames = GUILayout.SelectionGrid(options.allTownNames ? 1 : 0,
                new[] { T("Larger town wins"), T("Show them all") }, 2) == 1;
            GUILayout.BeginHorizontal();
            options.waypointNames = GUILayout.Toggle(options.waypointNames, T("Waypoint names"));
            options.rivalSigns = GUILayout.Toggle(options.rivalSigns, T("Rivals' names and signs"));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            options.industryNames = GUILayout.Toggle(options.industryNames, T("Industry names"));
            options.cargoLabels = GUILayout.Toggle(options.cargoLabels, T("Waiting cargo and loads"));
            GUILayout.EndHorizontal();
            options.buildEstimates = GUILayout.Toggle(options.buildEstimates, T("Show price and reach while building"));
            options.levelForTrack = GUILayout.Toggle(options.levelForTrack, T("Level the ground for track that needs it"));
            options.effects = GUILayout.Toggle(options.effects, T("Smoke and explosions"));

            options.newspapers = GUILayout.Toggle(options.newspapers, T("Show big events as a newspaper"));
            options.floatingSums = GUILayout.Toggle(options.floatingSums, T("Show income and costs on the map"));
            options.loadingPercent = GUILayout.Toggle(options.loadingPercent, T("Show how full loading vehicles are"));
            options.pixelFont = GUILayout.Toggle(options.pixelFont, T("OpenTTD's pixel font"));
            options.openTtdKeys = GUILayout.Toggle(options.openTtdKeys, T("OpenTTD's shortcut keys (the arrows move the view)"));

            GUILayout.Label(T("Interface size"));
            int sizeAt = Math.Max(0, Array.IndexOf(InterfaceSizes, options.interfaceScale));
            options.interfaceScale = InterfaceSizes[GUILayout.SelectionGrid(sizeAt, Translated(InterfaceSizeNames), InterfaceSizeNames.Length)];

            GUILayout.Label(T("Camera speed"));
            int speedAt = Math.Max(0, Array.IndexOf(CameraSpeeds, options.cameraSpeed));
            options.cameraSpeed = CameraSpeeds[GUILayout.SelectionGrid(speedAt, new[] { "0.5x", "1x", "2x", "4x" }, 4)];
            options.invertZoom = GUILayout.Toggle(options.invertZoom, T("Turn the zoom direction round"));
            var orbit = Orbit();
            if (orbit != null) ApplyCameraOptions(orbit);
            GUILayout.Space(8f);
        }

        private void ApplyCameraOptions(OrbitCamera orbit)
        {
            orbit.Speed = playerOptions.cameraSpeed;
            orbit.InvertZoom = playerOptions.invertZoom;
            orbit.Letters = !playerOptions.openTtdKeys;
        }

        /// <summary>What is typed to find a setting, and what the screen is showing for it.</summary>
        private string ruleFilter = "", ruleFilterShown = "";
        private int rulesShown;
        private bool resizingSettings;

        private static Rect Corner(Rect area) => new Rect(area.xMax - 20f, area.yMax - 20f, 20f, 20f);

        private void SizeSettings(float widest, float tallest, ref float width, ref float height)
        {
            // Wide enough to begin with that the longest row of choices fits.
            width = playerOptions.settingsWidth > 0f ? playerOptions.settingsWidth : 580f;
            if (playerOptions.settingsHeight > 0f) height = playerOptions.settingsHeight;
            width = Mathf.Clamp(width, Mathf.Min(MenuWidth, widest), widest);
            height = Mathf.Clamp(height, Mathf.Min(360f, tallest), tallest);
        }

        private void ResizeSettings(Rect area)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && Corner(area).Contains(e.mousePosition))
            {
                resizingSettings = true;
                e.Use();
            }
            else if (resizingSettings && e.type == EventType.MouseDrag)
            {
                // The screen stays in the middle, so it grows both ways.
                playerOptions.settingsWidth = Mathf.Max(MenuWidth, (e.mousePosition.x - area.center.x) * 2f);
                playerOptions.settingsHeight = Mathf.Max(360f, (e.mousePosition.y - area.center.y) * 2f);
                e.Use();
            }
            else if (resizingSettings && e.rawType == EventType.MouseUp)
            {
                resizingSettings = false;
                SavePlayerOptions();
            }
        }

        private void DrawRuleFilter()
        {
            // Changed only between events, so that every control keeps its place.
            if (Event.current.type == EventType.Layout) ruleFilterShown = ruleFilter.Trim();
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("Filter"), GUILayout.ExpandWidth(false));
            ruleFilter = TextBox("settings filter", ruleFilter, 40, GUILayout.Height(28f));
            if (GUILayout.Button("X", GUILayout.Width(28f), GUILayout.Height(28f))) ruleFilter = "";
            GUILayout.EndHorizontal();
        }

        /// <summary>Whether a setting of this name is asked for. It is found in English or as shown.</summary>
        private bool Sought(string label) => ruleFilterShown.Length == 0
            || label.IndexOf(ruleFilterShown, StringComparison.OrdinalIgnoreCase) >= 0
            || T(label).IndexOf(ruleFilterShown, StringComparison.CurrentCultureIgnoreCase) >= 0;

        /// <summary>A heading over a group of settings, left out while a few are picked out.</summary>
        private void Heading(string words)
        {
            if (ruleFilterShown.Length > 0) return;
            GUILayout.Space(8f);
            GUILayout.Label(T(words));
        }

        private void DrawRules()
        {
            rulesShown = 0;
            Rule("Town growth", GameRule.TownGrowth, new[] { "None", "Slow", "Normal", "Fast", "Very fast" }, new[] { 0, 1, 2, 3, 4 });
            Rule("Town councils", GameRule.CouncilTolerance, new[] { "Lenient", "Neutral", "Hostile", "Allow all" }, new[] { 0, 1, 2, 3 });
            Rule("Vehicle breakdowns", GameRule.Breakdowns, NewGameChoices.BreakdownNames, new[] { 0, 1, 2 });
            bool percent = simulation.Settings.serviceIntervalsArePercent;
            Rule("Service intervals", GameRule.ServiceInPercent, new[] { "Days", "Percent" }, new[] { 0, 1 });
            var intervals = percent ? new[] { 0, 20, 50, 70 } : new[] { 0, 30, 90, 150 };
            Rule(percent ? "Reliability lost before service" : simulation.Settings.timeInMinutes ? "Time between services" : "Days between services",
                GameRule.ServiceInterval,
                Array.ConvertAll(intervals, every => every == 0 ? "Never" : percent ? $"{every}%"
                    : simulation.Settings.timeInMinutes ? simulation.Duration(every) : every.ToString()), intervals);
            Rule("Subsidy pays", GameRule.SubsidyMultiplier, new[] { "1.5x", "2x", "3x", "4x" }, new[] { 0, 1, 2, 3 });
            Rule("Subsidy lasts", GameRule.SubsidyYears, new[] { "Off", "1 year", "2 years", "5 years" }, new[] { 0, 1, 2, 5 });
            Rule("Founding towns", GameRule.FoundingTowns, new[] { "Off", "On" }, new[] { 0, 1 });
            Rule("Renew old vehicles", GameRule.Autorenew, new[] { "Off", "On" }, new[] { 0, 1 });
            var onOff = new[] { "Off", "On" };
            var bits = new[] { 0, 1 };
            Rule("Computer rivals", GameRule.Rivals, NewGameChoices.RivalNames, NewGameChoices.RivalCounts);
            Rule("Time between rivals starting", GameRule.RivalInterval, NewGameChoices.RivalIntervalNames, NewGameChoices.RivalIntervals);
            Rule("Inflation", GameRule.Inflation, onOff, bits);
            Rule("Recessions", GameRule.Recessions, onOff, bits);
            Rule("Disasters", GameRule.Disasters, onOff, bits);
            Rule("Plane crashes", GameRule.PlaneCrashes, new[] { "Off", "Reduced", "Normal" }, new[] { 0, 1, 2 });
            Rule("Airport noise limits", GameRule.AirportNoise, onOff, bits);
            Rule("Exclusive transport rights", GameRule.ExclusiveRights, onOff, bits);
            Rule("Paying for road works", GameRule.RoadWorks, onOff, bits);
            Rule("Upkeep of track, road and stations", GameRule.Upkeep, onOff, bits);
            Rule("Plane speed", GameRule.PlaneSpeed, new[] { "Full", "Half", "Third", "Quarter" }, new[] { 1, 2, 3, 4 });
            Rule("No electric rail", GameRule.NoElectricRail, onOff, bits);
            Rule("Trees spread", GameRule.TreeGrowth, onOff, bits);
            Rule("Stuck trains turn round", GameRule.ReverseAtSignals, onOff, bits);
            Rule("Stops on other companies' roads", GameRule.StopsOnRivalRoads, onOff, bits);
            Rule("Crossing other companies' track", GameRule.CrossRivalTrack, onOff, bits);
            Rule("Semaphores before", GameRule.SemaphoresBefore, new[] { "Never", "1950", "1975", "2000", "Always" }, new[] { 0, 1950, 1975, 2000, 5000 });
            if (ruleFilterShown.Length == 0) GUILayout.Space(8f);
            Rule("Economy", GameRule.EconomyType, NewGameChoices.EconomyNames, NewGameChoices.EconomyTypes);
            if (simulation.Settings.timeInMinutes) Rule("A calendar year takes", GameRule.MinutesPerYear, NewGameChoices.YearLengthNames, NewGameChoices.YearLengths);
            var scales = new[] { 15, 50, 100, 150, 200, 300 };
            var scaleNames = new[] { "15%", "50%", "100%", "150%", "200%", "300%" };
            Rule("Town cargo", GameRule.TownCargoScale, scaleNames, scales);
            Rule("Industry cargo", GameRule.IndustryCargoScale, scaleNames, scales);
            Rule("Cargo ageing speed", GameRule.CargoAgeing, new[] { "0%", "50%", "100%", "150%", "250%" }, new[] { 0, 50, 100, 150, 250 });
            Rule("Weight of freight", GameRule.FreightWeight, new[] { "1x", "2x", "3x", "5x", "10x" }, new[] { 1, 2, 3, 5, 10 });
            var limits = new[] { 0, 50, 100, 200, 300, 500, 5000 };
            var limitNames = Array.ConvertAll(limits, limit => limit.ToString());
            Rule("Most trains a company", GameRule.MaxTrains, limitNames, limits);
            Rule("Most road vehicles a company", GameRule.MaxRoadVehicles, limitNames, limits);
            Rule("Most ships a company", GameRule.MaxShips, limitNames, limits);
            Rule("Most aircraft a company", GameRule.MaxAircraft, limitNames, limits);
            var sharing = new[] { "Manual", "Asymmetric", "Symmetric" };
            var modes = new[] { 0, 1, 2 };
            Heading("Cargo destinations: manual follows orders, symmetric sends about as much back");
            Rule("Passengers", GameRule.PassengerSharing, sharing, modes);
            Rule("Mail", GameRule.MailSharing, sharing, modes);
            Rule("Valuables", GameRule.ValuablesSharing, sharing, modes);
            Rule("Other cargo", GameRule.CargoSharing, sharing, modes);
            Rule("Effect of distance", GameRule.DistanceEffect, new[] { "None", "50%", "100%", "150%", "200%" }, new[] { 0, 50, 100, 150, 200 });
            Rule("Return cargo when symmetric", GameRule.ReturnSize, new[] { "0%", "25%", "50%", "75%", "100%" }, new[] { 0, 25, 50, 75, 100 });
            Rule("Sharing accuracy", GameRule.DestinationAccuracy, new[] { "2", "4", "8", "16", "32", "64" }, new[] { 2, 4, 8, 16, 32, 64 });
            Heading("Sandbox (a game that uses these keeps no high score)");
            Rule("Unlimited money", GameRule.UnlimitedMoney, onOff, bits);
            Rule("All vehicles, bridges and airports", GameRule.AllVehicles, onOff, bits);
            Rule("Remove industries, councils never object", GameRule.MagicBulldozer, onOff, bits);
            Rule("Station ratings always full", GameRule.PerfectRatings, onOff, bits);
            Rule("Set what industries make", GameRule.SetProduction, onOff, bits);
            if (Sought("Year")) DrawYearJump();
            if (Sought("Play as")) DrawCompanySwitch();
            if (rulesShown == 0 && !Sought("Year") && !Sought("Play as")) GUILayout.Label(T("No setting matches."));
        }

        private void Rule(string label, GameRule rule, string[] names, int[] values)
        {
            if (!Sought(label)) return;
            rulesShown++;
            int current = Array.IndexOf(values, rule == GameRule.Autorenew ? (MyCompany.Autorenew ? 1 : 0) : simulation.RuleValue(rule));
            int picked = Choice(label, current, names);
            if (picked == current || picked < 0) return;
            var command = new SetRuleCommand(rule, values[picked]);
            if (rule == GameRule.Autorenew) Do(command, r => message = r.Error ?? "");
            else DoAsHost(command);
        }

        /// <summary>
        /// Sends what only the first company may do. On one computer the player is that company's
        /// owner whichever company they have gone over to.
        /// </summary>
        private void DoAsHost(Command command)
        {
            if (session != null)
            {
                Do(command, r => message = r.Error ?? "");
                return;
            }
            command.Company = 0;
            message = simulation.Execute(command).Error ?? "";
        }

        private void DrawYearJump()
        {
            int year = simulation.Calendar.Date.Year, to = year;
            GUILayout.Label($"{T("Year")}: {year}");
            GUILayout.BeginHorizontal();
            foreach (int step in new[] { -10, -1, 1, 10 })
            {
                if (GUILayout.Button(step > 0 ? $"+{step}" : step.ToString(), GUILayout.Height(28f))) to = year + step;
            }
            GUILayout.EndHorizontal();
            if (to != year) DoAsHost(new SandboxSetYearCommand(Math.Max(Simulation.EarliestYear, Math.Min(Simulation.LatestYear, to))));
        }

        /// <summary>Over the network each player keeps the company they joined, so only one computer offers this.</summary>
        private void DrawCompanySwitch()
        {
            if (session != null) return;
            var open = new System.Collections.Generic.List<Company>();
            foreach (var company in simulation.Companies)
            {
                if (!company.Closed) open.Add(company);
            }
            if (open.Count < 2) return;
            GUILayout.Label(T("Play as"));
            int current = open.IndexOf(MyCompany);
            int picked = GUILayout.SelectionGrid(current, open.ConvertAll(c => c.Name).ToArray(), 3);
            if (picked == current || picked < 0) return;
            var result = simulation.Execute(new SandboxSwitchCompanyCommand(open[picked].Id));
            if (!result.Ok)
            {
                message = result.Error;
                return;
            }
            localCompany = open[picked].Id;
            // So that the sounds of money and news are the new company's.
            watcher = new SoundWatcher(simulation, localCompany) { InView = InEarshot };
            message = $"You now run {open[picked].Name}.";
        }
    }
}
