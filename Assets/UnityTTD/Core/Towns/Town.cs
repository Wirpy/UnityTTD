namespace UnityTTD.Core
{
    public partial class Town
    {
        public const int LowestRating = -1000;
        public const int HighestRating = 1000;
        public const int InitialRating = 500;

        public string Name { get; internal set; }
        public TileCoord Centre { get; }
        public int Houses { get; internal set; }
        /// <summary>The people living in its finished buildings.</summary>
        public int Population { get; internal set; }
        /// <summary>A city starts larger and grows twice as fast.</summary>
        public bool City { get; internal set; }
        /// <summary>How the town lays out its streets.</summary>
        public RoadLayout Layout { get; internal set; } = RoadLayout.BetterRoads;

        private readonly int[] ratings = NewRatings();

        /// <summary>What the council thinks of the first company, from -1000 to 1000.</summary>
        public int Rating { get => ratings[0]; internal set => ratings[0] = value; }
        /// <summary>What the council thinks of a company.</summary>
        public int RatingOf(int company) => ratings[company];
        /// <summary>Whether the town is building this month.</summary>
        public bool Growing { get; internal set; }
        private readonly bool[] statues = new bool[Simulation.MaxCompanies];
        private readonly int[] unwanted = new int[Simulation.MaxCompanies];
        public bool HasStatue(int company) => company >= 0 && statues[company];
        internal void SetStatue(int company) => statues[company] = true;
        /// <summary>Months left of the faster growth the company has paid for.</summary>
        public int FundedMonths { get; internal set; }
        /// <summary>Months left during which the town will not deal with a company.</summary>
        public int UnwantedMonths(int company) => unwanted[company];

        /// <summary>Months left of the road works a company has paid for.</summary>
        public int RoadWorkMonths { get; internal set; }
        /// <summary>Months left of one company's exclusive transport rights, or 0.</summary>
        public int ExclusiveMonths { get; private set; }
        /// <summary>The company holding them, while ExclusiveMonths is above 0.</summary>
        public int ExclusiveCompany { get; private set; }

        /// <summary>Whether a company's stations may be sent what this town and those around it send out.</summary>
        public bool MaySendTo(int company) => ExclusiveMonths == 0 || ExclusiveCompany == company;

        internal void GrantExclusive(int company, int months)
        {
            ExclusiveCompany = company;
            ExclusiveMonths = months;
        }

        internal void EndExclusive() => GrantExclusive(0, 0);

        internal void PassExclusiveMonth()
        {
            if (ExclusiveMonths > 0 && --ExclusiveMonths == 0) ExclusiveCompany = 0;
        }

        /// <summary>A company was caught bribing: it is shunned, and thought no better of than this.</summary>
        internal void Disgrace(int company, int months, int rating)
        {
            unwanted[company] = months;
            ratings[company] = System.Math.Min(ratings[company], rating);
        }

        internal void ForgiveOneMonth()
        {
            for (int i = 0; i < unwanted.Length; i++)
            {
                if (unwanted[i] > 0) unwanted[i]--;
            }
        }
        /// <summary>How far along the next house or road is, from 0 to 1.</summary>
        internal float Progress;
        /// <summary>Visits to its houses left before the town replaces one.</summary>
        internal float RebuildIn = 10f;
        /// <summary>The month each cargo was last delivered to the town.</summary>
        internal readonly System.Collections.Generic.Dictionary<string, int> Supplied = new System.Collections.Generic.Dictionary<string, int>();

        /// <summary>By month: passengers made and carried off, mail made and carried off.</summary>
        public MonthLog Figures { get; } = new MonthLog(4);
        public const int PassengersMade = 0, PassengersCarried = 1, MailMade = 2, MailCarried = 3;
        /// <summary>How much its finished houses travel and post, against ordinary ones. Worked out from the map.</summary>
        internal float TravelWeight, MailWeight;

        public Town(string name, TileCoord centre)
        {
            Name = name;
            Centre = centre;
        }

        public string RatingName => NameOfRating(Rating);

        public static string NameOfRating(int rating) =>
            rating <= -400 ? "Appalling" : rating <= -200 ? "Very poor" : rating <= 0 ? "Poor" : rating <= 200 ? "Mediocre"
            : rating <= 400 ? "Good" : rating <= 600 ? "Very good" : rating <= 800 ? "Excellent" : "Outstanding";

        /// <summary>Moves a rating by a step, without carrying it past the limit for that kind of event.</summary>
        internal void ChangeRating(int company, int step, int limit)
        {
            int rating = ratings[company];
            if (step < 0 && rating > limit) ratings[company] = System.Math.Max(limit, rating + step);
            else if (step > 0 && rating < limit) ratings[company] = System.Math.Min(limit, rating + step);
        }

        /// <summary>Drops what the council remembers of a company.</summary>
        internal void Forget(int company)
        {
            ratings[company] = InitialRating;
            statues[company] = false;
            unwanted[company] = 0;
        }

        internal void ResetRatings() => System.Array.Copy(NewRatings(), ratings, ratings.Length);

        private static int[] NewRatings()
        {
            var ratings = new int[Simulation.MaxCompanies];
            for (int i = 0; i < ratings.Length; i++) ratings[i] = InitialRating;
            return ratings;
        }
    }
}
