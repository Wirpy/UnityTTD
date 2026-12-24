namespace UnityTTD.Core
{
    /// <summary>The sixteen colours OpenTTD offers a company.</summary>
    public enum CompanyColour
    {
        DarkBlue,
        PaleGreen,
        Pink,
        Yellow,
        Red,
        LightBlue,
        Green,
        DarkGreen,
        Blue,
        Cream,
        Mauve,
        Purple,
        Orange,
        Brown,
        Grey,
        White,
    }

    public partial class Company
    {
        public CompanyColour Colour { get; internal set; }

        /// <summary>The south-west tile of the 2 by 2 headquarters, or null before one is built.</summary>
        public TileCoord? Headquarters { get; internal set; }

        /// <summary>How grand the headquarters is, 0 to 4. It never shrinks.</summary>
        public int HeadquartersLevel { get; internal set; }
    }
}
