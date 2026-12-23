using System.IO;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Saving the running game and loading a saved one.</summary>
    public partial class GameRunner
    {
        private SaveSlots slots;

        /// <summary>The player's saved games.</summary>
        public SaveSlots Slots => slots ?? (slots = new SaveSlots(Path.Combine(Application.persistentDataPath, "saves")));

        /// <summary>Saves the running game. Returns null, or what to tell the player went wrong.</summary>
        public string SaveGameAs(string name)
        {
            try
            {
                Slots.Save(name, simulation);
                return null;
            }
            catch (SaveException error)
            {
                Debug.LogWarning(error);
                return error.Message;
            }
        }

        /// <summary>
        /// Puts a saved game in place of the running one. Returns null, or what to tell the player
        /// went wrong, in which case the running game is left as it was.
        /// </summary>
        public string LoadSavedGame(string name)
        {
            try
            {
                Begin(Slots.Load(name));
                return null;
            }
            catch (SaveException error)
            {
                Debug.LogWarning(error);
                return error.Message;
            }
        }

        private void DrawSaveButtons()
        {
            if (GUILayout.Button("Save"))
            {
                var name = SaveSlots.DefaultName(simulation);
                message = SaveGameAs(name) ?? $"Saved as {name}.";
            }
            if (GUILayout.Button("Load latest"))
            {
                var saves = Slots.List();
                if (saves.Count == 0) message = "There is no saved game yet.";
                else message = LoadSavedGame(saves[0].Name) ?? $"Loaded {saves[0].Name}.";
            }
        }
    }
}
