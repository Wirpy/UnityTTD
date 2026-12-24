namespace UnityTTD.Core
{
    /// <summary>
    /// Prices that creep up over the years, and good times and bad, as OpenTTD has them. Both are
    /// off unless the game was started with them.
    /// </summary>
    public partial class Economy
    {
        /// <summary>Inflation runs between these years, as in OpenTTD.</summary>
        public const int FirstYear = 1920;
        public const int LastYear = 2090;

        private readonly GameRandom random;
        /// <summary>Months left of good times; from 0 down to -12 is a recession.</summary>
        private int fluct;

        /// <summary>What a price from 1920 is multiplied by today.</summary>
        public double PriceFactor { get; private set; } = 1;
        /// <summary>The same for what deliveries pay, which rises more slowly.</summary>
        public double PaymentFactor { get; private set; } = 1;
        public bool InRecession => fluct <= 0;

        internal Economy(GameSettings settings)
        {
            random = new GameRandom(unchecked(settings.seed * 127 + 5));
            // The first recession is 14 to 35 years away.
            fluct = 168 + random.Next(256);
            if (!settings.inflation) return;
            for (int year = FirstYear; year < settings.startYear && year < LastYear; year++)
            {
                for (int month = 0; month < 12; month++) Inflate(settings);
            }
        }

        private void Inflate(GameSettings settings)
        {
            // OpenTTD's monthly approximation of this many percent a year.
            double percent = settings.loanInterestPercentPerYear;
            PriceFactor *= 1 + System.Math.Max(0, percent) * 54 / 65536;
            PaymentFactor *= 1 + System.Math.Max(0, percent - 1) * 54 / 65536;
        }

        /// <summary>Moves on a month. Returns news of a recession starting or ending, or null.</summary>
        internal string EndMonth(GameSettings settings, int year)
        {
            if (settings.inflation && year >= FirstYear && year < LastYear) Inflate(settings);
            if (!settings.recessions) return null;

            fluct--;
            if (fluct == 0)
            {
                fluct = -random.Next(4);
                return "A recession has begun.";
            }
            if (fluct <= -12)
            {
                fluct = 312 + random.Next(256);
                return "The recession is over.";
            }
            return null;
        }
    }
}
