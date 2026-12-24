using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// One computer's side of a network game. Call Poll often, send every change through Do, and
    /// only the host calls Step. Show Game, which is replaced by a fresh copy whenever a player
    /// joins or the games have drifted apart, so do not hold on to things in it.
    /// </summary>
    public abstract class GameSession : IDisposable
    {
        private readonly Dictionary<int, Action<CommandResult>> waiting = new Dictionary<int, Action<CommandResult>>();
        private int requests;

        public Simulation Game { get; protected set; }
        /// <summary>The company this player runs.</summary>
        public int Company { get; protected set; }
        /// <summary>Goes up each time Game is replaced.</summary>
        public int Copy { get; protected set; }
        /// <summary>Why the session is over, or null while it goes on.</summary>
        public string Ended { get; protected set; }
        /// <summary>The latest thing worth telling the player, such as who joined.</summary>
        public string Notice { get; protected set; }

        public abstract void Do(Command command, Action<CommandResult> done = null);
        public abstract void Poll();
        public abstract void Dispose();

        /// <summary>Remembers what to do when a command sent to the host has been run.</summary>
        protected int Expect(Action<CommandResult> done)
        {
            waiting[++requests] = done;
            return requests;
        }

        protected void Finish(int request, CommandResult result)
        {
            if (!waiting.TryGetValue(request, out var done)) return;
            waiting.Remove(request);
            done?.Invoke(result);
        }
    }
}
