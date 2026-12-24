using System;

namespace UnityTTD.Core
{
    /// <summary>Something to aim for, set by a scenario or in settings.json.</summary>
    [Serializable]
    public class Goal
    {
        /// <summary>Cash less the loan.</summary>
        public const string Money = "money";
        /// <summary>What deliveries have earned so far this year.</summary>
        public const string Income = "income";
        /// <summary>Houses in all towns together.</summary>
        public const string Houses = "houses";
        /// <summary>Stops, stations and truck stops.</summary>
        public const string Stations = "stations";

        public static readonly string[] Kinds = { Money, Income, Houses, Stations };

        public string kind = Money;
        public int target;
        /// <summary>Met before this year begins, or missed. 0 is no deadline.</summary>
        public int beforeYear;

        public string Describe()
        {
            string what = kind == Income ? $"Earn {target:N0} from deliveries in one year"
                : kind == Houses ? $"Grow the towns to {target:N0} houses"
                : kind == Stations ? $"Build {target:N0} stops and stations"
                : $"Have {target:N0} in money after the loan";
            return beforeYear > 0 ? $"{what} before {beforeYear}" : what;
        }
    }

    public enum GoalState
    {
        Open,
        Met,
        Missed,
    }
}
