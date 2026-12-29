using System;

namespace UnityTTD.Core
{
    /// <summary>The sorts of thing that can each be seen through or hidden, in OpenTTD's order.</summary>
    public enum SeeKind { Signs, Trees, Houses, Industries, Buildings, Bridges, Structures, Wires, Sums }

    public enum SeeMode { Solid, SeeThrough, Hidden }

    /// <summary>How one player sees each sort of thing. Nothing here changes the game.</summary>
    public sealed class SeeOptions
    {
        public static readonly string[] Names =
            { "Signs", "Trees", "Houses", "Industries", "Stations and depots", "Bridges", "Statues and masts", "Wires over electric rail", "Income and cost text" };

        public static int Count => Names.Length;

        private readonly SeeMode[] modes = new SeeMode[Names.Length];
        private readonly bool[] locked = new bool[Names.Length];

        public SeeMode this[SeeKind kind] => modes[(int)kind];
        public bool Locked(SeeKind kind) => locked[(int)kind];

        /// <summary>Text has nothing left once hidden, and is switched off in the options instead.</summary>
        public static bool CanHide(SeeKind kind) => kind != SeeKind.Sums;

        public void Set(SeeKind kind, SeeMode mode) => modes[(int)kind] = mode == SeeMode.Hidden && !CanHide(kind) ? SeeMode.SeeThrough : mode;

        public void Lock(SeeKind kind, bool on) => locked[(int)kind] = on;

        /// <summary>One press: see through it, or back to solid.</summary>
        public void Toggle(SeeKind kind) => modes[(int)kind] = modes[(int)kind] == SeeMode.Solid ? SeeMode.SeeThrough : SeeMode.Solid;

        /// <summary>
        /// As OpenTTD's X key: everything not locked becomes solid if any of it is not, and is
        /// otherwise made see-through.
        /// </summary>
        public void ToggleAll()
        {
            bool any = false;
            for (int i = 0; i < modes.Length; i++) any |= !locked[i] && modes[i] != SeeMode.Solid;
            for (int i = 0; i < modes.Length; i++)
            {
                if (!locked[i]) modes[i] = any ? SeeMode.Solid : SeeMode.SeeThrough;
            }
        }

        /// <summary>One digit for each sort, and a plus where it is locked, to keep between games.</summary>
        public string Write()
        {
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < modes.Length; i++) text.Append((int)modes[i]).Append(locked[i] ? "+" : "");
            return text.ToString();
        }

        public void Read(string text)
        {
            int at = 0;
            foreach (var letter in text ?? "")
            {
                if (letter == '+')
                {
                    if (at > 0) locked[at - 1] = true;
                    continue;
                }
                if (at >= modes.Length) break;
                int mode = letter - '0';
                Set((SeeKind)at, mode >= 0 && mode <= 2 ? (SeeMode)mode : SeeMode.Solid);
                locked[at++] = false;
            }
        }
    }
}
