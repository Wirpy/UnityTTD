using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace UnityTTD.Core
{
    public enum SpeedUnit { Kmh, Mph, Metric }

    /// <summary>A way of writing money. The game counts in pounds; the rest are round rates of our own.</summary>
    public sealed class Currency
    {
        public readonly string Code;
        public readonly string Before;
        public readonly string After;
        public readonly double PerPound;

        private Currency(string code, string before, string after, double perPound)
        {
            Code = code;
            Before = before;
            After = after;
            PerPound = perPound;
        }

        public static readonly Currency[] All =
        {
            new Currency("GBP", "£", "", 1),
            new Currency("USD", "$", "", 2),
            new Currency("EUR", "€", "", 2),
            new Currency("SEK", "", " kr", 20),
            new Currency("JPY", "¥", "", 300),
        };

        public static Currency Get(string code) => Array.Find(All, c => c.Code == code) ?? All[0];

        /// <summary>For example "£1,200" or "-$40".</summary>
        public string Write(double pounds)
        {
            double value = Math.Round(pounds * PerPound);
            string number = Math.Abs(value).ToString("N0", CultureInfo.InvariantCulture);
            return (value < 0 ? "-" : "") + Before + number + After;
        }
    }

    /// <summary>Money and measures as one player likes to read them. Nothing here changes the game.</summary>
    public static class Units
    {
        /// <summary>OpenTTD's km/h for something that moves one tile a second.</summary>
        public const float KmhPerTilePerSecond = 56f;
        /// <summary>Aircraft show their true speed, four times what they move at, as in OpenTTD.</summary>
        public const float PlaneFactor = 4f;

        public static string Weight(double tonnes, int unit) =>
            unit == 0 ? $"{Math.Round(tonnes * 1.102311)} tons" : unit == 2 ? $"{Math.Round(tonnes * 1000)} kg" : $"{Math.Round(tonnes)} t";

        /// <summary>As OpenTTD counts it, a level of the land is 50 metres, or 150 feet.</summary>
        public static string Height(int levels, bool feet) => feet ? $"{levels * 150} ft" : $"{levels * 50} m";

        public static string Speed(float kmh, SpeedUnit unit) =>
            unit == SpeedUnit.Mph ? $"{Math.Round(kmh * 0.621371f)} mph"
            : unit == SpeedUnit.Metric ? $"{Math.Round(kmh / 3.6f)} m/s"
            : $"{Math.Round(kmh)} km/h";

        public static string Power(int horsepower, SpeedUnit unit) =>
            unit == SpeedUnit.Mph ? $"{horsepower} hp" : $"{Math.Round(horsepower * 0.7457)} kW";

        /// <summary>A pull, in OpenTTD's unit for each way of showing speed.</summary>
        public static string Force(float kilonewtons, SpeedUnit unit) =>
            unit == SpeedUnit.Mph ? $"{Math.Round(kilonewtons * 224.809f)} lbf"
            : unit == SpeedUnit.Metric ? $"{Math.Round(kilonewtons)} kN"
            : $"{Math.Round(kilonewtons * 101.972f)} kgf";

        private static readonly Regex Need = new Regex(@"You need (\d+) money");

        /// <summary>Rewrites the sum in a refusal such as "You need 150 money for that."</summary>
        public static string Sums(string text, Currency currency) =>
            text == null ? null : Need.Replace(text, m => "You need " + currency.Write(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)));
    }
}
