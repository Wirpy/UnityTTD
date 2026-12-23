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

        private void OpenSaves(Screens next)
        {
            saves = Slots.List();
            saveName = SaveSlots.DefaultName(simulation);
            saveProblem = "";
            deleting = null;
            saveScroll = Vector2.zero;
            Show(next);
        }

        private void DrawLoad()
        {
            GUILayout.Label(saves.Count == 0 ? "There is no saved game yet." : "Pick a game to load.");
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
            GUILayout.Label(saveProblem);
            if (MenuButton("Back")) Back();
        }

        private void DrawSave()
        {
            GUILayout.Label("Name");
            saveName = GUILayout.TextField(saveName, 80, GUILayout.Height(28f));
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
            saveProblem = LoadSavedGame(name) ?? "";
            if (saveProblem != "") return;
            message = $"Loaded {name}.";
            Play();
        }

        private void Delete(string name)
        {
            deleting = null;
            try
            {
                Slots.Delete(name);
                saveProblem = "";
            }
            catch (SaveException error)
            {
                saveProblem = error.Message;
            }
            saves = Slots.List();
        }
    }
}
