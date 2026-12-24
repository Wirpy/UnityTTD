using System;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The scenario editor's panel.</summary>
    public partial class GameRunner
    {
        private static readonly Tool[] EditorTools =
        {
            Tool.Look, Tool.Road, Tool.Remove, Tool.Raise, Tool.Lower, Tool.Water,
            Tool.House, Tool.Industry, Tool.RoadBridge, Tool.RoadTunnel, Tool.Trees, Tool.Query,
        };

        private static string[] PlayToolNames
        {
            get
            {
                var names = new string[PlayTools];
                Array.Copy(ToolNames, names, PlayTools);
                return names;
            }
        }

        /// <summary>Whether the new game screen is making a scenario.</summary>
        private bool forEditor;
        private string editorIndustry = "";
        private int goalKind;
        private string goalTarget = "100000";
        private string goalYear = "";

        private void DrawEditor()
        {
            GUILayout.BeginArea(Panel, GUI.skin.box);
            GUILayout.Label("Scenario editor");
            var names = Array.ConvertAll(EditorTools, t => ToolNames[(int)t]);
            int at = Array.IndexOf(EditorTools, tool);
            int picked = GUILayout.SelectionGrid(at, names, 3);
            if (picked != at && picked >= 0)
            {
                placing = null;
                PickTool(EditorTools[picked]);
            }

            var industries = simulation.Cargo.Content.industries;
            if (tool == Tool.Industry && industries.Length > 0)
            {
                int current = Math.Max(0, Array.FindIndex(industries, i => i.id == editorIndustry));
                current = GUILayout.SelectionGrid(current, Array.ConvertAll(industries, i => i.name), 2);
                editorIndustry = industries[current].id;
            }

            GUILayout.BeginHorizontal();
            for (int size = 0; size < 2; size++)
            {
                bool large = size == 1;
                if (!GUILayout.Button(large ? "Found large town" : "Found small town")) continue;
                PickTool(Tool.Look);
                placing = tile => new FoundTownCommand(tile, large);
                message = "Click where the new town should be. Choose a tool to cancel.";
            }
            GUILayout.EndHorizontal();

            int year = simulation.Settings.startYear;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Starts in {year}");
            if (GUILayout.Button("-10")) ChangeStartYear(year - 10);
            if (GUILayout.Button("-1")) ChangeStartYear(year - 1);
            if (GUILayout.Button("+1")) ChangeStartYear(year + 1);
            if (GUILayout.Button("+10")) ChangeStartYear(year + 10);
            GUILayout.EndHorizontal();

            GUILayout.Label("Goals");
            foreach (var goal in simulation.Settings.goals) GUILayout.Label("- " + goal.Describe(sum => Money(sum)));
            goalKind = GUILayout.SelectionGrid(goalKind, Goal.Kinds, Goal.Kinds.Length);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Reach", GUILayout.Width(45f));
            goalTarget = TextBox("text goal", goalTarget, 9);
            GUILayout.Label("before", GUILayout.Width(45f));
            goalYear = TextBox("text goal year", goalYear, 4, GUILayout.Width(45f));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Add goal"))
            {
                int.TryParse(goalTarget, out var target);
                int.TryParse(goalYear, out var before);
                Do(new EditAddGoalCommand(Goal.Kinds[goalKind], target, before), r => message = r.Error ?? "Goal added.");
            }
            if (GUILayout.Button("Clear goals")) Do(new EditClearGoalsCommand(), r => message = r.Error ?? "");
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Save scenario")) OpenSaves(Screens.Save);
            if (GUILayout.Button("Menu (Esc)")) Show(Screens.Pause);
            GUILayout.Label(message);
            GUILayout.Label("Right-drag: turn. Scroll: zoom. WASD: move.");
            GUILayout.EndArea();
        }

        private void ChangeStartYear(int year) => Do(new EditStartYearCommand(year), r => message = r.Error ?? "");
    }
}
