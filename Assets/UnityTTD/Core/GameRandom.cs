using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// Random numbers whose position can be saved, so that a loaded game carries on exactly as
    /// the saved one would have. Use this, not System.Random, for anything that happens during play.
    /// </summary>
    internal sealed class GameRandom : Random
    {
        public ulong State { get; set; }

        public GameRandom(int seed) => State = unchecked((ulong)seed);

        /// <summary>SplitMix64.</summary>
        private ulong NextBits()
        {
            unchecked
            {
                ulong z = State += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        protected override double Sample() => (NextBits() >> 11) * (1.0 / (1UL << 53));
        public override double NextDouble() => Sample();
        public override int Next() => (int)(Sample() * int.MaxValue);
        public override int Next(int maxValue) => Next(0, maxValue);

        public override int Next(int minValue, int maxValue)
        {
            if (maxValue < minValue) throw new ArgumentOutOfRangeException(nameof(maxValue));
            return (int)(minValue + (long)(Sample() * ((long)maxValue - minValue)));
        }

        public override void NextBytes(byte[] buffer)
        {
            for (int i = 0; i < buffer.Length; i++) buffer[i] = (byte)NextBits();
        }
    }
}
