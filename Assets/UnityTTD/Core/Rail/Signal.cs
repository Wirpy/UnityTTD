namespace UnityTTD.Core
{
    /// <summary>
    /// A path signal, as in OpenTTD. A train going the way it faces waits in front of it until
    /// its path up to the next signal or station is free. A one-way signal also stops trains
    /// from passing it the other way.
    /// </summary>
    public readonly struct Signal
    {
        /// <summary>The side of the tile a train is heading for when the signal applies to it.</summary>
        public readonly Side Facing;
        public readonly bool OneWay;

        public Signal(Side facing, bool oneWay)
        {
            Facing = facing;
            OneWay = oneWay;
        }
    }
}
