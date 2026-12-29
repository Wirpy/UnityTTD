namespace UnityTTD.Core
{
    /// <summary>
    /// What one tile of a house or large building is like: who lives there, how much mail they
    /// send, and how much goods and mail the tile accepts, in eighths of what a station needs.
    /// </summary>
    public sealed class HouseType
    {
        /// <summary>The OpenTTD sprite number of the model drawn for it.</summary>
        public readonly int Model;
        public readonly int Population;
        /// <summary>Mail sent, against an ordinary house's 1.</summary>
        public readonly float Mail;
        public readonly int AcceptsMail;
        public readonly int AcceptsGoods;
        /// <summary>What pulling it down costs, against a small house's 100.</summary>
        public int RemovalCost { get; private set; } = 100;
        /// <summary>How much its council minds, against a small house's 100.</summary>
        public int RemovalRating { get; private set; } = 100;

        private static HouseType[] Removed(int cost, int rating, params HouseType[] types)
        {
            foreach (var type in types)
            {
                type.RemovalCost = cost;
                type.RemovalRating = rating;
            }
            return types;
        }
        /// <summary>The first and last year it is built in.</summary>
        public int FromYear { get; private set; }
        public int UntilYear { get; private set; } = int.MaxValue;

        public bool BuiltIn(int year) => year >= FromYear && year <= UntilYear;

        /// <summary>The population of the house that travels exactly as much as the settings say.</summary>
        public const int UsualPopulation = 30;

        private HouseType(int model, int population, float mail, int acceptsMail, int acceptsGoods)
        {
            Model = model;
            Population = population;
            Mail = mail;
            AcceptsMail = acceptsMail;
            AcceptsGoods = acceptsGoods;
        }

        private static HouseType[] Each(int population, float mail, int acceptsMail, int acceptsGoods, params int[] models) =>
            System.Array.ConvertAll(models, m => new HouseType(m, population, mail, acceptsMail, acceptsGoods));

        private static HouseType[] Between(int from, int until, HouseType[] types)
        {
            foreach (var type in types)
            {
                type.FromYear = from;
                type.UntilYear = until;
            }
            return types;
        }

        private static HouseType[] Join(params HouseType[][] groups)
        {
            var all = new System.Collections.Generic.List<HouseType>();
            foreach (var group in groups) all.AddRange(group);
            return all.ToArray();
        }

        // The years are those in which OpenTTD builds the house each model is drawn after.

        /// <summary>Cottages and small houses, out at the edge of a town.</summary>
        public static readonly HouseType[] Small = Join(
            Each(14, 0.6f, 2, 0, 1446),
            Between(0, 1951, Each(14, 0.6f, 2, 0, 1488, 1490, 1492, 1494)),
            Between(0, 1952, Each(14, 0.6f, 2, 0, 1496)),
            Between(1931, int.MaxValue, Each(14, 0.6f, 2, 0, 1500)),
            Each(14, 0.6f, 2, 0, 1506),
            Between(1931, int.MaxValue, Each(14, 0.6f, 2, 0, 1512, 1518)),
            Between(0, 1960, Each(14, 0.6f, 2, 0, 1567, 1569)),
            Between(1931, int.MaxValue, Each(14, 0.6f, 2, 0, 1575)));

        /// <summary>Flats, shops and offices of a few floors.</summary>
        public static readonly HouseType[] Middle = Removed(200, 200, Join(
            Between(1963, int.MaxValue, Each(40, 1.2f, 3, 2, 1423, 1425)),
            Between(1951, int.MaxValue, Each(40, 1.2f, 3, 2, 1460)),
            Between(1930, 1960, Each(40, 1.2f, 3, 2, 1463, 1466, 1469)),
            Between(1983, int.MaxValue, Each(40, 1.2f, 3, 2, 1475)),
            Between(1985, int.MaxValue, Each(40, 1.2f, 3, 2, 1478)),
            Between(1935, int.MaxValue, Each(40, 1.2f, 3, 2, 1523, 1529)),
            Between(0, 1955, Each(40, 1.2f, 3, 2, 1537, 1539))));

        /// <summary>The tall buildings of the middle of a town. None stand before 1963.</summary>
        public static readonly HouseType[] Tall = Removed(320, 350, Join(
            Between(1975, int.MaxValue, Each(90, 2.5f, 5, 4, 1442)),
            Between(1963, int.MaxValue, Each(90, 2.5f, 5, 4, 1535)),
            Between(1973, int.MaxValue, Each(90, 2.5f, 5, 4, 1545)),
            Between(1963, int.MaxValue, Each(90, 2.5f, 5, 4, 1551))));

        public static readonly HouseType Church = Removed(250, 400, new HouseType(1436, 4, 0.2f, 1, 0))[0];
        public static readonly HouseType Theatre = Removed(250, 250, new HouseType(1553, 30, 1f, 3, 2))[0];
        public static readonly HouseType Hotel = Removed(320, 300, new HouseType(1450, 60, 1.5f, 4, 2))[0];
        public static readonly HouseType Stadium = Removed(400, 500, new HouseType(1483, 10, 0.3f, 2, 2))[0];
        public static readonly HouseType Mall = Removed(400, 400, new HouseType(4406, 20, 1f, 3, 6))[0];
    }
}
