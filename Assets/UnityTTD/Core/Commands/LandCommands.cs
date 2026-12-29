namespace UnityTTD.Core
{
    // The commands of the land tools. See Command for how to add one.

    public sealed class LevelLandCommand : Command
    {
        public TileCoord From;
        public TileCoord To;
        public bool Diagonal;
        public int Height;

        public LevelLandCommand()
        {
        }

        public LevelLandCommand(TileCoord from, TileCoord to, int height)
        {
            From = from;
            To = to;
            Height = height;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.LevelLand(From, To, Height, Diagonal);
    }

    public sealed class PlantTreesCommand : Command
    {
        public TileCoord From;
        public TileCoord To;
        public bool Diagonal;
        /// <summary>The kind of tree, or -1 for a mixed wood.</summary>
        public int Species = -1;

        public PlantTreesCommand()
        {
        }

        public PlantTreesCommand(TileCoord from, TileCoord to)
        {
            From = from;
            To = to;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.PlantTrees(From, To, Diagonal, Species);
    }

    public sealed class ScatterForestCommand : Command
    {
        public TileCoord Centre;
        public int Species = -1;

        public ScatterForestCommand()
        {
        }

        public ScatterForestCommand(TileCoord centre, int species)
        {
            Centre = centre;
            Species = species;
        }

        protected internal override bool AllowedInEditor => true;
        protected internal override CommandResult Run(Simulation game) => game.ScatterForest(Centre, Species);
    }

    public sealed class BuyLandCommand : Command
    {
        public TileCoord From;
        public TileCoord To;
        public bool Diagonal;

        public BuyLandCommand()
        {
        }

        public BuyLandCommand(TileCoord from, TileCoord to)
        {
            From = from;
            To = to;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuyLand(From, To, Diagonal);
    }

    public sealed class SellLandCommand : Command
    {
        public TileCoord Tile;

        public SellLandCommand()
        {
        }

        public SellLandCommand(TileCoord tile)
        {
            Tile = tile;
        }

        protected internal override CommandResult Run(Simulation game) => game.SellLand(Tile);
    }

    public sealed class PlaceSignCommand : Command
    {
        public TileCoord Tile;
        public string Text;

        public PlaceSignCommand()
        {
        }

        public PlaceSignCommand(TileCoord tile, string text)
        {
            Tile = tile;
            Text = text;
        }

        protected internal override CommandResult Run(Simulation game) => game.PlaceSign(Tile, Text);
    }

    public sealed class RenameSignCommand : Command
    {
        public int Id;
        public string Text;

        public RenameSignCommand()
        {
        }

        public RenameSignCommand(int id, string text)
        {
            Id = id;
            Text = text;
        }

        protected internal override CommandResult Run(Simulation game) => game.RenameSign(Id, Text);
    }

    public sealed class BuildHeadquartersCommand : Command
    {
        public TileCoord Corner;

        public BuildHeadquartersCommand()
        {
        }

        public BuildHeadquartersCommand(TileCoord corner)
        {
            Corner = corner;
        }

        protected internal override CommandResult Run(Simulation game) => game.BuildHeadquarters(Corner);
    }

    public sealed class SetCompanyColourCommand : Command
    {
        public CompanyColour Colour;

        public SetCompanyColourCommand()
        {
        }

        public SetCompanyColourCommand(CompanyColour colour)
        {
            Colour = colour;
        }

        protected internal override CommandResult Run(Simulation game) => game.SetCompanyColour(Colour);
    }

    public sealed class SetCompanyNameCommand : Command
    {
        public string Name;

        public SetCompanyNameCommand()
        {
        }

        public SetCompanyNameCommand(string name)
        {
            Name = name;
        }

        protected internal override CommandResult Run(Simulation game) => game.SetCompanyName(Name);
    }

    public sealed class SetManagerNameCommand : Command
    {
        public string Name;

        public SetManagerNameCommand()
        {
        }

        public SetManagerNameCommand(string name)
        {
            Name = name;
        }

        protected internal override CommandResult Run(Simulation game) => game.SetManagerName(Name);
    }

    /// <summary>Paints one kind of vehicle its own colour, or with Own off, the company's again.</summary>
    public sealed class SetLiveryCommand : Command
    {
        public VehicleKind Kind;
        public bool Own;
        public CompanyColour Colour;

        public SetLiveryCommand()
        {
        }

        public SetLiveryCommand(VehicleKind kind, CompanyColour? colour)
        {
            Kind = kind;
            Own = colour.HasValue;
            Colour = colour.GetValueOrDefault();
        }

        protected internal override CommandResult Run(Simulation game) => game.SetLivery(Kind, Own ? Colour : (CompanyColour?)null);
    }
}
