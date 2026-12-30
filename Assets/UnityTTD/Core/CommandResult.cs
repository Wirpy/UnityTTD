namespace UnityTTD.Core
{
    /// <summary>Whether a player action worked, and if not, why.</summary>
    public readonly struct CommandResult
    {
        public bool Ok => Error == null;
        public string Error { get; }
        /// <summary>The tile that stood in the way, where a long build says which it was.</summary>
        public TileCoord? At { get; }

        private CommandResult(string error, TileCoord? at = null)
        {
            Error = error;
            At = at;
        }

        public static CommandResult Success => new CommandResult(null);
        public static CommandResult Fail(string error) => new CommandResult(error);
        internal CommandResult Where(TileCoord tile) => Ok ? this : new CommandResult(Error, At ?? tile);
    }
}
