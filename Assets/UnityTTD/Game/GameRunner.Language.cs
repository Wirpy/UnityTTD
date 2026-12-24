using System;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The player's language, currency and units.</summary>
    public partial class GameRunner
    {
        /// <summary>Each language under its own name, with the file in Resources/Lang it is read from.</summary>
        private static readonly string[] LanguageFiles = { "", "de", "fr", "sv" };
        private static readonly string[] LanguageNames = { "English", "Deutsch", "Français", "Svenska" };

        private static Translation words = Translation.English;
        private static Currency currency = Currency.All[0];

        private static string T(string english) => words[english];

        private static string Money(double pounds) => currency.Write(pounds);

        private void ApplyLanguageAndCurrency()
        {
            var file = string.IsNullOrEmpty(playerOptions.language) ? null : Resources.Load<TextAsset>("Lang/" + playerOptions.language);
            words = file == null ? Translation.English : Translation.Parse(file.text);
            currency = Currency.Get(playerOptions.currency);
        }

        private static string[] Translated(string[] names) => Array.ConvertAll(names, T);
    }
}
