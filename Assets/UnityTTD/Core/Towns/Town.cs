namespace UnityTTD.Core
{
    public partial class Town
    {
        public const int LowestRating = -1000;
        public const int HighestRating = 1000;
        public const int InitialRating = 500;

        public string Name { get; }
        public TileCoord Centre { get; }
        public int Houses { get; internal set; }

        /// <summary>What the council thinks of the company, from -1000 to 1000.</summary>
        public int Rating { get; internal set; } = InitialRating;
        /// <summary>Whether the town is building this month.</summary>
        public bool Growing { get; internal set; }
        public bool HasStatue { get; internal set; }
        /// <summary>Months left of the faster growth the company has paid for.</summary>
        public int FundedMonths { get; internal set; }
        /// <summary>Months left during which the town will not deal with the company.</summary>
        public int UnwantedMonths { get; internal set; }
        /// <summary>How far along the next house or road is, from 0 to 1.</summary>
        internal float Progress;

        public Town(string name, TileCoord centre)
        {
            Name = name;
            Centre = centre;
        }

        public string RatingName =>
            Rating <= -400 ? "Appalling" : Rating <= -200 ? "Very poor" : Rating <= 0 ? "Poor" : Rating <= 200 ? "Mediocre"
            : Rating <= 400 ? "Good" : Rating <= 600 ? "Very good" : Rating <= 800 ? "Excellent" : "Outstanding";

        /// <summary>Moves the rating by a step, without carrying it past the limit for that kind of event.</summary>
        internal void ChangeRating(int step, int limit)
        {
            if (step < 0 && Rating > limit) Rating = System.Math.Max(limit, Rating + step);
            else if (step > 0 && Rating < limit) Rating = System.Math.Min(limit, Rating + step);
        }
    }
}
