using System;
using System.Collections.Generic;
using System.IO;

namespace UnityTTD.Core
{
    /// <summary>One saved game on disk.</summary>
    public readonly struct SaveInfo
    {
        public string Name { get; }
        public DateTime SavedAt { get; }

        internal SaveInfo(string name, DateTime savedAt)
        {
            Name = name;
            SavedAt = savedAt;
        }
    }

    /// <summary>Saved games as named files in one folder.</summary>
    public class SaveSlots
    {
        private const string Extension = ".uttd";
        private const int LongestName = 80;
        private readonly string folder;

        public SaveSlots(string folder) => this.folder = folder;

        /// <summary>A name from the game's date, such as "1 Jan 1950".</summary>
        public static string DefaultName(Simulation simulation) =>
            simulation.Calendar.Date.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Newest first.</summary>
        public IReadOnlyList<SaveInfo> List()
        {
            var saves = new List<SaveInfo>();
            if (!Directory.Exists(folder)) return saves;
            foreach (var path in Directory.GetFiles(folder, "*" + Extension))
            {
                saves.Add(new SaveInfo(Path.GetFileNameWithoutExtension(path), File.GetLastWriteTime(path)));
            }
            saves.Sort((a, b) => b.SavedAt.CompareTo(a.SavedAt));
            return saves;
        }

        public bool Exists(string name) => File.Exists(PathOf(name));

        /// <summary>Saves under this name, replacing any earlier save that has it.</summary>
        public void Save(string name, Simulation simulation)
        {
            var path = PathOf(name);
            var data = SaveGame.Write(simulation);
            Try("save", name, () =>
            {
                Directory.CreateDirectory(folder);
                // Write beside it first, so a failure never spoils the earlier save.
                var fresh = path + ".new";
                File.WriteAllBytes(fresh, data);
                if (File.Exists(path)) File.Replace(fresh, path, null);
                else File.Move(fresh, path);
            });
        }

        public Simulation Load(string name)
        {
            var path = PathOf(name);
            byte[] data = null;
            Try("load", name, () => data = File.ReadAllBytes(path));
            return SaveGame.Read(data);
        }

        public void Delete(string name)
        {
            var path = PathOf(name);
            Try("delete", name, () => File.Delete(path));
        }

        private string PathOf(string name)
        {
            name = (name ?? "").Trim();
            // The same rules everywhere, so that a save can be copied to another computer.
            if (name.Length == 0 || name.Length > LongestName || name.IndexOfAny(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }) >= 0
                || name[0] == '.' || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new SaveException("Pick a shorter or simpler name, without / \\ : * ? \" < > |.");
            }
            return Path.Combine(folder, name + Extension);
        }

        private static void Try(string what, string name, Action action)
        {
            try
            {
                action();
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                throw new SaveException($"Could not {what} \"{name}\": {error.Message}", error);
            }
        }
    }
}
