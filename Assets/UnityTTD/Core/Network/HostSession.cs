using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;

namespace UnityTTD.Core
{
    /// <summary>The side that runs the game for everyone, and usually plays in it too.</summary>
    public sealed class HostSession : GameSession
    {
        public const int MostPlayers = 16;
        private const int MostWaiting = 4;
        /// <summary>Wrong passwords before a connection is dropped.</summary>
        private const int MostGuesses = 5;

        private sealed class Player
        {
            public NetConnection Connection;
            public PlayerInfo Info = new PlayerInfo { Company = Spectator };
            public bool Joined;
            public int WrongGuesses;
            public DateTime Connected = DateTime.UtcNow;
        }

        private readonly Socket listener;
        private readonly string password;
        private readonly string name;
        private readonly List<Player> players = new List<Player>();
        private readonly Dictionary<int, string> companyPasswords = new Dictionary<int, string>();
        private readonly HashSet<string> banned = new HashSet<string>();
        /// <summary>Connections told why they were turned away, until they have heard it.</summary>
        private readonly List<NetConnection> leaving = new List<NetConnection>();
        private int stepsSinceCheck, lastId;
        /// <summary>Fingerprinting a large map takes a while, so it is done less often.</summary>
        private int CheckInterval => NetProtocol.StepsBetweenChecks * Math.Max(1, Game.Map.Area / (512 * 512));

        /// <summary>The port players connect to.</summary>
        public int Port { get; }
        /// <summary>No player of its own: the game is only run for others.</summary>
        public bool Dedicated { get; }
        /// <summary>Lets a player who knows it use the server console. Empty turns that off.</summary>
        public string AdminPassword { get; set; } = "";
        /// <summary>Set by the console. Whoever calls Step should not while this is true.</summary>
        public bool Paused { get; set; }
        /// <summary>Most players at once, not counting the host.</summary>
        public int PlayerLimit { get; set; } = MostPlayers;
        /// <summary>Most companies players can have founded.</summary>
        public int CompanyLimit { get; set; } = Simulation.MaxCompanies;
        public bool HasPassword => password.Length > 0;

        /// <summary>
        /// Console commands of whoever runs the host, such as saving, given the words typed.
        /// Returns what to show, or null if it does not know the command.
        /// </summary>
        public Func<string[], string> MoreCommands { get; set; }

        /// <summary>Addresses that may not join.</summary>
        public IReadOnlyCollection<string> Banned => banned;
        /// <summary>Called when Banned changes, so that it can be kept.</summary>
        public Action BansChanged;

        /// <summary>The names of the players who have joined, not counting the host.</summary>
        public IEnumerable<string> Players
        {
            get
            {
                foreach (var player in players)
                {
                    if (player.Joined) yield return $"{player.Info.Name} ({CompanyName(player.Info.Company)})";
                }
            }
        }

        public int PlayerCount => players.FindAll(p => p.Joined).Count;

        /// <param name="port">0 picks a free one.</param>
        /// <exception cref="SocketException">The port cannot be used.</exception>
        public HostSession(Simulation game, int port = NetProtocol.DefaultPort, string password = "", string name = "Host", bool dedicated = false)
        {
            Game = game;
            this.password = password ?? "";
            this.name = Clean(name, 30).Length == 0 ? "Host" : Clean(name, 30);
            Dedicated = dedicated;
            Company = dedicated ? Spectator : 0;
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
            UpdateRoster();
        }

