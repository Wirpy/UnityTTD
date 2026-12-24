using System;

namespace UnityTTD.Core
{
    /// <summary>The player's own preferences, which belong to them and not to one game.</summary>
    [Serializable]
    public class PlayerOptions
    {
        /// <summary>Minutes of play between autosaves; 0 is off.</summary>
        public int autosaveMinutes = 10;
        /// <summary>One switch for each <see cref="NewsKind"/>, in order.</summary>
        public bool[] news = { true, true, true, true, true, true };

        public bool Shows(NewsKind kind) => news == null || (int)kind >= news.Length || news[(int)kind];
    }

    /// <summary>Saves the game every so often, taking turns between a few slots.</summary>
    public class Autosave
    {
        public const int Slots = 3;

        private float played;

        /// <summary>Counts time played. True when a save is due.</summary>
        public bool Due(float seconds, int minutes)
        {
            if (minutes <= 0)
            {
                played = 0f;
                return false;
            }
            played += seconds;
            if (played < minutes * 60f) return false;
            played = 0f;
            return true;
        }

        public void Reset() => played = 0f;

        /// <summary>The next slot to write: an unused one, or else the oldest.</summary>
        public static string NextName(SaveSlots slots)
        {
            var saves = slots.List();
            string oldest = null;
            var age = DateTime.MaxValue;
            for (int i = 1; i <= Slots; i++)
            {
                var name = $"Autosave {i}";
                DateTime? saved = null;
                foreach (var save in saves)
                {
                    if (save.Name == name) saved = save.SavedAt;
                }
                if (saved == null) return name;
                if (saved >= age) continue;
                oldest = name;
                age = saved.Value;
            }
            return oldest;
        }
    }
}
