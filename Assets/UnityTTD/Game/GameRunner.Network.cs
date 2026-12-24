using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Hosting and joining games over the network, the screen for it and the chat.</summary>
    public partial class GameRunner
    {
        private const string ServersKey = "UnityTTD.servers";

        private GameSession session;
        private LanDiscovery.Announcer announcer;
        private LanDiscovery.Search search;
        private int shownCopy, shownCompany, shownChat;
        private string shownNotice;
        private string networkNote = "";
        private string address = "127.0.0.1", portText = NetProtocol.DefaultPort.ToString(), playerName = "Player", password = "";
        private string companyPassword = "", newCompanyPassword = "", adminPassword = "", adminLine = "", publicAddress = "", chatText = "";
        private int joinAs, chatTo;
        private float chatUntil;
        private Vector2 networkScroll;

        private HostSession Hosting => session as HostSession;
        private bool Joined => session is ClientSession;
        /// <summary>In a network game without a company: looking on only.</summary>
        private bool Watching => session != null && session.Company == GameSession.Spectator;

        /// <summary>Keeps in touch with the other players. Call every frame.</summary>
        private void PollNetwork()
        {
            search?.Poll();
            if (session == null) return;
            session.Poll();
            announcer?.Poll();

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
                shownCompany = session.Company;
                Begin(session.Game, !first);
                if (first) Play();
            }
            else if (session.Game != null && session.Company != shownCompany)
            {
                shownCompany = session.Company;
                Begin(session.Game, true);
            }
            if (session.Notice != shownNotice)
            {
                shownNotice = session.Notice;
                message = shownNotice ?? "";
            }
            if (session.ChatCount != shownChat)
            {
                shownChat = session.ChatCount;
                chatUntil = Time.unscaledTime + 15f;
            }
        }

        private void HostGame()
        {
            if (!TryPort(portText, out var port)) return;
            HostSession host;
            try
            {
                host = new HostSession(simulation, port, password, playerName);
            }
            catch (SocketException)
            {
                networkNote = $"Port {port} cannot be used. Something else may have it.";
                return;
            }
            host.AdminPassword = adminPassword;
            LoadBans(host);
            announcer = Announce(host, $"{host.Roster[0].Name}'s game");
            session = host;
            Application.runInBackground = true;
            shownCopy = session.Copy;
            shownCompany = session.Company;
            shownNotice = null;
            shownChat = 0;
            networkNote = "";
        }

        /// <summary>Lets searches on this network find the game, if the port for that is free.</summary>
        private static LanDiscovery.Announcer Announce(HostSession host, string name)
        {
            try
            {
                return new LanDiscovery.Announcer(host, name);
            }
            catch (SocketException error)
            {
                Debug.LogWarning($"Searches on this network will not find the game: {error.Message}");
                return null;
            }
        }

        private static string BansFile => Path.Combine(Application.persistentDataPath, "bans.txt");

        private static void LoadBans(HostSession host)
        {
            try
            {
                if (File.Exists(BansFile))
                {
                    foreach (var line in File.ReadAllLines(BansFile)) host.AddBan(line);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning(e.Message);
            }
            host.BansChanged = () =>
            {
                try
                {
                    File.WriteAllLines(BansFile, host.Banned);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Debug.LogWarning(e.Message);
                }
            };
        }

        private void JoinGame(string host, int port)
        {
            LeaveNetworkGame();
            session = new ClientSession(host, port, playerName, joinAs == 1, password, joinAs == 2, companyPassword);
            Application.runInBackground = true;
            shownCopy = 0;
            shownNotice = null;
            shownChat = 0;
            inGame = false;
            networkNote = "Connecting...";
        }

        /// <summary>Stops hosting, or leaves the host's game. Does nothing when playing alone.</summary>
        private void LeaveNetworkGame()
        {
            search?.Dispose();
            search = null;
            if (session == null) return;
            bool joined = Joined;
            announcer?.Dispose();
            announcer = null;
            session.Dispose();
            session = null;
            networkNote = "";
            if (!joined) return;
            // The host's game is not this player's to carry on with.
            inGame = false;
            NewGame();
        }

        private bool TryPort(string text, out int port)
        {
            if (int.TryParse(text, out port) && port > 0 && port < 65536) return true;
            networkNote = "The port is a number from 1 to 65535.";
            return false;
        }

        /// <summary>Reads what was typed as where to join: an invite code, or an address.</summary>
        private bool TryTarget(out string host, out int port)
        {
            if (InviteCode.TryRead(address, out host, out port)) return true;
            host = address.Trim();
            return TryPort(portText, out port);
        }

        private void DrawMultiplayer()
        {
            networkScroll = GUILayout.BeginScrollView(networkScroll);
            if (session != null && session.Game != null) DrawNetworkGame();
            else if (inGame) DrawOpening();
            else DrawJoining();
            GUILayout.EndScrollView();
            GUILayout.Label(networkNote);
            if (MenuButton("Back"))
            {
                // Leaving the screen while still connecting gives up.
                if (!inGame) LeaveNetworkGame();
                Back();
            }
        }

        private void DrawOpening()
        {
            playerName = Field("Your name", playerName);
            portText = Field("Port", portText);
            password = Field("Password to join (can be left empty)", password);
            adminPassword = Field("Admin password, for running the server from another PC (optional)", adminPassword);
            if (MenuButton("Open this game to others")) HostGame();
        }

        private void DrawJoining()
        {
            address = Field("Host's address or invite code", address);
            portText = Field("Port (not needed with a code)", portText);
            playerName = Field("Your name", playerName);
            password = Field("Game password (can be left empty)", password);
            joinAs = GUILayout.SelectionGrid(joinAs, new[] { "Play together", "Compete", "Watch" }, 3, GUILayout.Height(28f));
            if (joinAs != 2) companyPassword = Field("Company password (if it has one)", companyPassword);
            if (MenuButton("Join") && TryTarget(out var host, out var port)) JoinGame(host, port);
            if (GUILayout.Button("Remember this server", GUILayout.Height(28f)) && TryTarget(out var kept, out var keptPort))
            {
                var servers = Servers();
                var entry = $"{kept}:{keptPort}";
                if (!servers.Contains(entry)) servers.Add(entry);
                SaveServers(servers);
            }
            DrawServerList();
            GUILayout.Label("To host, start or load a game, then open its menu and pick Multiplayer.");
        }

        private void DrawServerList()
        {
            if (GUILayout.Button("Find games on this network", GUILayout.Height(28f)))
            {
                search?.Dispose();
                search = new LanDiscovery.Search();
                search.Ask();
            }
            if (search != null)
            {
                GUILayout.Label(search.Found.Count == 0 ? "No game has answered yet." : "Games found:");
                foreach (var game in search.Found)
                {
                    var about = !game.SameVersion ? "another version" : $"{game.Players} players, {game.Year}{(game.HasPassword ? ", password" : "")}";
                    if (GUILayout.Button($"{game.Name}   {game.Address}:{game.Port}   ({about})") && game.SameVersion) JoinGame(game.Address, game.Port);
                }
            }
            var servers = Servers();
            if (servers.Count > 0) GUILayout.Label("Remembered servers:");
            foreach (var server in servers)
            {
                GUILayout.BeginHorizontal();
                int colon = server.LastIndexOf(':');
                if (GUILayout.Button(server) && colon > 0 && TryPort(server.Substring(colon + 1), out var port)) JoinGame(server.Substring(0, colon), port);
                bool forget = GUILayout.Button("Forget", GUILayout.Width(60f));
                GUILayout.EndHorizontal();
                if (!forget) continue;
                servers.Remove(server);
                SaveServers(servers);
                break;
            }
        }

        private static List<string> Servers() =>
            new List<string>(PlayerPrefs.GetString(ServersKey, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));

        private static void SaveServers(List<string> servers)
        {
            PlayerPrefs.SetString(ServersKey, string.Join("\n", servers));
            PlayerPrefs.Save();
        }

        /// <summary>The screen while in a network game: how to invite, who is in, and what you can change.</summary>
        private void DrawNetworkGame()
        {
            if (Hosting != null) DrawInvite();

            GUILayout.Label("Players");
            foreach (var player in session.Roster)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{player.Name}: {(player.Company < 0 ? "watching" : session.Game.Companies[player.Company].Name)}");
                if (Hosting != null && player.Id != 0)
                {
                    if (GUILayout.Button("Watch only", GUILayout.Width(90f))) Hosting.Move(player.Id, GameSession.Spectator);
                    if (GUILayout.Button("Kick", GUILayout.Width(50f))) Hosting.Kick(player.Id);
                    if (GUILayout.Button("Ban", GUILayout.Width(50f))) Hosting.Ban(player.Id);
                }
                GUILayout.EndHorizontal();
            }
            if (Hosting != null)
            {
                foreach (var banned in new List<string>(Hosting.Banned))
                {
                    if (GUILayout.Button($"Lift the ban on {banned}")) Hosting.Unban(banned);
                }
            }

            GUILayout.Space(8f);
            GUILayout.Label("Your company");
            companyPassword = Field("Password of the company you move to (if it has one)", companyPassword);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Watch")) session.MoveTo(GameSession.Spectator);
            if (GUILayout.Button("Start a new one")) session.MoveTo(GameSession.NewCompany);
            GUILayout.EndHorizontal();
            foreach (var company in session.Game.Companies)
            {
                if (company.Closed || company.Computer || company.Id == session.Company) continue;
                if (GUILayout.Button($"Move to {company.Name}")) session.MoveTo(company.Id, companyPassword);
            }
            if (!Watching)
            {
                newCompanyPassword = Field("Set a password for your company (empty lifts it)", newCompanyPassword);
                if (GUILayout.Button("Set password")) session.SetCompanyPassword(newCompanyPassword);
            }

            if (Joined)
            {
                GUILayout.Space(8f);
                adminPassword = Field("Admin password", adminPassword);
                adminLine = Field("Server command (help lists them)", adminLine);
                if (GUILayout.Button("Run"))
                {
                    session.Admin(adminPassword, adminLine);
                    adminLine = "";
                }
                for (int i = Math.Max(0, session.ChatLog.Count - 10); i < session.ChatLog.Count; i++) GUILayout.Label(session.ChatLog[i]);
            }

            GUILayout.Space(8f);
            if (MenuButton(Hosting != null ? "Close the game to others" : "Leave game"))
            {
                LeaveNetworkGame();
                if (!inGame) Show(Screens.Title);
            }
        }

        private void DrawInvite()
        {
            GUILayout.Label($"Others can join on port {Hosting.Port}. They find it with \"Find games on this network\", or with a code:");
            var addresses = LocalAddresses();
            foreach (var local in addresses) Copyable($"On this network: {local}", InviteCode.Make(local, Hosting.Port));
            if (addresses.Count == 0) GUILayout.Label("See your computer's network settings for its address.");
            publicAddress = Field("Your internet address, for a code to send friends (the port must be forwarded)", publicAddress);
            var code = InviteCode.Make(publicAddress, Hosting.Port);
            if (code != null) Copyable("Over the internet", code);
        }

        private static void Copyable(string label, string code)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label}  {code}");
            if (GUILayout.Button("Copy", GUILayout.Width(50f))) GUIUtility.systemCopyBuffer = code;
            GUILayout.EndHorizontal();
        }

        private static string Field(string label, string value)
        {
            GUILayout.Label(label);
            return GUILayout.TextField(value, 60, GUILayout.Height(24f));
        }

        private static List<string> LocalAddresses()
        {
            var addresses = new List<string>();
            try
            {
                foreach (var found in Dns.GetHostAddresses(Dns.GetHostName()))
                {
                    if (found.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(found)) addresses.Add(found.ToString());
                }
            }
            catch (SocketException)
            {
            }
            return addresses;
        }

        private static Rect ChatArea => new Rect(320f, Screen.height - 190f, Mathf.Min(460f, Screen.width - 330f), 180f);
        private bool ChatShown => session != null && screen == Screens.None;

        /// <summary>The last few lines said, and a line to type in. Enter sends.</summary>
        private void DrawChat()
        {
            var orbit = Camera.main != null ? Camera.main.GetComponent<OrbitCamera>() : null;
            if (!ChatShown)
            {
                if (orbit != null) orbit.Typing = false;
                return;
            }

            var e = Event.current;
            bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            bool typing = GUI.GetNameOfFocusedControl() == "chat";
            if (enter) e.Use();

            GUILayout.BeginArea(ChatArea);
            GUILayout.FlexibleSpace();
            if (typing || Time.unscaledTime < chatUntil)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                for (int i = Math.Max(0, session.ChatLog.Count - 6); i < session.ChatLog.Count; i++) GUILayout.Label(session.ChatLog[i]);
                GUILayout.EndVertical();
            }
            GUILayout.BeginHorizontal();
            var targets = new List<(string name, ChatTo to, int player)> { ("All", ChatTo.Everyone, 0), ("Team", ChatTo.Company, 0) };
            foreach (var player in session.Roster)
            {
                if (player.Id != session.Id) targets.Add((player.Name, ChatTo.Player, player.Id));
            }
            chatTo %= targets.Count;
            if (GUILayout.Button("To: " + targets[chatTo].name, GUILayout.Width(120f))) chatTo = (chatTo + 1) % targets.Count;
            GUI.SetNextControlName("chat");
            chatText = GUILayout.TextField(chatText, GameSession.LongestChat);
            if (GUILayout.Button("Send", GUILayout.Width(50f)) || (enter && typing))
            {
                session.Say(chatText, targets[chatTo].to, targets[chatTo].player);
                chatText = "";
                GUI.FocusControl(null);
            }
            else if (enter) GUI.FocusControl("chat");
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // Clicking the map lets go of the chat line.
            if (e.type == EventType.MouseDown && !ChatArea.Contains(e.mousePosition)) GUI.FocusControl(null);
            if (orbit != null) orbit.Typing = typing;
        }

        /// <summary>How each company is doing, once there is more than one.</summary>
        private void DrawCompanies()
        {
            if (Watching) GUILayout.Label("You are watching.");
            if (simulation.Companies.Count < 2) return;
            foreach (var company in simulation.Companies)
            {
                GUILayout.Label($"{(company.Id == localCompany && !Watching ? "> " : "")}{company.Name}: {(company.Closed ? "closed" : (company.Money - company.Loan).ToString("N0"))}");
            }
        }

        private void OnDestroy()
        {
            announcer?.Dispose();
            search?.Dispose();
            session?.Dispose();
            server?.Dispose();
        }
    }
}
