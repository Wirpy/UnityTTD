using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Mods are folders of data in the game's data folder. They add to or change what new games
    /// are made from; they hold no code.
    /// </summary>
    public partial class GameRunner
    {
        private string contentProblem = "";

        private static string ModsFolder => Path.Combine(Application.persistentDataPath, "mods");

        /// <summary>The mods in use, in order of name. A folder starting with "_" is left out.</summary>
        private static List<string> ModFolders()
        {
            var mods = new List<string>();
            try
            {
                if (!Directory.Exists(ModsFolder)) return mods;
                foreach (var folder in Directory.GetDirectories(ModsFolder))
                {
                    if (!Path.GetFileName(folder).StartsWith("_", StringComparison.Ordinal)) mods.Add(folder);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning(e.Message);
            }
            mods.Sort(StringComparer.OrdinalIgnoreCase);
            return mods;
        }

        /// <summary>The text of a mod's file, or null if it has none.</summary>
        private static string ModFile(string mod, string name)
        {
            var path = Path.Combine(mod, name);
            try
            {
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning(e.Message);
                return null;
            }
        }

        private static void ApplyModSettings(GameSettings settings)
        {
            foreach (var mod in ModFolders())
            {
                var text = ModFile(mod, "settings.json");
                if (text == null) continue;
                try
                {
                    JsonUtility.FromJsonOverwrite(text, settings);
                }
                catch (ArgumentException error)
                {
                    Debug.LogWarning($"Mod {Path.GetFileName(mod)}: settings.json could not be read: {error.Message}");
                }
            }
        }

        /// <summary>
        /// Reads content.json and lays each mod's over it. A mod with a mistake is left out; if the
        /// game's own file has one, the game starts without industries. Either way it says why.
        /// </summary>
        private Content LoadContent(string climate)
        {
            contentProblem = "";
            // Each climate but the temperate one has its own list.
            var list = climate == "temperate" || string.IsNullOrEmpty(climate) ? "content" : "content_" + climate;
            var file = Resources.Load<TextAsset>(list);
            var content = file == null ? new Content() : ReadContent(file.text, list + ".json") ?? new Content();
            foreach (var mod in ModFolders())
            {
                var text = ModFile(mod, "content.json");
                if (text == null) continue;
                var name = "Mod " + Path.GetFileName(mod);
                Content added;
                try
                {
                    added = JsonUtility.FromJson<Content>(text);
                }
                catch (ArgumentException error)
                {
                    contentProblem = $"{name} could not be read: {error.Message}";
                    continue;
                }
                // Judged together with what it adds to, since it may use the game's cargo.
                var both = new Content { cargo = content.cargo, industries = content.industries };
                both.Add(added);
                var problems = both.Problems();
                if (problems.Count == 0) content = both;
                else contentProblem = $"{name}: {string.Join(" ", problems)}";
            }
            return content;
        }

        private Content ReadContent(string text, string name)
        {
            try
            {
                var content = JsonUtility.FromJson<Content>(text);
                var problems = content.Problems();
                if (problems.Count == 0) return content;
                contentProblem = $"{name}: {string.Join(" ", problems)}";
            }
            catch (ArgumentException error)
            {
                contentProblem = $"{name} could not be read: {error.Message}";
            }
            return null;
        }
    }
}
