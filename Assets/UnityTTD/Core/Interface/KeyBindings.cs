using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The shortcut keys a player has changed. A key is written as "F1" or "Shift+T", and an empty
    /// string is no key at all. Keys are only in each other's way within one context, such as one
    /// toolbar: elsewhere the more particular one wins.
    /// </summary>
    public sealed class KeyBindings
    {
        private readonly Dictionary<string, string> changed = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>A thing a key can do: what it is, where it applies, and its key if not changed.</summary>
        public readonly struct Entry
        {
            public readonly string Context, Id, Default;

            public Entry(string context, string id, string usual)
            {
                Context = context;
                Id = id;
                Default = usual;
            }
        }

        private static string Name(in Entry entry) => entry.Context + "/" + entry.Id;

        public string KeyOf(in Entry entry) => changed.TryGetValue(Name(entry), out var key) ? key : entry.Default;

        public bool IsChanged(in Entry entry) => changed.ContainsKey(Name(entry));

        private void Put(in Entry entry, string key)
        {
            if (key == entry.Default) changed.Remove(Name(entry));
            else changed[Name(entry)] = key;
        }

        /// <summary>
        /// Gives an entry a key, taking it from whatever else had it in the same context. Returns
        /// those that lost it.
        /// </summary>
        public List<Entry> Assign(IEnumerable<Entry> all, in Entry target, string key)
        {
            var lost = new List<Entry>();
            foreach (var other in all)
            {
                if (key == "" || other.Context != target.Context || other.Id == target.Id || KeyOf(other) != key) continue;
                Put(other, "");
                lost.Add(other);
            }
            Put(target, key);
            return lost;
        }

        public void Reset() => changed.Clear();

        public string[] Write()
        {
            var lines = new List<string>();
            foreach (var pair in changed) lines.Add(pair.Key + "=" + pair.Value);
            lines.Sort(StringComparer.Ordinal);
            return lines.ToArray();
        }

        public void Read(string[] lines)
        {
            changed.Clear();
            foreach (var line in lines ?? new string[0])
            {
                // The name may hold no '=', but the key "=" itself does.
                int at = line.IndexOf('=');
                if (at > 0) changed[line.Substring(0, at)] = line.Substring(at + 1);
            }
        }
    }
}
