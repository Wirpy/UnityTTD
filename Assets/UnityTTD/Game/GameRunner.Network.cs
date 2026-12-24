using System;
using System.Net;
using System.Net.Sockets;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Hosting and joining games over the network, and the screen for it.</summary>
    public partial class GameRunner
    {
        private GameSession session;
        private int shownCopy;
        private string shownNotice;
        private string networkNote = "";
        private string address = "127.0.0.1", portText = NetProtocol.DefaultPort.ToString(), playerName = "Player", password = "";
        private bool compete;

        private HostSession Hosting => session as HostSession;
        private bool Joined => session is ClientSession;

        /// <summary>Keeps in touch with the other players. Call every frame.</summary>
        private void PollNetwork()
        {
            if (session == null) return;
            session.Poll();

            if (session.Ended != null)
            {
                var why = session.Ended;
                LeaveNetworkGame();
                networkNote = why;
                Show(Screens.Multiplayer);
                return;
            }
            if (session.Game != null && session.Copy != shownCopy)
            {
                // The first copy a player gets opens the game; later ones keep the view as it is.
                bool first = !inGame;
                shownCopy = session.Copy;
                Begin(session.Game, !first);
                if (first) Play();
            }
            if (session.Notice != shownNotice)
            {
                shownNotice = session.Notice;
                message = shownNotice ?? "";
            }
        }

        private void HostGame()
        {
            if (!TryPort(out var port)) return;
            try
            {
                session = new HostSession(simulation, port, password);
            }
            catch (SocketException)
            {
                networkNote = $"Port {port} cannot be used. Something else may have it.";
                return;
            }
            Application.runInBackground = true;
            shownCopy = session.Copy;
            shownNotice = null;
            networkNote = "";
        }

        private void JoinGame()
        {
            if (!TryPort(out var port)) return;
            LeaveNetworkGame();
            session = new ClientSession(address.Trim(), port, playerName, compete, password);
            Application.runInBackground = true;
            shownCopy = 0;
            shownNotice = null;
            inGame = false;
            networkNote = "Connecting...";
        }

        /// <summary>Stops hosting, or leaves the host's game. Does nothing when playing alone.</summary>
        private void LeaveNetworkGame()
        {
            if (session == null) return;
            bool joined = Joined;
            session.Dispose();
            session = null;
            networkNote = "";
            if (!joined) return;
            // The host's game is not this player's to carry on with.
            inGame = false;
            NewGame();
        }

        private bool TryPort(out int port)
        {
            if (int.TryParse(portText, out port) && port > 0 && port < 65536) return true;
            networkNote = "The port is a number from 1 to 65535.";
            return false;
        }

        private void DrawMultiplayer()
        {
            if (Hosting != null)
            {
                GUILayout.Label($"Others can join on port {Hosting.Port}.");
                GUILayout.Label($"Your address on this network: {LocalAddresses()}");
                GUILayout.Label("Players:");
                foreach (var player in Hosting.Players) GUILayout.Label("  " + player);
                if (MenuButton("Close the game to others")) LeaveNetworkGame();
                if (MenuButton("Back")) Back();
                return;
            }

            if (!inGame)
            {
                address = Field("Host's address", address);
                playerName = Field("Your name", playerName);
            }
            portText = Field("Port", portText);
            password = Field("Password (can be left empty)", password);
            if (inGame)
            {
                if (MenuButton("Open this game to others")) HostGame();
            }
            else
            {
                compete = GUILayout.SelectionGrid(compete ? 1 : 0, new[] { "Play together", "Compete" }, 2, GUILayout.Height(28f)) == 1;
                if (MenuButton("Join")) JoinGame();
                GUILayout.Label("To host, start or load a game, then open its menu and pick Multiplayer.");
            }
            GUILayout.Label(networkNote);
            if (MenuButton("Back"))
            {
                LeaveNetworkGame();
                Back();
            }
        }

        private static string Field(string label, string value)
        {
            GUILayout.Label(label);
            return GUILayout.TextField(value, 60, GUILayout.Height(24f));
        }

        private static string LocalAddresses()
        {
            try
            {
                var found = Array.FindAll(Dns.GetHostAddresses(Dns.GetHostName()), a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a));
                if (found.Length > 0) return string.Join(", ", (object[])found);
            }
            catch (SocketException)
            {
            }
            return "see your computer's network settings";
        }

        /// <summary>How each company is doing, once there is more than one.</summary>
        private void DrawCompanies()
        {
            if (simulation.Companies.Count < 2) return;
            foreach (var company in simulation.Companies)
            {
                GUILayout.Label($"{(company.Id == localCompany ? "> " : "")}{company.Name}: {(company.Closed ? "closed" : (company.Money - company.Loan).ToString("N0"))}");
            }
        }

        private void OnDestroy() => session?.Dispose();
    }
}
