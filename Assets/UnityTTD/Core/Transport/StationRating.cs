using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// How much people like a stop, from 0 to 255, following OpenTTD: frequent pickups,
    /// short queues and new vehicles raise it, and it moves only slowly.
    /// </summary>
    public static class StationRating
    {
        public const int Initial = 175;
        public const int Maximum = 255;
        private const int LargestChange = 2;

        public static int Next(int current, int periodsSincePickup, int waiting, int vehicleAgeYears)
        {
            int target = PickupScore(periodsSincePickup) + QueueScore(waiting) + AgeScore(vehicleAgeYears) - 90;
            target = Math.Max(0, Math.Min(Maximum, target));
            return current + Math.Max(-LargestChange, Math.Min(LargestChange, target - current));
        }

        private static int PickupScore(int periods) =>
            periods <= 3 ? 130 : periods <= 6 ? 95 : periods <= 12 ? 50 : periods <= 21 ? 25 : 0;

        private static int QueueScore(int waiting) =>
            waiting <= 100 ? 130 : waiting <= 300 ? 120 : waiting <= 600 ? 100 : waiting <= 1000 ? 90 : waiting <= 1500 ? 55 : 0;

        private static int AgeScore(int years) => years <= 0 ? 33 : years == 1 ? 20 : years == 2 ? 10 : 0;
    }
}
