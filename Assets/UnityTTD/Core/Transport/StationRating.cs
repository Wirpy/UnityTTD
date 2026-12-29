using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// How much people like a stop, from 0 to 255, following OpenTTD: frequent pickups,
    /// short queues, fast vehicles and new vehicles raise it, and it moves only slowly.
    /// </summary>
    public static class StationRating
    {
        public const int Initial = 175;
        public const int Maximum = 255;
        private const int LargestChange = 2;

        public static int Next(int current, int periodsSincePickup, int waiting, int vehicleAgeYears, int vehicleSpeed = 0, int bonus = 0, bool byShip = false)
        {
            // As in OpenTTD, a station last served by ship is forgiven four times as long a wait.
            if (byShip) periodsSincePickup /= 4;
            int target = PickupScore(periodsSincePickup) + QueueScore(waiting) + AgeScore(vehicleAgeYears) + SpeedScore(vehicleSpeed) - 90 + bonus;
            target = Math.Max(0, Math.Min(Maximum, target));
            return current + Math.Max(-LargestChange, Math.Min(LargestChange, target - current));
        }

        /// <summary>
        /// How many of those waiting give up at one rating update. OpenTTD rolls dice for this;
        /// we take the average, so the same game always plays out the same way.
        /// </summary>
        public static float GivingUp(int rating, int waiting)
        {
            float leaving = 0f;
            if (rating <= 64 && waiting >= 100) leaving += waiting < 200 ? 4.5f : 16.5f;
            if (rating <= 127) leaving += 2.5f * (128 - rating) / 128f;
            return Math.Min(leaving, waiting);
        }

        /// <summary>Speed is on OpenTTD's scale, where the first bus does 112.</summary>
        private static int SpeedScore(int speed) => Math.Max(0, speed - 85) / 4;

        private static int PickupScore(int periods) =>
            periods <= 3 ? 130 : periods <= 6 ? 95 : periods <= 12 ? 50 : periods <= 21 ? 25 : 0;

        private static int QueueScore(int waiting) =>
            waiting <= 100 ? 130 : waiting <= 300 ? 120 : waiting <= 600 ? 100 : waiting <= 1000 ? 90 : waiting <= 1500 ? 55 : 0;

        private static int AgeScore(int years) => years <= 0 ? 33 : years == 1 ? 20 : years == 2 ? 10 : 0;
    }
}
