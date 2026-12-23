namespace UnityTTD.Core
{
    /// <summary>Whether a player action worked, and if not, why.</summary>
    public readonly struct CommandResult
    {
        public bool Ok => Error == null;
        public string Error { get; }

        private CommandResult(string error) => Error = error;

        public static CommandResult Success => new CommandResult(null);
        public static CommandResult Fail(string error) => new CommandResult(error);
    }
}
