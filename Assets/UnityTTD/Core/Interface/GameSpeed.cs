namespace UnityTTD.Core
{
    /// <summary>The speeds a game can be run at, and how time on the clock becomes steps of the game.</summary>
    public static class GameSpeed
    {
        public static readonly int[] Choices = { 1, 2, 4, 8, 16 };

        /// <summary>The most time one drawn frame may bring, so that a hitch is not followed by a leap.</summary>
        public const float LongestFrame = 0.1f;

        /// <summary>How long one frame may spend on steps before the screen gets its turn.</summary>
        public const double StepMilliseconds = 50;

        /// <summary>The next fast forward speed up, stopping at the fastest.</summary>
        public static int Faster(int now)
        {
            foreach (int one in Choices)
            {
                if (one > now) return one;
            }
            return Choices[Choices.Length - 1];
        }

        /// <summary>The next fast forward speed down. Normal speed is not one, so it stops above it.</summary>
        public static int Slower(int now)
        {
            for (int i = Choices.Length - 1; i > 0; i--)
            {
                if (Choices[i] < now) return Choices[i];
            }
            return Choices[1];
        }

        /// <summary>
        /// Whether the computer is not managing the speed asked for. The measure is of the last
        /// second, so it is only worth believing a while after the speed was chosen.
        /// </summary>
        public static bool FallsShort(float asked, double reached, double secondsSinceChosen) =>
            asked > 0f && secondsSinceChosen > 2 && reached < asked * 0.85;
    }
}
