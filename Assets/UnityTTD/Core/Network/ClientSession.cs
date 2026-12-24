using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace UnityTTD.Core
{
    /// <summary>The side of a player who has joined someone else's game.</summary>
    public sealed class ClientSession : GameSession
    {
        /// <summary>The most steps run in one Poll, so that catching up does not freeze the screen.</summary>
        private const int MostStepsAtOnce = 400;
        private static readonly TimeSpan ConnectPatience = TimeSpan.FromSeconds(10);

        private readonly string name, password;
        private readonly string companyPassword;
        private readonly int wanted;
        private readonly DateTime started = DateTime.UtcNow;
        private Socket socket;
        private Task connecting;
        private NetConnection connection;
        private int stepsToRun;
        private bool askedForGame;

        /// <summary>Starts connecting. Game stays null until the host has sent it.</summary>
        /// <param name="ownCompany">Compete with a company of your own, rather than help run the host's.</param>
        /// <param name="spectate">Only watch.</param>
        /// <param name="companyPassword">The password of the company being joined, if it has one.</param>
        public ClientSession(string host, int port, string name, bool ownCompany, string password = "",
            bool spectate = false, string companyPassword = "")
        {
            this.name = name ?? "";
            this.password = password ?? "";
            wanted = spectate ? Spectator : ownCompany ? NewCompany : 0;
            this.companyPassword = companyPassword ?? "";
            Company = Spectator;
            try
            {
                socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                connecting = socket.ConnectAsync(host, port);
            }
            catch (Exception error) when (error is SocketException || error is ArgumentException)
            {
                End("That address could not be reached.");
            }
        }

        public override void Do(Command command, Action<CommandResult> done = null)
        {
            if (Ended != null || Game == null)
            {
                done?.Invoke(CommandResult.Fail("You are not connected."));
                return;
            }
            if (Company == Spectator)
            {
                done?.Invoke(CommandResult.Fail("You are only watching."));
                return;
            }
            command.Company = Company;
            int request = Expect(done);
            var text = command.Write();
            connection.Send(NetMessage.Command, w =>
            {
                w.Write(request);
                w.Write(text);
            });
        }

        public override void Say(string text, ChatTo to = ChatTo.Everyone, int player = 0)
        {
            var line = Clean(text);
            if (line.Length == 0) return;
            Send(NetMessage.Chat, w =>
            {
                w.Write((byte)to);
                w.Write(player);
                w.Write(line);
            });
        }

        public override void MoveTo(int company, string companyPassword = "") => Send(NetMessage.Move, w =>
        {
            w.Write(company);
            w.Write(companyPassword ?? "");
        });

        public override void SetCompanyPassword(string password) =>
            Send(NetMessage.CompanyPassword, w => w.Write(Clean(password, LongestPassword)));

        public override void Admin(string adminPassword, string line) => Send(NetMessage.Admin, w =>
        {
            w.Write(adminPassword ?? "");
            w.Write(Clean(line));
        });

        private void Send(NetMessage kind, Action<BinaryWriter> write)
        {
            if (Ended == null && Game != null) connection.Send(kind, write);
        }

        public override void Poll()
        {
            if (Ended != null) return;
            if (connection == null && !Connected()) return;

            connection.Poll();
            int stepped = 0;
            while (Ended == null)
            {
                // Messages are dealt with in order, so steps still owed come before the next one.
                while (stepsToRun > 0 && stepped < MostStepsAtOnce)
                {
                    Game.Step();
                    stepsToRun--;
                    stepped++;
                }
                if (stepsToRun > 0 || !connection.TryRead(out var kind, out var contents)) break;
                try
                {
                    Receive(kind, contents);
                }
                catch (Exception error) when (error is IOException || error is FormatException || error is SaveException)
                {
                    End("The host sent something this game cannot read.");
                }
            }
            if (Ended == null) connection.Poll();
            if (Ended == null && stepsToRun == 0 && connection.Closed != null) End(connection.Closed);
        }

        private bool Connected()
        {
            if (connecting.IsFaulted || connecting.IsCanceled) End("Nobody is hosting a game at that address.");
            else if (!connecting.IsCompleted)
            {
                if (DateTime.UtcNow - started > ConnectPatience) End("Nobody answered at that address.");
            }
            else
            {
                connection = new NetConnection(socket, NetProtocol.LargestFromHost);
                connection.Send(NetMessage.Hello, w =>
                {
                    w.Write(NetProtocol.Fingerprint);
                    w.Write(password);
                    w.Write(name);
                    w.Write(wanted);
                    w.Write(companyPassword);
                });
                return true;
            }
            return false;
        }

        private void Receive(NetMessage kind, BinaryReader contents)
        {
            switch (kind)
            {
                case NetMessage.Refused:
                    End(contents.ReadString());
                    break;
                case NetMessage.Snapshot:
                    int company = contents.ReadInt32();
                    Game = SaveGame.Read(contents.ReadBytes(contents.ReadInt32()));
                    Game.Networked = true;
                    Company = company;
                    Copy++;
                    askedForGame = false;
                    break;
                case NetMessage.Command:
                    Require();
                    int request = contents.ReadInt32();
                    var result = Game.Execute(Command.Read(contents.ReadString()));
                    if (request != 0) Finish(request, result);
                    break;
                case NetMessage.Steps:
                    Require();
                    stepsToRun = contents.ReadInt32();
                    break;
                case NetMessage.Check:
                    Require();
                    if (contents.ReadInt64() == StateHash.Of(Game) || askedForGame) break;
                    askedForGame = true;
                    Notice = "Your game had drifted from the host's. Getting a fresh copy.";
                    connection.Send(NetMessage.OutOfStep);
                    break;
                case NetMessage.Notice:
                    Notice = contents.ReadString();
                    break;
                case NetMessage.Chat:
                    AddChat(contents.ReadString());
                    break;
                case NetMessage.Roster:
                    Id = contents.ReadInt32();
                    var roster = new List<PlayerInfo>();
                    for (int i = contents.ReadInt32(); i > 0; i--)
                    {
                        var player = new PlayerInfo { Id = contents.ReadInt32(), Name = contents.ReadString(), Company = contents.ReadInt32() };
                        if (player.Id == Id) Company = player.Company;
                        roster.Add(player);
                    }
                    Roster = roster;
                    break;
                default:
                    throw new FormatException("Unexpected message.");
            }
        }

        private void Require()
        {
            if (Game == null) throw new FormatException("The host has not sent the game yet.");
        }

        private void End(string why)
        {
            Ended = why;
            connection?.Dispose();
            socket?.Close();
        }

        public override void Dispose()
        {
            if (Ended == null) End("You left the game.");
        }
    }
}