        public override void Do(Command command, Action<CommandResult> done = null)
        {
            if (Company == Spectator)
            {
                done?.Invoke(CommandResult.Fail("You are only watching."));
                return;
            }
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

        /// <summary>Puts a saved or new game in place of the one being played.</summary>
        public void Replace(Simulation game)
        {
            Game = game;
            companyPasswords.Clear();
            foreach (var player in players)
            {
                if (!CanBeRun(player.Info.Company)) player.Info.Company = Spectator;
            }
            if (!Dedicated && !CanBeRun(Company)) Company = 0;
            if (!Dedicated) Me.Company = Company;
            bool CanBeRun(int company) => company >= 0 && company < game.Companies.Count && !game.Companies[company].Computer && !game.Companies[company].Closed;
            SendGameToEveryone();
            SendRoster();
        }

        public override void Poll()
        {
            if (Ended != null) return;
            leaving.RemoveAll(connection => connection.Left());
            while (listener.Poll(0, SelectMode.SelectRead))
            {
                var socket = listener.Accept();
                var connection = new NetConnection(socket, NetProtocol.LargestFromPlayer);
                if (banned.Contains(connection.Address)) Refuse(connection, "You are banned from this game.");
                else if (players.Count >= MostPlayers) Refuse(connection, "The game is full.");
                else players.Add(new Player { Connection = connection });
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
                    if (player.Connection.Closed != null) break;
                }
                // Someone who says nothing does not get to keep a place.
                if (!player.Joined && DateTime.UtcNow - player.Connected > TimeSpan.FromSeconds(10)) player.Connection.Close("Too slow to join.");
                player.Connection.Poll();
                if (player.Connection.Closed == null) continue;

                players.RemoveAt(i--);
                if (!player.Joined) continue;
                Tell($"{player.Info.Name} left.");
                SendRoster();
            }
        }

        private void Receive(Player player, NetMessage kind, BinaryReader contents)
        {
            if (!player.Joined)
            {
                if (kind != NetMessage.Hello) throw new FormatException("Unexpected message.");
                Join(player, contents);
                return;
            }

            switch (kind)
            {
                case NetMessage.Command:
                    int request = contents.ReadInt32();
                    var command = Command.Read(contents.ReadString());
                    // A player only ever acts for their own company, whatever they claim, and cannot found more.
                    command.Company = player.Info.Company;
                    if (command is FoundCompanyCommand || player.Info.Company == Spectator) return;
                    Run(command, player, request);
                    break;
                case NetMessage.OutOfStep:
                    Notice = $"{player.Info.Name}'s game had drifted apart. Everyone got a fresh copy.";
                    SendGameToEveryone();
                    break;
                case NetMessage.Chat:
                    var to = (ChatTo)contents.ReadByte();
                    int whom = contents.ReadInt32();
                    Chat(player.Info, to, whom, Clean(contents.ReadString()));
                    break;
                case NetMessage.Move:
                    int company = contents.ReadInt32();
                    var given = contents.ReadString();
                    var refusal = MayMove(player.Info, company, given);
                    if (refusal == null) Put(player.Info, company);
                    else
                    {
                        Line(player, refusal);
                        if (given.Length > 0) Guessed(player);
                    }
                    break;
                case NetMessage.CompanyPassword:
                    SetPassword(player.Info, contents.ReadString());
                    break;
                case NetMessage.Admin:
                    var admin = contents.ReadString();
                    var line = Clean(contents.ReadString());
                    if (AdminPassword.Length == 0) Line(player, "This game has no admin password set.");
                    else if (admin != AdminPassword)
                    {
                        Line(player, "That is not the admin password.");
                        Guessed(player);
                    }
                    else
                    {
                        foreach (var reply in ServerConsole.Run(this, line)) Line(player, reply);
                    }
                    break;
                default:
                    throw new FormatException("Unexpected message.");
            }
        }

        private void Join(Player player, BinaryReader contents)
        {
            int version = contents.ReadInt32();
            var given = contents.ReadString();
            var wantedName = Clean(contents.ReadString(), 30);
            int wanted = contents.ReadInt32();
            var companyPassword = contents.ReadString();

            var refusal = version != NetProtocol.Fingerprint ? "The host has a different version of the game."
                : given != password ? "That is not the password."
                : PlayerCount >= PlayerLimit ? "The game is full."
                : null;
            if (refusal != null)
            {
                Refuse(player.Connection, refusal);
                return;
            }

            player.Info.Id = ++lastId;
            player.Info.Name = Unique(wantedName.Length == 0 ? "Player" : wantedName);
            player.Joined = true;

            string problem = null;
            int company = wanted;
            if (wanted == NewCompany)
            {
                // Someone who comes back under the same name takes up their company again.
                var companyName = player.Info.Name + "'s company";
                foreach (var existing in Game.Companies)
                {
                    if (existing.Id > 0 && !existing.Closed && existing.FoundedAs == companyName) company = existing.Id;
                }
            }
            if (company != Spectator) problem = MayMove(player.Info, company, companyPassword);
            // They have not been sent the game yet, so a company founded now is in the copy they get.
            player.Joined = false;
            if (problem == null && company == NewCompany) company = Found(player.Info.Name);
            player.Joined = true;
            player.Info.Company = problem == null ? company : Spectator;

            UpdateRoster();
            SendGameToEveryone();
            SendRoster();
            Tell($"{player.Info.Name} joined.");
            if (problem != null) Line(player, problem + " You are watching.");
        }

