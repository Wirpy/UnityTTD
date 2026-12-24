using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// Sines and powers that come out the same to the last bit on every computer, as games over a
    /// network need. Math.Sin, Math.Pow and the like pick different code on different processors,
    /// so game logic must not use them. Adding, multiplying, dividing, Sqrt, Floor and Round are
    /// safe.
    /// </summary>
    internal static class DeterministicMath
    {
        private const double QuarterTurn = Math.PI / 2.0;

        public static double Sin(double angle) => Turned(angle, 0);

        public static double Cos(double angle) => Turned(angle, 1);

        /// <summary>The value multiplied by itself a whole number of times.</summary>
        public static double Pow(double value, int times)
        {
            double result = 1.0;
            for (int i = 0; i < times; i++) result *= value;
            return result;
        }

        private static double Turned(double angle, int quarters)
        {
            double whole = Math.Round(angle / QuarterTurn);
            double rest = angle - whole * QuarterTurn;
            double square = rest * rest;
            int quarter = (((int)((long)whole % 4) + quarters) % 4 + 4) % 4;

            // Taylor series, which this close to zero are exact to the last bit or so.
            double value = (quarter & 1) == 0
                ? rest * (1 - square / 6 * (1 - square / 20 * (1 - square / 42 * (1 - square / 72
                    * (1 - square / 110 * (1 - square / 156 * (1 - square / 210)))))))
                : 1 - square / 2 * (1 - square / 12 * (1 - square / 30 * (1 - square / 56
                    * (1 - square / 90 * (1 - square / 132 * (1 - square / 182 * (1 - square / 240)))))));
            return quarter < 2 ? value : -value;
        }
    }
}
