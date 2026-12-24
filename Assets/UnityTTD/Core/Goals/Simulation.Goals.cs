using System;

namespace UnityTTD.Core
{
    /// <summary>The goals of this game and how they stand. They are checked at each month's end.</summary>
    public partial class Simulation
    {
        private GoalState[] goalStates;

        public GoalState GoalStateOf(int index) => goalStates[index];

        private void StartGoals() => goalStates = new GoalState[Settings.goals.Length];

        /// <summary>How far the company has got towards a goal, in the goal's own units.</summary>
        public double GoalProgress(Goal goal)
        {
            switch (goal.kind)
            {
                case Goal.Income:
                    return Company.ThisYear[FinanceCategory.TransportIncome];
                case Goal.Houses:
                    int houses = 0;
                    foreach (var town in Towns) houses += town.Houses;
                    return houses;
                case Goal.Stations:
                    int stations = truckStops.Count;
                    foreach (var _ in Stations) stations++;
                    return stations;
                default:
                    return Company.Money - Company.Loan;
            }
        }

        private void CheckGoals()
        {
            for (int i = 0; i < goalStates.Length; i++)
            {
                if (goalStates[i] != GoalState.Open) continue;
                var goal = Settings.goals[i];
                bool late = goal.beforeYear > 0 && Calendar.Date.Year >= goal.beforeYear;
                // On the first day of the deadline year, December's work still counts.
                bool lastChance = late && Calendar.Date.Year == goal.beforeYear && Calendar.Date.Month == 1;
                if ((!late || lastChance) && GoalProgress(goal) >= goal.target)
                {
                    goalStates[i] = GoalState.Met;
                    Cargo.Announce($"Goal met: {goal.Describe()}.");
                }
                else if (late)
                {
                    goalStates[i] = GoalState.Missed;
                    Cargo.Announce($"Goal missed: {goal.Describe()}.");
                }
            }
        }
    }
}