        /// <summary>Why this player cannot move there, or null if they can.</summary>
        private string MayMove(PlayerInfo player, int company, string given)
        {
            if (company == Spectator) return null;
            if (company == NewCompany)
            {
                return Game.Companies.Count >= Math.Min(CompanyLimit, Simulation.MaxCompanies) ? "There is no room for another company." : null;
            }
            if (company < 0 || company >= Game.Companies.Count) return "There is no such company.";
            if (Game.Companies[company].Closed) return "That company has closed.";
            if (Game.Companies[company].Computer) return "The computer runs that company.";
            return companyPasswords.TryGetValue(company, out var needed) && needed != given ? "That is not the company's password." : null;
        }

        private int Found(string owner)
        {
            Run(new FoundCompanyCommand(owner + "'s company"), null, 0);
            return Game.Companies.Count - 1;
        }

        private void Put(PlayerInfo player, int company)
        {
            if (company == NewCompany) company = Found(player.Name);
            player.Company = company;
            if (player.Id == 0) Company = company;
            SendRoster();
            Tell(company == Spectator ? $"{player.Name} is now watching." : $"{player.Name} now runs {CompanyName(company)}.");
        }

        public override void MoveTo(int company, string companyPassword = "")
        {
            if (Dedicated) return;
            // The host needs no password for a company in their own game.
            var refusal = MayMove(Me, company, company >= 0 && companyPasswords.TryGetValue(company, out var p) ? p : "");
            if (refusal != null) AddChat(refusal);
            else Put(Me, company);
        }

        /// <summary>Moves a player, without their company's password. Returns why not, or null.</summary>
        public string Move(int id, int company)
        {
            var player = Find(id);
            if (player == null) return "There is no such player.";
            var refusal = MayMove(player.Info, company, company >= 0 && companyPasswords.TryGetValue(company, out var p) ? p : "");
            if (refusal == null) Put(player.Info, company);
            return refusal;
        }

        /// <summary>Sends a player away. Returns false if there is no such player.</summary>
        public bool Kick(int id, string reason = "")
        {
            var player = Find(id);
            if (player == null) return false;
            var why = Clean(reason);
            Refuse(player.Connection, why.Length == 0 ? "The host removed you from the game." : $"The host removed you: {why}");
            return true;
        }

        /// <summary>Sends a player away and keeps their address out. Returns false if there is no such player.</summary>
        public bool Ban(int id, string reason = "")
        {
            var player = Find(id);
            if (player == null) return false;
            var address = player.Connection.Address;
            Kick(id, reason);
            // Anyone else from the same address goes too.
            foreach (var other in players)
            {
                if (other.Connection.Address == address) other.Connection.Close("Banned.");
            }
            AddBan(address);
            return true;
        }

        public void AddBan(string address)
        {
            if (!string.IsNullOrEmpty(address) && banned.Add(address.Trim())) BansChanged?.Invoke();
        }

        public bool Unban(string address)
        {
            if (!banned.Remove((address ?? "").Trim())) return false;
            BansChanged?.Invoke();
            return true;
        }

        public bool HasCompanyPassword(int company) => companyPasswords.ContainsKey(company);

        public override void SetCompanyPassword(string password)
        {
            if (!Dedicated) SetPassword(Me, password);
        }

