namespace UnityTTD.Core
{
    public sealed class RenameTownCommand : Command
    {
        public int Town;
        public string Name;

        public RenameTownCommand()
        {
        }

        public RenameTownCommand(int town, string name)
        {
            Town = town;
            Name = name;
        }

        protected internal override CommandResult Run(Simulation game) => game.RenameTown(Town, Name);
    }

    /// <summary>Names a depot, waypoint or buoy. An empty name takes it back.</summary>
    public sealed class RenamePlaceCommand : Command
    {
        public TileCoord Tile;
        public string Name;

        public RenamePlaceCommand()
        {
        }

        public RenamePlaceCommand(TileCoord tile, string name)
        {
            Tile = tile;
            Name = name;
        }

        protected internal override CommandResult Run(Simulation game) => game.RenamePlace(Tile, Name);
    }
}
