using System;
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
            GUILayout.Label("Autosave");
            int at = Math.Max(0, Array.IndexOf(AutosaveMinutes, playerOptions.autosaveMinutes));
            playerOptions.autosaveMinutes = AutosaveMinutes[GUILayout.SelectionGrid(at, AutosaveNames, AutosaveNames.Length)];

            GUILayout.Label("News to show");
            var kinds = (NewsKind[])Enum.GetValues(typeof(NewsKind));
            if (playerOptions.news == null || playerOptions.news.Length != kinds.Length)
            {
                var all = new bool[kinds.Length];
                for (int i = 0; i < all.Length; i++) all[i] = playerOptions.Shows((NewsKind)i);
                playerOptions.news = all;
            }
            GUILayout.BeginHorizontal();
            for (int i = 0; i < kinds.Length; i++)
            {
                if (i == 3)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
                playerOptions.news[i] = GUILayout.Toggle(playerOptions.news[i], kinds[i].ToString());
            }
            GUILayout.EndHorizontal();
        }

        private void DrawRules()
        {
            Rule("Town growth", GameRule.TownGrowth, new[] { "None", "Slow", "Normal", "Fast", "Very fast" }, new[] { 0, 1, 2, 3, 4 });
            Rule("Town councils", GameRule.CouncilTolerance, new[] { "Lenient", "Neutral", "Hostile", "Allow all" }, new[] { 0, 1, 2, 3 });
            Rule("Vehicle breakdowns", GameRule.Breakdowns, NewGameChoices.BreakdownNames, new[] { 0, 1, 2 });
            Rule("Days between services", GameRule.ServiceInterval, new[] { "Never", "30", "90", "150" }, new[] { 0, 30, 90, 150 });
            Rule("Subsidy pays", GameRule.SubsidyMultiplier, new[] { "1.5x", "2x", "3x", "4x" }, new[] { 0, 1, 2, 3 });
            Rule("Subsidy lasts", GameRule.SubsidyYears, new[] { "Off", "1 year", "2 years", "5 years" }, new[] { 0, 1, 2, 5 });
            Rule("Founding towns", GameRule.FoundingTowns, new[] { "Off", "On" }, new[] { 0, 1 });
            Rule("Renew old vehicles", GameRule.Autorenew, new[] { "Off", "On" }, new[] { 0, 1 });
            Rule("Upkeep of track, road and stations", GameRule.Upkeep, new[] { "Off", "On" }, new[] { 0, 1 });
            GUILayout.Space(8f);
            if (MenuButton("Back")) Show(Screens.Pause);
        }

        private void Rule(string label, GameRule rule, string[] names, int[] values)
        {
            int current = Array.IndexOf(values, rule == GameRule.Autorenew ? (MyCompany.Autorenew ? 1 : 0) : simulation.RuleValue(rule));
            int picked = Choice(label, current, names);
            if (picked != current && picked >= 0) Do(new SetRuleCommand(rule, values[picked]), r => message = r.Error ?? "");
        }
    }
}
