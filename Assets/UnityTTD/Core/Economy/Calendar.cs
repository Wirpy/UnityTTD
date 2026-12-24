using System;

namespace UnityTTD.Core
{
    /// <summary>Turns simulation steps into game dates.</summary>
    public partial class Calendar
    {
        /// <summary>Simulation steps since the day began.</summary>
        internal int StepsToday => stepsToday;

        private readonly int stepsPerDay;
        private int stepsToday;

        public DateTime Date { get; private set; }

        public Calendar(int startYear, float daySeconds)
        {
            Date = new DateTime(Math.Max(1, Math.Min(9000, startYear)), 1, 1);
            stepsPerDay = Math.Max(1, (int)Math.Round(daySeconds / Simulation.StepSeconds));
        }

        /// <summary>Counts one step. Returns true when it starts a new day.</summary>
        internal bool Step()
        {
            if (++stepsToday < stepsPerDay) return false;
            stepsToday = 0;
            Date = Date.AddDays(1);
            return true;
        }
    }
}
