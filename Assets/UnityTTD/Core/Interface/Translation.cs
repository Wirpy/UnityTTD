using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Text in another language, looked up by the English. A language file has one "English=Other"
    /// to a line; lines starting with # are comments. What is missing stays English.
    /// </summary>
    public sealed class Translation
    {
        private readonly Dictionary<string, string> words = new Dictionary<string, string>();

        public static readonly Translation English = new Translation();

        public IReadOnlyCollection<string> Keys => words.Keys;

        public string this[string english] => english != null && words.TryGetValue(english, out var other) ? other : english;

        public static Translation Parse(string file)
        {
            var translation = new Translation();
            foreach (var raw in (file ?? "").Split('\n'))
            {
                var line = raw.Trim().TrimStart('﻿');
                int at = line.IndexOf('=');
                if (line.StartsWith("#") || at <= 0 || at == line.Length - 1) continue;
                translation.words[line.Substring(0, at)] = line.Substring(at + 1);
            }
            return translation;
        }
    }
}
