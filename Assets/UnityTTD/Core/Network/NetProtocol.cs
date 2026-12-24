namespace UnityTTD.Core
{
    // Playing over a network works in lockstep. The host runs the game. It sends each player a
    // copy of it, and after that only what happens to it, in order: player commands and how many
    // steps to run. Every computer does the same things to the same copy, so the games stay the
    // same. The host compares a fingerprint now and then, in case one of them has not.

    /// <summary>The kinds of message. Add new ones at the end and raise NetProtocol.Version.</summary>
    internal enum NetMessage : byte
    {
        /// <summary>Player to host: version, password, name, whether to start a company of their own.</summary>
        Hello,
        /// <summary>Host to player: why they cannot join.</summary>
        Refused,
        /// <summary>Host to player: a whole saved game, and the company the player now runs.</summary>
        Snapshot,
        /// <summary>A command. Player to host: request number and text. Host to player: also who asked.</summary>
        Command,
        /// <summary>Host to player: run this many steps.</summary>
        Steps,
        /// <summary>Host to player: the fingerprint the game should have now.</summary>
        Check,
        /// <summary>Player to host: the fingerprint did not match, send the game again.</summary>
        OutOfStep,
        /// <summary>Host to player: something to tell the player.</summary>
        Notice,
    }

    public static class NetProtocol
    {
        /// <summary>Players can only join a host with the same number.</summary>
        public const int Version = 1;
        public const int DefaultPort = 3990;
        /// <summary>A player sends nothing big; a host sends whole games.</summary>
        internal const int LargestFromPlayer = 64 * 1024, LargestFromHost = 32 * 1024 * 1024;
        /// <summary>How often, in steps, the games are compared.</summary>
        internal const int StepsBetweenChecks = 200;
    }
}
