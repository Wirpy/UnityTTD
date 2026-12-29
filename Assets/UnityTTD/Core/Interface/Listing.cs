using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Sorting and filtering for the lists in the windows.</summary>
    public static class Listing
    {
        /// <summary>Compares names with the numbers in them as numbers, so that 2 comes before 10.</summary>
        public static int Natural(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int from = i, other = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    string first = a.Substring(from, i - from).TrimStart('0'), second = b.Substring(other, j - other).TrimStart('0');
                    int order = first.Length != second.Length ? first.Length - second.Length : string.CompareOrdinal(first, second);
                    if (order != 0) return order;
                    continue;
                }
                int letters = char.ToUpperInvariant(a[i]) - char.ToUpperInvariant(b[j]);
                if (letters != 0) return letters;
                i++;
                j++;
            }
            return (a.Length - i) - (b.Length - j);
        }

        /// <summary>
        /// The items whose text holds every word of the filter, sorted by the key. Items with the
        /// same key keep the order they came in, so a list does not jump about.
        /// </summary>
        public static List<T> Apply<T>(IEnumerable<T> items, Func<T, string> text, string filter,
            Func<T, IComparable> key, bool descending)
        {
            var words = (filter ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var kept = new List<(T item, IComparable key, int place)>();
            foreach (var item in items)
            {
                if (words.Length > 0)
                {
                    string haystack = text(item);
                    bool all = true;
                    foreach (var word in words) all &= haystack.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!all) continue;
                }
                kept.Add((item, key?.Invoke(item), kept.Count));
            }
            kept.Sort((a, b) =>
            {
                int order = a.key == null ? 0 : a.key is string s ? string.Compare(s, (string)b.key, StringComparison.OrdinalIgnoreCase) : a.key.CompareTo(b.key);
                if (descending) order = -order;
                return order != 0 ? order : a.place.CompareTo(b.place);
            });
            return kept.ConvertAll(k => k.item);
        }
    }
}
