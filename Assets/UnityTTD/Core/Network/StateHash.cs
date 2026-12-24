using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A fingerprint of everything a save holds, to tell whether two computers have the same
    /// game. It works from the values, not from text, which differs between runtimes.
    /// </summary>
    public static class StateHash
    {
        private const ulong Start = 14695981039346656037UL, Prime = 1099511628211UL;

        public static long Of(Simulation simulation)
        {
            ulong hash = Start;
            Add(ref hash, simulation.ToSave().Values);
            return unchecked((long)hash);
        }

        private static void Add(ref ulong hash, object value)
        {
            switch (value)
            {
                case null:
                    Mix(ref hash, 0);
                    break;
                case bool flag:
                    Mix(ref hash, flag ? 2UL : 1UL);
                    break;
                case long number:
                    Mix(ref hash, unchecked((ulong)number));
                    break;
                case double number:
                    Mix(ref hash, unchecked((ulong)BitConverter.DoubleToInt64Bits(number)));
                    break;
                case string text:
                    Mix(ref hash, (ulong)text.Length);
                    foreach (var c in text) Mix(ref hash, c);
                    break;
                case Dictionary<string, object> values:
                    Mix(ref hash, (ulong)values.Count);
                    foreach (var pair in values)
                    {
                        Add(ref hash, pair.Key);
                        Add(ref hash, pair.Value);
                    }
                    break;
                case List<object> items:
                    Mix(ref hash, (ulong)items.Count);
                    foreach (var item in items) Add(ref hash, item);
                    break;
                default:
                    throw new InvalidOperationException($"A save cannot hold a {value.GetType().Name}.");
            }
        }

        private static void Mix(ref ulong hash, ulong bits) => hash = unchecked((hash ^ bits) * Prime);
    }
}
