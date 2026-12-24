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
        /// <summary>In place of a company: watching only.</summary>
        public const int Spectator = -1;
        /// <summary>In place of a company when moving: start one.</summary>
        public const int NewCompany = -2;
        public const int LongestChat = 200;
        public const int LongestPassword = 40;
        private const int ChatKept = 100;

        private readonly Dictionary<int, Action<CommandResult>> waiting = new Dictionary<int, Action<CommandResult>>();
        private readonly List<string> chat = new List<string>();
        private int requests;

        public Simulation Game { get; protected set; }
        /// <summary>The company this player runs, or Spectator.</summary>
        public int Company { get; protected set; }
        /// <summary>This player's id among Roster.</summary>
        public int Id { get; protected set; }
        /// <summary>Goes up each time Game is replaced.</summary>
        public int Copy { get; protected set; }
        /// <summary>Why the session is over, or null while it goes on.</summary>
        public string Ended { get; protected set; }
        /// <summary>The latest thing worth telling the player, such as who joined.</summary>
        public string Notice { get; protected set; }
        /// <summary>Everyone in the game, the host first. A dedicated server is not listed.</summary>
        public IReadOnlyList<PlayerInfo> Roster { get; protected set; } = new List<PlayerInfo>();
        /// <summary>Chat and answers from the server, oldest first.</summary>
        public IReadOnlyList<string> ChatLog => chat;
        /// <summary>Goes up with each line added to ChatLog.</summary>
        public int ChatCount { get; private set; }

        public abstract void Do(Command command, Action<CommandResult> done = null);
        public abstract void Poll();
        public abstract void Dispose();

        /// <summary>Says something. For ChatTo.Player, "player" is their id in Roster.</summary>
        public abstract void Say(string text, ChatTo to = ChatTo.Everyone, int player = 0);

        /// <summary>Asks to run another company, start one (NewCompany) or watch (Spectator).</summary>
        public abstract void MoveTo(int company, string companyPassword = "");

        /// <summary>Sets or, with an empty text, lifts the password of the company this player runs.</summary>
        public abstract void SetCompanyPassword(string password);

        /// <summary>Runs a server console command. A player who has joined needs the admin password.</summary>
        public abstract void Admin(string adminPassword, string line);

        protected void AddChat(string line)
        {
            chat.Add(line);
            if (chat.Count > ChatKept) chat.RemoveAt(0);
            ChatCount++;
        }

        /// <summary>A line fit to show: one line, not too long.</summary>
        protected static string Clean(string text, int longest = LongestChat)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var chars = text.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (char.IsControl(chars[i])) chars[i] = ' ';
            }
            return new string(chars, 0, Math.Min(chars.Length, longest));
        }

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
