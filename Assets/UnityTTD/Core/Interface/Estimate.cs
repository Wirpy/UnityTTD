namespace UnityTTD.Core
{
    /// <summary>What a command would cost, or why it would be refused.</summary>
    public readonly struct Estimate
    {
        public string Error { get; }
        public double Cost { get; }
        public bool Ok => Error == null;

        /// <summary>The tile in the way, if the refusal names one.</summary>
        public TileCoord? At { get; }

        public Estimate(string error, double cost, TileCoord? at = null)
        {
            At = at;
            Error = error;
            Cost = cost;
        }

        /// <summary>
        /// Tries a command on a copy of the game, so that the real one is not touched. The copy
        /// is given all the money it needs: the price is wanted even when it cannot be paid.
        /// </summary>
        public static Estimate Of(Simulation game, Command command, int company) => Try(game.Copy(), command, company);

        /// <summary>Tries a command on a game that is only there for it.</summary>
        public static Estimate Try(Simulation copy, Command command, int company)
        {
            if (company < 0 || company >= copy.Companies.Count) return new Estimate("There is no such company.", 0);
            var payer = copy.Companies[company];
            payer.Earn(1e12, FinanceCategory.Other);
            double before = payer.Money;
            command.Company = company;
            var result = copy.Execute(command);
            return new Estimate(result.Error, before - payer.Money, result.At);
        }
    }
}
