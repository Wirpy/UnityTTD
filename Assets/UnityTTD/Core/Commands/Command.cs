using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// One thing a player does. Every change a player makes to the game is a command, run with
    /// Simulation.Execute, so that it can be sent to other computers and run there the same way.
    ///
    /// To add an action: write the Simulation method that does it, then a class like the ones in
    /// Commands.cs whose public fields hold its arguments and whose Run calls it. Nothing needs
    /// registering. Keep fields to numbers, bools, strings, enums, TileCoords and lists of those.
    /// Name things by tile or id, never by object. Run must give a refusal, not throw, whatever
    /// the fields hold, since they can arrive over the network.
    /// </summary>
    public abstract class Command
    {
        /// <summary>The id of the company doing this. Several players may share one company.</summary>
        public int Company;

        protected internal abstract CommandResult Run(Simulation game);

        /// <summary>The tiles that keep a refused line of track from being built, or null.</summary>
        internal virtual System.Collections.Generic.List<TileCoord> Trouble(Simulation game) => null;

        /// <summary>Whether the scenario editor can do this. It has no company of its own to buy with.</summary>
        protected internal virtual bool AllowedInEditor => false;

        /// <summary>Whether a company that has been bought or has closed can still do this.</summary>
        protected internal virtual bool AllowedWhenClosed => false;

        private static Dictionary<string, Type> types;

        /// <summary>Every kind of command, by name.</summary>
        internal static IReadOnlyDictionary<string, Type> Types
        {
            get
            {
                if (types != null) return types;
                types = new Dictionary<string, Type>();
                foreach (var type in typeof(Command).Assembly.GetTypes())
                {
                    if (!type.IsAbstract && type.IsSubclassOf(typeof(Command))) types.Add(type.Name, type);
                }
                return types;
            }
        }

        /// <summary>The command as text, to send or to record.</summary>
        public string Write()
        {
            var node = new SaveNode();
            node.Set("command", GetType().Name);
            node.Set("args", SaveFields.Write(this));
            return SaveText.Write(node);
        }

        /// <summary>Reads what Write made. Throws FormatException if it is not a command.</summary>
        public static Command Read(string text)
        {
            try
            {
                var node = SaveText.Read(text);
                if (!Types.TryGetValue(node.GetString("command", ""), out var type)) throw new FormatException("Unknown command.");
                return (Command)SaveFields.ReadAs(node.GetNode("args"), type);
            }
            catch (Exception error) when (!(error is FormatException))
            {
                throw new FormatException("Not a command.", error);
            }
        }
    }
}