        /// <summary>From the console: sets or lifts any company's password.</summary>
        public bool SetPasswordOf(int company, string password)
        {
            if (company < 0 || company >= Game.Companies.Count) return false;
            var text = Clean(password, LongestPassword);
            if (text.Length == 0) companyPasswords.Remove(company);
            else companyPasswords[company] = text;
            return true;
        }

        private void SetPassword(PlayerInfo player, string password)
        {
            if (player.Company == Spectator) return;
            SetPasswordOf(player.Company, password);
            var line = HasCompanyPassword(player.Company) ? "Your company now has a password." : "Your company has no password now.";
            if (player.Id == 0) AddChat(line);
            else Line(Find(player.Id), line);
        }

        public override void Say(string text, ChatTo to = ChatTo.Everyone, int player = 0)
        {
            var line = Clean(text);
            if (line.Length > 0) Chat(Me, to, player, line);
        }

        private void Chat(PlayerInfo from, ChatTo to, int whom, string text)
        {
            if (text.Length == 0) return;
            var sender = from?.Name ?? "Server";
            var target = to == ChatTo.Player ? (whom == 0 && !Dedicated ? Me : Find(whom)?.Info) : null;
            if (to == ChatTo.Player && target == null) return;

            var line = to == ChatTo.Player ? $"{sender} to {target.Name}: {text}"
                : to == ChatTo.Company ? $"{sender} (team): {text}"
                : $"{sender}: {text}";
            bool Hears(PlayerInfo listener) =>
                to == ChatTo.Everyone || listener.Id == from?.Id
                || (to == ChatTo.Player ? listener.Id == target.Id : listener.Company == from?.Company);

            // A dedicated server's log keeps what everyone is told.
            if (Dedicated ? to == ChatTo.Everyone : Hears(Me)) AddChat(line);
            foreach (var player in players)
            {
                if (player.Joined && Hears(player.Info)) Line(player, line);
            }
        }

        public override void Admin(string adminPassword, string line)
        {
            foreach (var reply in ServerConsole.Run(this, line)) AddChat(reply);
        }

        /// <summary>From the console: a message from the server itself.</summary>
        public void Announce(string text) => Chat(null, ChatTo.Everyone, 0, Clean(text));

        private PlayerInfo Me => Roster[0];

        private Player Find(int id) => players.Find(p => p.Joined && p.Info.Id == id && p.Connection.Closed == null);

        private string CompanyName(int company) => company == Spectator ? "watching" : Game.Companies[company].Name;

        private string Unique(string wanted)
        {
            var result = wanted;
            for (int n = 2; (!Dedicated && result == name) || players.Exists(p => p.Joined && p.Info.Name == result); n++) result = $"{wanted} {n}";
            return result;
        }

        private void Guessed(Player player)
        {
            if (++player.WrongGuesses >= MostGuesses) Refuse(player.Connection, "Too many wrong passwords.");
        }

        private void Refuse(NetConnection connection, string why)
        {
            connection.Send(NetMessage.Refused, w => w.Write(why));
            connection.Leave(why);
            leaving.Add(connection);
        }

        private static void Line(Player player, string line) => player?.Connection.Send(NetMessage.Chat, w => w.Write(line));

        private void UpdateRoster()
        {
            var roster = new List<PlayerInfo>();
            if (!Dedicated) roster.Add(Roster.Count > 0 ? Roster[0] : new PlayerInfo { Name = name, Company = Company });
            foreach (var player in players)
            {
                if (player.Joined) roster.Add(player.Info);
            }
            Roster = roster;
        }

        private void SendRoster()
        {
            UpdateRoster();
            foreach (var player in players)
            {
                if (!player.Joined) continue;
                player.Connection.Send(NetMessage.Roster, w =>
                {
                    w.Write(player.Info.Id);
                    w.Write(Roster.Count);
                    foreach (var other in Roster)
                    {
                        w.Write(other.Id);
                        w.Write(other.Name);
                        w.Write(other.Company);
                    }
                });
            }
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
                    w.Write(player.Info.Company);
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
            foreach (var connection in leaving) connection.Dispose();
            leaving.Clear();
            listener.Close();
        }
    }
}
