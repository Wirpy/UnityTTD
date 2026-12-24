using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Typed commands for running a game others are in: at a dedicated server's own window, or
    /// from a player who knows the admin password.
    /// </summary>
    public static class ServerConsole
    {
        public static readonly string[] Help =
        {
            "players: who is in the game",
            "companies: the companies and their numbers",
            "say <text>: tell everyone",
            "kick <player> [reason], ban <player> [reason]: send someone away, by number",
            "unban <address>, bans: list and lift bans",
            "move <player> <company or watch>: move someone",
            "company_password <company> [password]: set or lift a password",
            "pause, unpause",
        };

        /// <summary>Runs one line and returns what to show for it.</summary>
        public static List<string> Run(HostSession host, string line)
        {
            var reply = new List<string>();
            var words = (line ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return reply;
            string Rest(int from) => words.Length > from ? string.Join(" ", words, from, words.Length - from) : "";
            int Number(int at) => words.Length > at && int.TryParse(words[at], out var n) ? n : -100;

            switch (words[0].ToLowerInvariant())
            {
                case "help":
                    reply.AddRange(Help);
                    break;
                case "players":
                    foreach (var player in host.Roster)
                    {
                        reply.Add($"{player.Id}: {player.Name}, {(player.Company < 0 ? "watching" : "company " + (player.Company + 1))}");
                    }
                    if (host.Roster.Count == 0) reply.Add("Nobody is in the game.");
                    break;
                case "companies":
                    foreach (var company in host.Game.Companies)
                    {
                        var about = company.Closed ? ", closed" : company.Computer ? ", computer" : host.HasCompanyPassword(company.Id) ? ", has a password" : "";
                        reply.Add($"{company.Id + 1}: {company.Name}, {company.Money - company.Loan:N0}{about}");
                    }
                    break;
                case "say":
                    host.Announce(Rest(1));
                    break;
                case "kick":
                    reply.Add(host.Kick(Number(1), Rest(2)) ? "Removed." : "There is no such player.");
                    break;
                case "ban":
                    reply.Add(host.Ban(Number(1), Rest(2)) ? "Banned." : "There is no such player.");
                    break;
                case "unban":
                    reply.Add(host.Unban(Rest(1)) ? "Ban lifted." : "That address is not banned.");
                    break;
                case "bans":
                    reply.AddRange(host.Banned);
                    if (host.Banned.Count == 0) reply.Add("Nobody is banned.");
                    break;
                case "move":
                    var where = words.Length > 2 ? words[2].ToLowerInvariant() : "";
                    int target = where == "watch" ? GameSession.Spectator : Number(2) - 1;
                    if (where != "watch" && target < 0) reply.Add("Say which company, or watch.");
                    else reply.Add(host.Move(Number(1), target) ?? "Moved.");
                    break;
                case "company_password":
                    reply.Add(host.SetPasswordOf(Number(1) - 1, Rest(2)) ? (Rest(2).Length > 0 ? "Password set." : "Password lifted.") : "There is no such company.");
                    break;
                case "pause":
                    host.Paused = true;
                    host.Announce("The game is paused.");
                    break;
                case "unpause":
                    host.Paused = false;
                    host.Announce("The game goes on.");
                    break;
                default:
                    reply.Add(host.MoreCommands?.Invoke(words) ?? "Unknown command. Type help for the list.");
                    break;
            }
            return reply;
        }
    }
}
