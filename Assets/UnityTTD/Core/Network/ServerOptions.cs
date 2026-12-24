using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>How a dedicated server was asked to start, read from its command line.</summary>
    public sealed class ServerOptions
    {
        public bool Dedicated;
        public int Port = NetProtocol.DefaultPort;
        public string Name = "UnityTTD server";
        public string Password = "";
        public string AdminPassword = "";
        /// <summary>A saved game to carry on, or "" for a new one.</summary>
        public string Load = "";
        /// <summary>A scenario to start from, or "".</summary>
        public string Scenario = "";
        public int Players = HostSession.MostPlayers;
        public int Companies = Simulation.MaxCompanies;
        /// <summary>Whether searches on the local network find it.</summary>
        public bool Announce = true;
        /// <summary>Whether the game waits while nobody is connected.</summary>
        public bool PauseWhenEmpty = true;
        /// <summary>Real minutes between saves. 0 is never.</summary>
        public int AutosaveMinutes = 10;

        /// <summary>What was wrong with the command line.</summary>
        public readonly List<string> Problems = new List<string>();

        /// <summary>
        /// Reads arguments such as -dedicated -port 3990 -password secret. Ones it does not know
        /// are left alone, since Unity has its own.
        /// </summary>
        public static ServerOptions Parse(IReadOnlyList<string> args)
        {
            var options = new ServerOptions();
            for (int i = 0; i < args.Count; i++)
            {
                string Text()
                {
                    if (i + 1 < args.Count) return args[++i];
                    options.Problems.Add($"{args[i]} needs a value.");
                    return "";
                }
                int Number(int lowest, int highest, int otherwise)
                {
                    var name = args[i];
                    if (int.TryParse(Text(), out var n) && n >= lowest && n <= highest) return n;
                    options.Problems.Add($"{name} is a number from {lowest} to {highest}.");
                    return otherwise;
                }

                switch (args[i].ToLowerInvariant())
                {
                    case "-dedicated": options.Dedicated = true; break;
                    case "-port": options.Port = Number(1, 65535, options.Port); break;
                    case "-servername": options.Name = Text(); break;
                    case "-password": options.Password = Text(); break;
                    case "-adminpassword": options.AdminPassword = Text(); break;
                    case "-load": options.Load = Text(); break;
                    case "-scenario": options.Scenario = Text(); break;
                    case "-players": options.Players = Number(1, HostSession.MostPlayers, options.Players); break;
                    case "-companies": options.Companies = Number(1, Simulation.MaxCompanies, options.Companies); break;
                    case "-autosave": options.AutosaveMinutes = Number(0, 1440, options.AutosaveMinutes); break;
                    case "-private": options.Announce = false; break;
                    case "-runempty": options.PauseWhenEmpty = false; break;
                }
            }
            return options;
        }
    }
}
