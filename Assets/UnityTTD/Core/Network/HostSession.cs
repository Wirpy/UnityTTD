using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;

namespace UnityTTD.Core
{
    /// <summary>The side that runs the game for everyone, and plays in it too.</summary>
    public sealed class HostSession : GameSession
    {
        public const int MostPlayers = 16;
        private const int MostWaiting = 4;

        private sealed class Player
        {
            public NetConnection Connection;
            public string Name;
            public int Company;
            public bool Joined;
            public DateTime Connected = DateTime.UtcNow;
        }

        private readonly Socket listener;
        private readonly string password;
        private readonly List<Player> players = new List<Player>();
        private int stepsSinceCheck;
        /// <summary>Fingerprinting a large map takes a while, so it is done less often.</summary>
        private int CheckInterval => NetProtocol.StepsBetweenChecks * Math.Max(1, Game.Map.Area / (512 * 512));

        /// <summary>The port players connect to.</summary>
        public int Port { get; }

        /// <summary>The names of the players who have joined, not counting the host.</summary>
        public IEnumerable<string> Players
        {
            get
            {
                foreach (var player in players)
                {
                    if (player.Joined) yield return $"{player.Name} ({Game.Companies[player.Company].Name})";
                }
            }
        }

        /// <param name="port">0 picks a free one.</param>
        /// <exception cref="SocketException">The port cannot be used.</exception>
        public HostSession(Simulation game, int port = NetProtocol.DefaultPort, string password = "")
        {
            Game = game;
            this.password = password ?? "";
            listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                listener.Bind(new IPEndPoint(IPAddress.Any, port));
                listener.Listen(MostWaiting);
            }
            catch
            {
                listener.Close();
                throw;
            }
            Port = ((IPEndPoint)listener.LocalEndPoint).Port;
            game.Networked = true;
        }

        public override void Do(Command command, Action<CommandResult> done = null)
        {
            command.Company = Company;
            var result = Run(command, null, 0);
            done?.Invoke(result);
        }

        /// <summary>Moves the game on for everyone.</summary>
        public void Step(int steps = 1)
        {
            while (steps > 0)
            {
                int now = Math.Min(steps, CheckInterval - stepsSinceCheck);
                for (int i = 0; i < now; i++) Game.Step();
                Broadcast(NetMessage.Steps, w => w.Write(now));
                steps -= now;
                stepsSinceCheck += now;
                if (stepsSinceCheck < CheckInterval) continue;
                stepsSinceCheck = 0;
                if (!players.Exists(p => p.Joined)) continue;
                long hash = StateHash.Of(Game);
                Broadcast(NetMessage.Check, w => w.Write(hash));
            }
        }

        public override void Poll()
        {
            if (Ended != null) return;
            while (listener.Poll(0, SelectMode.SelectRead))
            {
                var socket = listener.Accept();
                if (players.Count >= MostPlayers) socket.Close();
                else players.Add(new Player { Connection = new NetConnection(socket, NetProtocol.LargestFromPlayer) });
            }

            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                player.Connection.Poll();
                while (player.Connection.TryRead(out var kind, out var contents))
                {
                    try
                    {
                        Receive(player, kind, contents);
                    }
                    catch (Exception error) when (error is IOException || error is FormatException)
                    {
                        player.Connection.Close("They sent something that is not part of this game.");
                    }
                }
                // Someone who says nothing does not get to keep a place.
                if (!player.Joined && DateTime.UtcNow - player.Connected > TimeSpan.FromSeconds(10)) player.Connection.Close("Too slow to join.");
                player.Connection.Poll();
                if (player.Connection.Closed == null) continue;

                players.RemoveAt(i--);
                if (player.Joined) Tell($"{player.Name} left.");
            }
        }

        private void Receive(Player player, NetMessage kind, BinaryReader contents)
        {
            if (kind == NetMessage.Hello && !player.Joined) Join(player, contents);
            else if (kind == NetMessage.Command && player.Joined)
            {
                int request = contents.ReadInt32();
                var command = Command.Read(contents.ReadString());
                // A player only ever acts for their own company, whatever they claim, and cannot found more.
                command.Company = player.Company;
                if (command is FoundCompanyCommand) return;
                Run(command, player, request);
            }
            else if (kind == NetMessage.OutOfStep && player.Joined)
            {
                Notice = $"{player.Name}'s game had drifted apart. Everyone got a fresh copy.";
                SendGameToEveryone();
            }
            else throw new FormatException("Unexpected message.");
        }

        private void Join(Player player, BinaryReader contents)
        {
            int version = contents.ReadInt32();
            var given = contents.ReadString();
            var name = contents.ReadString().Trim();
            bool ownCompany = contents.ReadBoolean();

            var refusal = version != NetProtocol.Fingerprint ? "The host has a different version of the game."
                : given != password ? "That is not the password."
                : ownCompany && Game.Companies.Count >= Simulation.MaxCompanies ? "There is no room for another company."
                : null;
            if (refusal != null)
            {
                player.Connection.Send(NetMessage.Refused, w => w.Write(refusal));
                player.Connection.Poll();
                player.Connection.Close(refusal);
                return;
            }

            player.Name = name.Length == 0 ? "Player" : name.Substring(0, Math.Min(name.Length, 30));
            if (ownCompany)
            {
                // Someone who comes back under the same name takes up their company again.
                var companyName = player.Name + "'s company";
                player.Company = -1;
                foreach (var company in Game.Companies)
                {
                    if (company.Id > 0 && company.FoundedAs == companyName) player.Company = company.Id;
                }
                if (player.Company < 0)
                {
                    Run(new FoundCompanyCommand(companyName), null, 0);
                    player.Company = Game.Companies.Count - 1;
                }
            }
            player.Joined = true;
            SendGameToEveryone();
            Tell($"{player.Name} joined.");
        }

        /// <summary>
        /// Everyone, the host too, carries on from the same saved copy, so that nothing a save
        /// does not hold, such as the order things are kept in memory, can differ between them.
        /// </summary>
        private void SendGameToEveryone()
        {
            var data = SaveGame.Write(Game);
            Game = SaveGame.Read(data);
            Game.Networked = true;
            Copy++;
            stepsSinceCheck = 0;
            foreach (var player in players)
            {
                if (!player.Joined) continue;
                player.Connection.Send(NetMessage.Snapshot, w =>
                {
                    w.Write(player.Company);
                    w.Write(data.Length);
                    w.Write(data);
                });
            }
        }

        private CommandResult Run(Command command, Player from, int request)
        {
            // Every player runs it, even if it is refused: a long drag can build part of the way.
            var text = command.Write();
            var result = Game.Execute(command);
            foreach (var player in players)
            {
                if (!player.Joined) continue;
                player.Connection.Send(NetMessage.Command, w =>
                {
                    w.Write(player == from ? request : 0);
                    w.Write(text);
                });
            }
            return result;
        }

        private void Tell(string notice)
        {
            Notice = notice;
            Broadcast(NetMessage.Notice, w => w.Write(notice));
        }

        private void Broadcast(NetMessage kind, Action<BinaryWriter> write)
        {
            foreach (var player in players)
            {
                if (player.Joined) player.Connection.Send(kind, write);
            }
        }

        public override void Dispose()
        {
            if (Ended != null) return;
            Ended = "You closed the game to others.";
            Game.Networked = false;
            foreach (var player in players)
            {
                player.Connection.Poll();
                player.Connection.Dispose();
            }
            players.Clear();
            listener.Close();
        }
    }
}
