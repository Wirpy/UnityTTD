using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Names for towns, made up by us: a short list first, then pieces put together.</summary>
    internal static class TownNames
    {
        private static readonly string[] Whole =
            { "Norby", "Suthwick", "Aldham", "Birchford", "Coldbrook", "Dunmere", "Elmstead", "Fairholm", "Grimsby Edge", "Hartwell", "Ivybridge", "Kettleby" };

        private static readonly string[] Starts =
            { "Ash", "Bram", "Carl", "Deep", "Fern", "Glen", "Hazel", "King", "Lang", "Marl", "Oak", "Pen", "Raven", "Stan", "Thorn", "Wether", "Whit", "Wind", "Wolf", "Yar" };

        private static readonly string[] Ends =
            { "bury", "by", "cote", "dale", "field", "ford", "ham", "ley", "mouth", "stead", "ton", "wick", "worth" };

        /// <summary>A name none of these towns has. The next function gives a number below the one it gets.</summary>
        public static string Pick(IReadOnlyList<Town> towns, Func<int, int> next)
        {
            bool Taken(string name)
            {
                foreach (var town in towns)
                {
                    if (town.Name == name) return true;
                }
                return false;
            }

            // Past this many towns every name below is spoken for, and large maps have thousands.
            if (towns.Count >= Whole.Length + Starts.Length * Ends.Length + 2) return $"Town {towns.Count + 1}";

            int first = next(Whole.Length);
            for (int i = 0; i < Whole.Length; i++)
            {
                var name = Whole[(first + i) % Whole.Length];
                if (!Taken(name)) return name;
            }

            int count = Starts.Length * Ends.Length;
            first = next(count);
            for (int i = 0; i < count; i++)
            {
                int at = (first + i) % count;
                var name = Starts[at / Ends.Length] + Ends[at % Ends.Length];
                if (!Taken(name)) return name;
            }
            return $"Town {towns.Count + 1}";
        }
    }
}
