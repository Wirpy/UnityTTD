using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    // Playing over a network works in lockstep. The host runs the game. It sends each player a
    // copy of it, and after that only what happens to it, in order: player commands and how many
    // steps to run. Every computer does the same things to the same copy, so the games stay the
    // same. The host compares a fingerprint now and then, in case one of them has not.

    /// <summary>The kinds of message. Add new ones at the end and raise NetProtocol.Version.</summary>
    internal enum NetMessage : byte
    {
        /// <summary>Player to host: version, password, name, the company to join and its password.</summary>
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
        /// <summary>Player to host: who for, player id, text. Host to player: a line to show.</summary>
        Chat,
        /// <summary>Player to host: the company to move to and its password.</summary>
        Move,
        /// <summary>Host to player: everyone's id, name and company, and which of them is the receiver.</summary>
        Roster,
        /// <summary>Player to host: the new password for their company.</summary>
        CompanyPassword,
        /// <summary>Player to host: the admin password and a console command.</summary>
        Admin,
    }

    public static class NetProtocol
    {
        /// <summary>Raise when messages change.</summary>
        public const int Version = 3;

        private static int fingerprint;

        /// <summary>
        /// Players can only join a host with the same number. It follows from Version and from what
        /// commands there are, so that an older or newer copy of the game is turned away rather
        /// than falling out of step.
        /// </summary>
        internal static int Fingerprint
        {
            get
            {
                if (fingerprint != 0) return fingerprint;
                var parts = new List<string>();
                foreach (var pair in Command.Types)
                {
                    parts.Add(pair.Key);
                    foreach (var field in pair.Value.GetFields()) parts.Add($"{pair.Key}.{field.Name}:{field.FieldType.Name}");
                }
                parts.Sort(StringComparer.Ordinal);

                uint hash = 2166136261;
                unchecked
                {
                    hash = (hash ^ (uint)Version) * 16777619;
                    foreach (var part in parts)
                    {
                        foreach (var c in part) hash = (hash ^ c) * 16777619;
                        hash = (hash ^ ';') * 16777619;
                    }
                    return fingerprint = (int)hash;
                }
            }
        }
        public const int DefaultPort = 3990;
        /// <summary>A player sends nothing big; a host sends whole games.</summary>
        internal const int LargestFromPlayer = 64 * 1024, LargestFromHost = 32 * 1024 * 1024;
        /// <summary>How often, in steps, the games are compared.</summary>
        internal const int StepsBetweenChecks = 200;
    }
}
