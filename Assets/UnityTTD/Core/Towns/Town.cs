namespace UnityTTD.Core
{
    public partial class Town
    {
        public string Name { get; }
        public TileCoord Centre { get; }
        public int Houses { get; internal set; }

        public Town(string name, TileCoord centre)
        {
            Name = name;
            Centre = centre;
        }
    }
}
