using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Which tune plays next. As in OpenTTD there is a list of every tune and two of the player's
    /// own, and any of them can be shuffled.
    /// </summary>
    public class Playlist
    {
        public const int All = 0, Custom1 = 1, Custom2 = 2;

        private readonly SoundOptions options;
        private readonly IReadOnlyList<string> tunes;
        private readonly Random dice;

        /// <summary>The number of the tune that is playing, among all of them.</summary>
        public int Current { get; private set; }

        public Playlist(SoundOptions options, IReadOnlyList<string> tunes, int seed = 0)
        {
            this.options = options;
            this.tunes = tunes;
            dice = new Random(seed);
            var chosen = Chosen();
            Current = chosen.Count > 0 ? chosen[0] : 0;
        }

        public IReadOnlyList<string> Tunes => tunes;

        /// <summary>The tunes of the list being played, in order. An empty list of one's own plays them all.</summary>
        public List<int> Chosen()
        {
            var result = new List<int>();
            var own = options.playlist == Custom1 ? options.custom1 : options.playlist == Custom2 ? options.custom2 : null;
            if (own != null)
            {
                foreach (var name in own)
                {
                    for (int i = 0; i < tunes.Count; i++)
                    {
                        if (tunes[i] != name) continue;
                        result.Add(i);
                        break;
                    }
                }
            }
            if (result.Count == 0)
            {
                for (int i = 0; i < tunes.Count; i++) result.Add(i);
            }
            return result;
        }

        public void Pick(int tune) => Current = Math.Max(0, Math.Min(tunes.Count - 1, tune));

        public void Next() => Step(1);

        public void Previous() => Step(-1);

        private void Step(int by)
        {
            var chosen = Chosen();
            int at = chosen.IndexOf(Current);
            if (options.shuffle && chosen.Count > 1)
            {
                // Any but the one just heard.
                int pick = dice.Next(chosen.Count - (at >= 0 ? 1 : 0));
                if (at >= 0 && pick >= at) pick++;
                Current = chosen[pick];
                return;
            }
            if (at < 0) at = by > 0 ? -1 : 0;
            Current = chosen[(at + by + chosen.Count) % chosen.Count];
        }

        public bool InList(int list, int tune) => Array.IndexOf(List(list), tunes[tune]) >= 0;

        /// <summary>Puts a tune on one of the player's own lists, or takes it off.</summary>
        public void Toggle(int list, int tune)
        {
            var own = new List<string>(List(list));
            if (!own.Remove(tunes[tune])) own.Add(tunes[tune]);
            if (list == Custom1) options.custom1 = own.ToArray();
            else if (list == Custom2) options.custom2 = own.ToArray();
        }

        private string[] List(int list) => (list == Custom1 ? options.custom1 : options.custom2) ?? new string[0];
    }
}
