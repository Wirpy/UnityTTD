using System;
using System.IO;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The high score table, kept on this computer.</summary>
    public partial class GameRunner
    {
        private static string ScoreFile => Path.Combine(Application.persistentDataPath, "highscores.txt");
        /// <summary>The last year the table was brought up to date for reaching the final year.</summary>
        private int finalScored;

        private static HighScores ReadScores()
        {
            try
            {
                return HighScores.Read(File.Exists(ScoreFile) ? File.ReadAllText(ScoreFile) : "");
            }
            catch (IOException)
            {
                return new HighScores();
            }
        }

        /// <summary>Enters the company being played, when its game is left.</summary>
        private void RecordScore()
        {
            if (!inGame || simulation == null) return;
            var score = HighScores.Of(simulation, localCompany);
            if (score == null) return;
            var scores = ReadScores();
            if (!scores.Add(score)) return;
            try
            {
                File.WriteAllText(ScoreFile, scores.Write());
            }
            catch (IOException error)
            {
                Debug.LogWarning(error.Message);
            }
        }

        /// <summary>As in OpenTTD, the table is brought up at the end of its last year.</summary>
        private void CheckFinalYear()
        {
            if (!inGame || simulation.Calendar.Date.Year != HighScores.FinalYear + 1 || finalScored == simulation.Calendar.Date.Year) return;
            finalScored = simulation.Calendar.Date.Year;
            // Only for a game that was played up to it, not one that started later.
            if (simulation.Settings.startYear > HighScores.FinalYear) return;
            RecordScore();
            if (session == null) Show(Screens.Scores);
        }

        private void OnApplicationQuit() => RecordScore();

        private void DrawScores()
        {
            var scores = ReadScores();
            if (scores.Entries.Count == 0) GUILayout.Label(T("No high scores yet."));
            int place = 1;
            foreach (var entry in scores.Entries)
            {
                GUILayout.Label($"{place++}. {entry.Company}, {T(HighScore.TitleOf(entry.Value))}: {entry.Value:0} of 1000 ({entry.StartYear}–{entry.Year})");
            }
            GUILayout.Space(12f);
            if (MenuButton("Back")) Back();
        }
    }
}
