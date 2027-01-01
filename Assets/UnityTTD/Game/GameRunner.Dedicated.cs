using System;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// A server with no player and no picture, started from the command line:
    /// UnityTTD -batchmode -nographics -logFile - -dedicated
    /// Commands can be typed into its window, or sent by a player with the admin password.
    /// </summary>
    public partial class GameRunner
    {
        private HostSession server;
        private ServerOptions serverOptions;
        private readonly ConcurrentQueue<string> typed = new ConcurrentQueue<string>();
        private float sinceSave;
        private int printed;

        /// <summary>Starts the server if the command line asks for one. True if it did ask.</summary>
        private bool StartDedicatedServer()
        {
            var options = ServerOptions.Parse(Environment.GetCommandLineArgs());
            if (!options.Dedicated) return false;
            serverOptions = options;
            foreach (var problem in options.Problems) Debug.LogWarning(problem);

            Application.runInBackground = true;
            Application.targetFrameRate = 30;
            QualitySettings.vSyncCount = 0;
            AudioListener.volume = 0f;
            try
            {
                server = new HostSession(ServerGame(options), options.Port, options.Password, options.Name, dedicated: true)
                {
                    AdminPassword = options.AdminPassword,
                    PlayerLimit = options.Players,
                    CompanyLimit = options.Companies,
                    MoreCommands = RunServerCommand,
                };
            }
            catch (Exception error) when (error is SocketException || error is SaveException)
            {
                Debug.LogError($"The server could not start: {error.Message}");
                Application.Quit(1);
                return true;
            }
            LoadBans(server);
            if (options.Announce) announcer = Announce(server, options.Name);
            Debug.Log($"{options.Name} is open on port {server.Port}. Type help for the commands.");
            ReadConsole();
            return true;
        }

        private Simulation ServerGame(ServerOptions options)
        {
            if (options.Load != "") return Slots.Load(options.Load);
            if (options.Scenario != "")
            {
                var scenario = Scenarios.Load(options.Scenario);
                scenario.StartPlaying();
                return scenario;
            }
            var settings = LoadSettings();
            var content = LoadContent(settings.climate);
            AddModScripts(settings);
            settings.emptyStart = true;
            if (contentProblem != "") Debug.LogWarning(contentProblem);
            return new Simulation(settings, content);
        }

        private void ReadConsole()
        {
            var reader = new Thread(() =>
            {
                try
                {
                    string line;
                    while ((line = Console.ReadLine()) != null) typed.Enqueue(line);
                }
                catch (Exception error) when (error is System.IO.IOException || error is ObjectDisposedException)
                {
                    // There is no window to type in; the admin password still works.
                }
            }) { IsBackground = true };
            reader.Start();
        }

        private string RunServerCommand(string[] words)
        {
            var name = words.Length > 1 ? string.Join(" ", words, 1, words.Length - 1) : "";
            try
            {
                switch (words[0].ToLowerInvariant())
                {
                    case "save":
                        if (name == "") name = SaveSlots.DefaultName(server.Game);
                        Slots.Save(name, server.Game);
                        return $"Saved as {name}.";
                    case "load":
                        server.Replace(Slots.Load(name));
                        return $"Loaded {name}.";
                    case "quit":
                        Application.Quit();
                        return "Closing.";
                    default:
                        return null;
                }
            }
            catch (SaveException error)
            {
                return error.Message;
            }
        }

        private void TickDedicatedServer()
        {
            server.Poll();
            announcer?.Poll();
            while (typed.TryDequeue(out var line))
            {
                foreach (var reply in ServerConsole.Run(server, line)) Debug.Log(reply);
            }
            for (; printed < server.ChatCount; printed++)
            {
                int at = server.ChatLog.Count - (server.ChatCount - printed);
                if (at >= 0) Debug.Log(server.ChatLog[at]);
            }
            if (server.Notice != shownNotice)
            {
                shownNotice = server.Notice;
                Debug.Log(shownNotice);
            }

            if (server.Paused || (serverOptions.PauseWhenEmpty && server.PlayerCount == 0)) return;
            pending += Mathf.Min(Time.unscaledDeltaTime, 0.25f);
            while (pending >= Simulation.StepSeconds)
            {
                server.Step();
                pending -= Simulation.StepSeconds;
            }

            sinceSave += Time.unscaledDeltaTime;
            if (serverOptions.AutosaveMinutes == 0 || sinceSave < serverOptions.AutosaveMinutes * 60f) return;
            sinceSave = 0f;
            var slot = Autosave.NextName(Slots);
            Debug.Log(RunServerCommand(new[] { "save", slot }));
        }
    }
}
