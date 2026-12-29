using System;

namespace UnityTTD.Core
{
    public enum NewsKind { Industry, Subsidy, Town, Station, Vehicle, Advice, Accident, Company, Economy }

    /// <summary>One message about something that happened.</summary>
    public class NewsItem
    {
        public DateTime Date { get; }
        public NewsKind Kind { get; }
        public string Text { get; }
        /// <summary>Where it happened, if anywhere in particular.</summary>
        public TileCoord? Tile { get; }
        /// <summary>The company it is for, or -1 for everyone.</summary>
        public int Company { get; }

        public NewsItem(DateTime date, NewsKind kind, string text, TileCoord? tile, int company = -1)
        {
            Company = company;
            Date = date;
            Kind = kind;
            Text = text;
            Tile = tile;
        }
    }
}
