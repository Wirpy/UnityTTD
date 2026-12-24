namespace UnityTTD.Core
{
    // The scenario editor's actions. Each is refused outside the editor.

    public sealed class EditWaterCommand : Command
    {
        public TileCoord Tile;
        public bool Water;

        public EditWaterCommand()
        {
        }

        public EditWaterCommand(TileCoord tile, bool water)
        {
            Tile = tile;
            Water = water;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.EditWater(Tile, Water);
    }

    public sealed class EditHouseCommand : Command
    {
        public TileCoord Tile;

        public EditHouseCommand()
        {
        }

        public EditHouseCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.EditHouse(Tile);
    }

    public sealed class EditIndustryCommand : Command
    {
        public string Industry;
        public TileCoord Tile;

        public EditIndustryCommand()
        {
        }

        public EditIndustryCommand(string industry, TileCoord tile)
        {
            Industry = industry;
            Tile = tile;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.EditIndustry(Industry, Tile);
    }

    public sealed class EditRemoveIndustryCommand : Command
    {
        public TileCoord Tile;

        public EditRemoveIndustryCommand()
        {
        }

        public EditRemoveIndustryCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.EditRemoveIndustry(Tile);
    }

    public sealed class EditStartYearCommand : Command
    {
        public int Year;

        public EditStartYearCommand()
        {
        }

        public EditStartYearCommand(int year)
        {
            Year = year;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.EditStartYear(Year);
    }

    public sealed class EditAddGoalCommand : Command
    {
        public string Kind;
        public int Target;
        public int BeforeYear;

        public EditAddGoalCommand()
        {
        }

        public EditAddGoalCommand(string kind, int target, int beforeYear)
        {
            Kind = kind;
            Target = target;
            BeforeYear = beforeYear;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.EditAddGoal(Kind, Target, BeforeYear);
    }

    public sealed class EditClearGoalsCommand : Command
    {
        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.EditClearGoals();
    }
}
