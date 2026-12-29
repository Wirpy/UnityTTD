namespace UnityTTD.Core
{
    /// <summary>The kinds of signal, as in OpenTTD.</summary>
    public enum SignalType
    {
        /// <summary>Lets a train through up to the next signal or station once those tiles are free.</summary>
        Path,
        /// <summary>Red while there is a train anywhere in the block behind it.</summary>
        Block,
        /// <summary>A block signal that is also red while no exit signal of its block is green.</summary>
        Entry,
        /// <summary>A block signal that tells the entry signals before it whether it is green.</summary>
        Exit,
        /// <summary>Both an entry and an exit signal.</summary>
        Combo,
    }

    /// <summary>Which look a new signal gets: by the year, a light or an arm.</summary>
    public enum SignalLook { ByYear, Light, Semaphore }

    /// <summary>
    /// A signal on a piece of track. A train going the way it faces waits in front of it. A one-way
    /// signal stops trains from passing it the other way. A two-way path signal lets them pass from
    /// behind; a two-way block signal has a signal for each direction.
    /// </summary>
    public readonly struct Signal
    {
        /// <summary>The side of the tile a train is heading for when the signal applies to it.</summary>
        public readonly Side Facing;
        public readonly bool OneWay;
        public readonly SignalType Type;

        /// <summary>An old arm signal. It works like any other and only looks different.</summary>
        public readonly bool Semaphore;

        public Signal(Side facing, bool oneWay, SignalType type = SignalType.Path, bool semaphore = false)
        {
            Semaphore = semaphore;
            Facing = facing;
            OneWay = oneWay;
            Type = type;
        }

        public bool IsBlock => Type != SignalType.Path;

        /// <summary>Whether a train leaving the tile by this side has to obey it.</summary>
        public bool Applies(Side leaving) => leaving == Facing || (IsBlock && !OneWay);
    }
}
