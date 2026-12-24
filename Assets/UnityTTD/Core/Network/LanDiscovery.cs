using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace UnityTTD.Core
{
    /// <summary>A game that answered a search.</summary>
    public sealed class FoundGame
    {
        public string Name;
        public string Address;
        public int Port;
        public int Players;
        public bool HasPassword;
        /// <summary>The date in the game.</summary>
        public int Year;
        /// <summary>False for a different version of the game, which cannot be joined.</summary>
        public bool SameVersion;
    }

    /// <summary>
    /// Finding games on the same local network, with no server in between: a search calls out
    /// over UDP and each open game answers. Call Poll often on both sides.
    /// </summary>
    public static class LanDiscovery
    {
        public const int Port = 3991;
        private const string Question = "UnityTTD?";
        private const string Answer = "UnityTTD!";

        /// <summary>Answers searches on behalf of a host.</summary>
        public sealed class Announcer : IDisposable
        {
            private readonly HostSession host;
            private readonly string name;
            private readonly Socket socket;
            private readonly byte[] received = new byte[64];

            /// <summary>The port searches are answered on.</summary>
            public int ListensOn { get; }

            /// <param name="port">0 picks a free one.</param>
            /// <exception cref="SocketException">The port cannot be used.</exception>
            public Announcer(HostSession host, string name, int port = Port)
            {
                this.host = host;
                this.name = name ?? "";
                socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
                try
                {
                    socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    socket.Bind(new IPEndPoint(IPAddress.Any, port));
                }
                catch
                {
                    socket.Close();
                    throw;
                }
                ListensOn = ((IPEndPoint)socket.LocalEndPoint).Port;
            }

            public void Poll()
            {
                // A few at a time, so that nobody can keep the game busy answering.
                for (int i = 0; i < 8; i++)
                {
                    try
                    {
                        if (!socket.Poll(0, SelectMode.SelectRead)) return;
                        EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                        int length = socket.ReceiveFrom(received, ref from);
                        if (Encoding.ASCII.GetString(received, 0, length) != Question) continue;
                        socket.SendTo(Write(), from);
                    }
                    catch (SocketException)
                    {
                    }
                }
            }

            private byte[] Write()
            {
                using (var buffer = new MemoryStream())
                using (var writer = new BinaryWriter(buffer, Encoding.UTF8))
                {
                    writer.Write(Answer.ToCharArray());
                    writer.Write(NetProtocol.Fingerprint);
                    writer.Write(name);
                    writer.Write(host.Port);
                    writer.Write(host.Roster.Count);
                    writer.Write(host.HasPassword);
                    writer.Write(host.Game.Calendar.Date.Year);
                    writer.Flush();
                    return buffer.ToArray();
                }
            }

            public void Dispose() => socket.Close();
        }

        /// <summary>Looks for games and collects the answers.</summary>
        public sealed class Search : IDisposable
        {
            private readonly Socket socket;
            private readonly byte[] received = new byte[1024];
            private readonly List<FoundGame> found = new List<FoundGame>();

            public IReadOnlyList<FoundGame> Found => found;

            public Search()
            {
                socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
                socket.EnableBroadcast = true;
            }

            /// <summary>Calls out to the whole local network, or to one address.</summary>
            public void Ask(string address = null, int port = Port)
            {
                try
                {
                    var to = address == null ? IPAddress.Broadcast : IPAddress.Parse(address);
                    socket.SendTo(Encoding.ASCII.GetBytes(Question), new IPEndPoint(to, port));
                }
                catch (Exception error) when (error is SocketException || error is FormatException)
                {
                    // No network to call out on; nothing is found.
                }
            }

            public void Poll()
            {
                for (int i = 0; i < 32; i++)
                {
                    try
                    {
                        if (!socket.Poll(0, SelectMode.SelectRead)) return;
                        EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                        int length = socket.ReceiveFrom(received, ref from);
                        Read(((IPEndPoint)from).Address.ToString(), length);
                    }
                    catch (Exception error) when (error is SocketException || error is IOException)
                    {
                        // Something else answered, or nothing is listening there.
                    }
                }
            }

            private void Read(string address, int length)
            {
                using (var reader = new BinaryReader(new MemoryStream(received, 0, length), Encoding.UTF8))
                {
                    if (new string(reader.ReadChars(Answer.Length)) != Answer) return;
                    bool same = reader.ReadInt32() == NetProtocol.Fingerprint;
                    var game = new FoundGame
                    {
                        Address = address, SameVersion = same, Name = reader.ReadString(), Port = reader.ReadInt32(),
                        Players = reader.ReadInt32(), HasPassword = reader.ReadBoolean(), Year = reader.ReadInt32(),
                    };
                    found.RemoveAll(g => g.Address == game.Address && g.Port == game.Port);
                    if (found.Count < 32) found.Add(game);
                }
            }

            public void Dispose() => socket.Close();
        }
    }
}
