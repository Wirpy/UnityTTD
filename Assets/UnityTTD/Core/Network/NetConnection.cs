using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace UnityTTD.Core
{
    /// <summary>
    /// Messages over one TCP socket, without blocking or threads: call Poll often. Each message
    /// is its length, its kind and its contents.
    /// </summary>
    internal sealed class NetConnection : IDisposable
    {
        /// <summary>A player this far behind in receiving is given up on.</summary>
        private const int MostUnsent = 64 * 1024 * 1024;

        private readonly Socket socket;
        private readonly int largest;
        private readonly Queue<byte[]> unsent = new Queue<byte[]>();
        private int sentOfFirst, unsentBytes;
        private byte[] received = new byte[4096];
        private int receivedCount, readFrom;

        /// <summary>Why the connection is over, or null while it is open.</summary>
        public string Closed { get; private set; }

        /// <summary>The other side's address, without the port.</summary>
        public string Address { get; }

        public NetConnection(Socket socket, int largest)
        {
            try
            {
                Address = (socket.RemoteEndPoint as System.Net.IPEndPoint)?.Address.ToString() ?? "";
            }
            catch (SocketException)
            {
                Address = "";
            }
            this.socket = socket;
            this.largest = largest;
            socket.Blocking = false;
            socket.NoDelay = true;
        }

        public void Send(NetMessage kind, Action<BinaryWriter> write = null)
        {
            if (Closed != null) return;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, Encoding.UTF8))
            {
                writer.Write(0);
                writer.Write((byte)kind);
                write?.Invoke(writer);
                writer.Flush();
                writer.Seek(0, SeekOrigin.Begin);
                writer.Write((int)buffer.Length - 4);
                writer.Flush();
                unsent.Enqueue(buffer.ToArray());
                unsentBytes += (int)buffer.Length;
            }
            if (unsentBytes > MostUnsent) Close("The connection is too slow.");
        }

        /// <summary>Sends what is waiting and takes in what has arrived.</summary>
        public void Poll()
        {
            if (Closed != null) return;
            try
            {
                while (unsent.Count > 0)
                {
                    var first = unsent.Peek();
                    int sent = socket.Send(first, sentOfFirst, first.Length - sentOfFirst, SocketFlags.None, out var error);
                    if (error == SocketError.WouldBlock) break;
                    if (error != SocketError.Success) throw new SocketException((int)error);
                    sentOfFirst += sent;
                    unsentBytes -= sent;
                    if (sentOfFirst < first.Length) break;
                    unsent.Dequeue();
                    sentOfFirst = 0;
                }

                // Stop at a few messages' worth; the rest can wait in the socket.
                while (receivedCount - readFrom <= largest && socket.Poll(0, SelectMode.SelectRead))
                {
                    MakeRoom();
                    int got = socket.Receive(received, receivedCount, received.Length - receivedCount, SocketFlags.None, out var error);
                    if (error == SocketError.WouldBlock) break;
                    if (error != SocketError.Success) throw new SocketException((int)error);
                    if (got == 0)
                    {
                        Close("The other side closed the connection.");
                        break;
                    }
                    receivedCount += got;
                }
            }
            catch (Exception error) when (error is SocketException || error is ObjectDisposedException)
            {
                Close("The connection was lost.");
            }
        }

        /// <summary>The next whole message, if one has arrived. Still works once the connection is closed.</summary>
        public bool TryRead(out NetMessage kind, out BinaryReader contents)
        {
            kind = default;
            contents = null;
            if (receivedCount - readFrom < 4) return false;
            int length = BitConverter.ToInt32(received, readFrom);
            if (length < 1 || length > largest)
            {
                Close("The other side sent something that is not part of this game.");
                readFrom = receivedCount = 0;
                return false;
            }
            if (receivedCount - readFrom - 4 < length) return false;

            kind = (NetMessage)received[readFrom + 4];
            var copy = new byte[length - 1];
            Array.Copy(received, readFrom + 5, copy, 0, copy.Length);
            contents = new BinaryReader(new MemoryStream(copy), Encoding.UTF8);
            readFrom += 4 + length;
            return true;
        }

        private void MakeRoom()
        {
            if (readFrom > 0)
            {
                Array.Copy(received, readFrom, received, 0, receivedCount - readFrom);
                receivedCount -= readFrom;
                readFrom = 0;
            }
            if (received.Length - receivedCount < 4096) Array.Resize(ref received, received.Length * 2);
        }

        public void Close(string why)
        {
            if (Closed != null) return;
            Closed = why;
            socket.Close();
        }

        private Socket leaving;
        private DateTime leaveBy;

        /// <summary>
        /// Closes after sending what is waiting, without losing it. A socket closed while something
        /// from the other side is unread resets the connection, which throws away the last message
        /// on its way to them. Call <see cref="Left"/> until it says they have gone.
        /// </summary>
        public void Leave(string why)
        {
            Poll();
            if (Closed != null) return;
            Closed = why;
            leaving = socket;
            leaveBy = DateTime.UtcNow.AddSeconds(2);
            try
            {
                leaving.Shutdown(SocketShutdown.Send);
            }
            catch (SocketException)
            {
                EndLeaving();
            }
        }

        /// <summary>Takes in and drops what still arrives. True once the socket is closed.</summary>
        public bool Left()
        {
            if (leaving == null) return true;
            var dropped = new byte[4096];
            while (leaving.Poll(0, SelectMode.SelectRead))
            {
                int got = leaving.Receive(dropped, 0, dropped.Length, SocketFlags.None, out var error);
                if (error == SocketError.WouldBlock) break;
                if (error != SocketError.Success || got == 0)
                {
                    EndLeaving();
                    return true;
                }
                if (DateTime.UtcNow > leaveBy) break;
            }
            if (DateTime.UtcNow > leaveBy) EndLeaving();
            return leaving == null;
        }

        private void EndLeaving()
        {
            leaving?.Close();
            leaving = null;
        }

        public void Dispose()
        {
            Close("Left the game.");
            EndLeaving();
        }
    }
}
