using System;
using System.Collections.Generic;
using System.Globalization;

namespace UnityTTD.Core
{
    public sealed class HighScore
    {
        /// <summary>Tells one game from another, so that it holds one place in the table.</summary>
        public string Game;
        public string Company;
        /// <summary>The performance rating, out of 1000.</summary>
        public double Value;

        private static readonly string[] Titles =
        {
            "Businessman", "Businessman", "Businessman", "Businessman", "Businessman", "Entrepreneur", "Entrepreneur",
            "Industrialist", "Industrialist", "Capitalist", "Capitalist", "Magnate", "Magnate", "Mogul", "Mogul",
            "Tycoon of the Century",
        };

        /// <summary>What a company with this rating is called, as in OpenTTD.</summary>
        public static string TitleOf(double rating) => Titles[Math.Max(0, Math.Min(Titles.Length - 1, (int)rating / 64))];
        public int StartYear;
        public int Year;
    }

    /// <summary>The best companies there have been, by their performance rating.</summary>
    public sealed class HighScores
    {
        public const int Kept = 10;
        /// <summary>Ends each line. Lines without it are from when the table held money.</summary>
        private const string Rated = "rating";
        /// <summary>OpenTTD shows its table at the end of this year.</summary>
        public const int FinalYear = 2050;

        private readonly List<HighScore> entries = new List<HighScore>();
        public IReadOnlyList<HighScore> Entries => entries;

        /// <summary>Enters a game, or betters its entry. Returns whether the table changed.</summary>
        public bool Add(HighScore score)
        {
            var old = entries.Find(e => e.Game == score.Game);
            if (old != null)
            {
                if (old.Value >= score.Value) return false;
                entries.Remove(old);
            }
            int at = entries.FindIndex(e => e.Value < score.Value);
            entries.Insert(at < 0 ? entries.Count : at, score);
            if (entries.Count > Kept) entries.RemoveAt(entries.Count - 1);
            return entries.Contains(score);
        }

        /// <summary>A company's score in a game, or null where none is kept: in sandbox games and the editor.</summary>
        public static HighScore Of(Simulation game, int company)
        {
            if (game.Editing || game.Settings.sandbox || company < 0 || company >= game.Companies.Count) return null;
            var owner = game.Companies[company];
            // A company that has never earned anything has nothing to boast of.
            if (owner.TotalEarned <= 0) return null;
            return new HighScore
            {
                Game = $"{game.Settings.seed}-{game.Settings.startYear}-{game.Map.Width}x{game.Map.Height}-{game.Settings.rivals}",
                Company = owner.Name,
                Value = game.PerformanceScore(owner),
                StartYear = game.Settings.startYear,
                Year = game.Calendar.Date.Year,
            };
        }

        public string Write()
        {
            var lines = new List<string>();
            foreach (var e in entries)
            {
                lines.Add(string.Join("\t", e.Game, e.Company.Replace('\t', ' ').Replace('\n', ' '),
                    e.Value.ToString("R", CultureInfo.InvariantCulture), e.StartYear.ToString(CultureInfo.InvariantCulture), e.Year.ToString(CultureInfo.InvariantCulture), Rated));
            }
            return string.Join("\n", lines);
        }

        /// <summary>Reads what Write made. Lines that make no sense are left out.</summary>
        public static HighScores Read(string text)
        {
            var scores = new HighScores();
            foreach (var line in (text ?? "").Split('\n'))
            {
                var parts = line.Split('\t');
                if (parts.Length == 6 && parts[5] == Rated && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                    && int.TryParse(parts[3], out var start) && int.TryParse(parts[4], out var year))
                {
                    scores.Add(new HighScore { Game = parts[0], Company = parts[1], Value = value, StartYear = start, Year = year });
                }
            }
            return scores;
        }
    }
}
