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

        private SaveSlots scenarios;
        private SaveSlots Scenarios => scenarios ?? (scenarios = new SaveSlots(Path.Combine(Application.persistentDataPath, "scenarios")));

        /// <summary>Saves the running game. Returns null, or what to tell the player went wrong.</summary>
        public string SaveGameAs(string name)
        {
            try
            {
                (simulation.Editing ? Scenarios : Slots).Save(name, simulation);
                return null;
            }
            catch (SaveException error)
            {
                Debug.LogWarning(error);
                return error.Message;
            }
        }

        /// <summary>Opens a scenario to edit it, or starts a game from it.</summary>
        private string OpenScenario(string name)
        {
            try
            {
                var scenario = Scenarios.Load(name);
                if (!editScenario) scenario.StartPlaying();
                LeaveNetworkGame();
                Begin(scenario);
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
                var loaded = Slots.Load(name);
                LeaveNetworkGame();
                Begin(loaded);
                return null;
            }
            catch (SaveException error)
            {
                Debug.LogWarning(error);
                return error.Message;
            }
        }
    }
}
