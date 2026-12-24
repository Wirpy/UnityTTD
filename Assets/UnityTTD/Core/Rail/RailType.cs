namespace UnityTTD.Core
{
    /// <summary>The kinds of rail, as in OpenTTD.</summary>
    public enum RailType
    {
        Rail,
        /// <summary>Rail with wires over it. Other engines can run on it too.</summary>
        Electric,
        Monorail,
        Maglev,
    }

    public static class RailTypes
    {
        /// <summary>Whether an engine made for one kind of rail can run on another.</summary>
        public static bool Runs(RailType engine, RailType track) =>
            engine == track || (engine == RailType.Rail && track == RailType.Electric);

        /// <summary>What a piece costs, in eighths of what plain rail costs. OpenTTD's multipliers.</summary>
        public static int CostEighths(RailType type) =>
            type == RailType.Electric ? 12 : type == RailType.Monorail ? 16 : type == RailType.Maglev ? 24 : 8;
    }
}
