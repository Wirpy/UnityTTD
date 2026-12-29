namespace UnityTTD.Core
{
    // What only a sandbox game does. Scripts may not use these: their names say so.

    public sealed class SandboxSetYearCommand : Command
    {
        public int Year;

        public SandboxSetYearCommand()
        {
        }

        public SandboxSetYearCommand(int year)
        {
            Year = year;
        }

        protected internal override CommandResult Run(Simulation game) => game.SetYear(Year);
    }

    public sealed class SandboxSwitchCompanyCommand : Command
    {
        public int To;

        public SandboxSwitchCompanyCommand()
        {
        }

        public SandboxSwitchCompanyCommand(int to)
        {
            To = to;
        }

        /// <summary>So that a player can leave a company that has closed.</summary>
        protected internal override bool AllowedWhenClosed => true;

        protected internal override CommandResult Run(Simulation game) => game.SwitchCompany(To);
    }

    public sealed class SandboxSetProductionCommand : Command
    {
        public TileCoord Tile;
        public int Rate;

        public SandboxSetProductionCommand()
        {
        }

        public SandboxSetProductionCommand(TileCoord tile, int rate)
        {
            Tile = tile;
            Rate = rate;
        }

        protected internal override CommandResult Run(Simulation game) => game.SetProduction(Tile, Rate);
    }
}
