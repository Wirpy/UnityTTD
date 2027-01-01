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
        public bool[] news = { true, true, true, true, true, true, true, true, true };
        /// <summary>Of the kinds shown, those kept to the status bar rather than made a newspaper of.</summary>
        public bool[] tickerOnly = { false, false, false, false, false, true, false, false, false };
        /// <summary>The language file to use; empty is English.</summary>
        public string language = "";
        /// <summary>Weights in short tons (0), tonnes (1) or kilograms (2).</summary>
        public int weightUnit = 1;
        /// <summary>Heights in feet rather than metres.</summary>
        public bool heightInFeet;
        public string currency = "GBP";
        /// <summary>The size the settings screens were pulled to, or 0 for the usual one.</summary>
        public float settingsWidth, settingsHeight;
        /// <summary>Whether track that the lie of the land refuses may be built by levelling it first.</summary>
        public bool levelForTrack = true;
        public SpeedUnit speedUnit = SpeedUnit.Kmh;
        /// <summary>Names written on the map.</summary>
        public bool townNames = true;
        /// <summary>
        /// Writes the name of every town in view, over one another where they must, as OpenTTD
        /// does. Otherwise names that would overlap are left out, the larger town keeping its own.
        /// </summary>
        public bool allTownNames;
        public bool stationNames = true;
        public bool waypointNames = true;
        /// <summary>Signs and station names of other companies.</summary>
        public bool rivalSigns = true;
        /// <summary>Industry names and output, written over the map. Off, as OpenTTD writes none.</summary>
        public bool industryNames;
        /// <summary>Waiting cargo and vehicle loads, written over the map. Off, as OpenTTD writes none.</summary>
        public bool cargoLabels;
        /// <summary>The price and reach shown beside the mouse while building.</summary>
        public bool buildEstimates = true;
        /// <summary>Outline what a station would reach while it is being placed.</summary>
        public bool coverageHighlight = true;
        /// <summary>Smoke, sparks and explosions.</summary>
        public bool effects = true;
        /// <summary>Open the finances window when a year ends.</summary>
        public bool yearEndFinances = true;
        /// <summary>How fast the keys move the view, where 1 is the usual.</summary>
        public float cameraSpeed = 1f;
        public bool invertZoom;
        /// <summary>Screen pixels to one of the interface's; 0 picks by the size of the screen.</summary>
        public float interfaceScale;
        /// <summary>Text in OpenTTD's own pixel font.</summary>
        public bool pixelFont = true;
        /// <summary>Big events shown as a newspaper.</summary>
        public bool newspapers = true;
        /// <summary>What is earned and paid rising from where it happened.</summary>
        public bool floatingSums = true;
        /// <summary>A percentage over each vehicle while it loads.</summary>
        public bool loadingPercent = true;
        /// <summary>Frames a second shown in the corner.</summary>
        public bool frameCounter;
        /// <summary>OpenTTD's shortcut keys, with the arrows moving the view, rather than the first set.</summary>
        public bool openTtdKeys = true;
        /// <summary>Shortcut keys that have been changed, as <see cref="KeyBindings"/> writes them.</summary>
        public string[] keys = new string[0];
        /// <summary>What is seen through or hidden, as <see cref="SeeOptions"/> writes it.</summary>
        public string see = "";
        /// <summary>Windows that have been given another size, as "kind width height".</summary>
        public string[] windowSizes = new string[0];
        /// <summary>Models left out of the lists to buy from.</summary>
        public string[] hiddenModels = new string[0];
        /// <summary>Models called something else, as the name, a tab and the player's own name for it.</summary>
        public string[] modelNames = new string[0];

        public bool Shows(NewsKind kind) => news == null || (int)kind >= news.Length || news[(int)kind];
        public bool TickerOnly(NewsKind kind) => tickerOnly != null && (int)kind < tickerOnly.Length ? tickerOnly[(int)kind] : kind == NewsKind.Advice;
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
