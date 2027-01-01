using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The menu screens for saving and loading.</summary>
    public partial class GameRunner
    {
        private IReadOnlyList<SaveInfo> saves;
        private string saveName = "";
        private string saveProblem = "";
        /// <summary>The save whose delete button has been pressed once.</summary>
        private string deleting;
        private Vector2 saveScroll;

        /// <summary>What the load and save screens are showing: games, or scenarios to play or edit.</summary>
        private SaveSlots shownSlots;
        private bool editScenario;

        private void OpenScenarios(bool edit)
        {
            editScenario = edit;
            OpenSaves(Screens.Load, Scenarios);
        }

        private void OpenSaves(Screens next, SaveSlots from = null)
        {
            shownSlots = from ?? (next == Screens.Save && simulation.Editing ? Scenarios : Slots);
            saves = shownSlots.List();
            saveName = SaveSlots.DefaultName(simulation);
            saveProblem = "";
            deleting = null;
            saveScroll = Vector2.zero;
            Show(next);
        }

        private void DrawLoad()
        {
            GUILayout.Label(saves.Count == 0 ? (shownSlots == Slots ? "There is no saved game yet." : "There is no scenario yet. Make one in the scenario editor.")
                : shownSlots == Slots ? "Pick a game to load." : "Pick a scenario.");
            saveScroll = GUILayout.BeginScrollView(saveScroll);
            foreach (var save in saves)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button($"{save.Name}   ({save.SavedAt:g})", GUILayout.Height(32f))) Load(save.Name);
                if (GUILayout.Button(deleting == save.Name ? "Sure?" : "Delete", GUILayout.Width(70f), GUILayout.Height(32f)))
                {
                    if (deleting == save.Name) Delete(save.Name);
                    else deleting = save.Name;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            if (shownSlots == Scenarios) DrawImport();
            GUILayout.Label(saveProblem);
            if (MenuButton("Back")) Back();
        }

        private string importPath = "";

        /// <summary>Makes a scenario from an OpenTTD map file.</summary>
        private void DrawImport()
        {
            GUILayout.Label("Bring in the map of an OpenTTD save or scenario (.sav or .scn file)");
            importPath = GUILayout.TextField(importPath, GUILayout.Height(24f));
            if (GUILayout.Button("Bring it in as a scenario", GUILayout.Height(28f))) saveProblem = ImportOpenTtd(importPath.Trim().Trim('"'));
        }

        private string ImportOpenTtd(string path)
        {
            const long largestFile = 64 * 1024 * 1024;
            try
            {
                if (new System.IO.FileInfo(path).Length > largestFile) return "That file is too large.";
                var settings = LoadSettings();
                var content = LoadContent("temperate");
                AddModScripts(settings);
                var map = Simulation.FromOpenTtd(System.IO.File.ReadAllBytes(path), settings, content);
                var name = ModPackage.NameFrom(System.IO.Path.GetFileNameWithoutExtension(path));
                // Never over a scenario that is already there.
                var free = name;
                for (int n = 2; Scenarios.Exists(free); n++) free = $"{name} {n}";
                Scenarios.Save(free, map);
                saves = Scenarios.List();
                importPath = "";
                return $"Added the scenario {free}.";
            }
            catch (System.Exception e) when (e is SaveException || e is System.IO.IOException || e is System.UnauthorizedAccessException
                || e is System.ArgumentException || e is System.NotSupportedException)
            {
                return e.Message;
            }
        }

        private void DrawSave()
        {
            GUILayout.Label("Name");
            saveName = TextBox("save name", saveName, 80, GUILayout.Height(28f));
            bool replaces = false;
            foreach (var save in saves) replaces |= string.Equals(save.Name, saveName.Trim(), System.StringComparison.OrdinalIgnoreCase);
            if (MenuButton(replaces ? "Replace this save" : "Save"))
            {
                saveProblem = SaveGameAs(saveName) ?? "";
                if (saveProblem == "")
                {
                    message = $"Saved as {saveName.Trim()}.";
                    Show(Screens.None);
                }
            }
            GUILayout.Label(saveProblem);
            saveScroll = GUILayout.BeginScrollView(saveScroll);
            foreach (var save in saves)
            {
                if (GUILayout.Button(save.Name)) saveName = save.Name;
            }
            GUILayout.EndScrollView();
            if (MenuButton("Back")) Back();
        }

        private void Load(string name)
        {
            saveProblem = (shownSlots == Slots ? LoadSavedGame(name) : OpenScenario(name)) ?? "";
            if (saveProblem != "") return;
            message = $"Loaded {name}.";
            Play();
        }

        private void Delete(string name)
        {
            deleting = null;
            try
            {
                shownSlots.Delete(name);
                saveProblem = "";
            }
            catch (SaveException error)
            {
                saveProblem = error.Message;
            }
            saves = shownSlots.List();
        }
    }
}
