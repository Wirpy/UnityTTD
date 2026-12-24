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

        /// <summary>Cottages and small houses, out at the edge of a town.</summary>
        public static readonly HouseType[] Small =
            Each(14, 0.6f, 2, 0, 1446, 1488, 1490, 1492, 1494, 1496, 1500, 1506, 1512, 1518, 1567, 1569, 1575);

        /// <summary>Flats, shops and offices of a few floors.</summary>
        public static readonly HouseType[] Middle = Each(40, 1.2f, 3, 2, 1423, 1425, 1460, 1463, 1466, 1469, 1475, 1478, 1523, 1529, 1537, 1539);

        /// <summary>The tall buildings of the middle of a town.</summary>
        public static readonly HouseType[] Tall = Each(90, 2.5f, 5, 4, 1442, 1535, 1545, 1551);

        public static readonly HouseType Church = new HouseType(1436, 4, 0.2f, 1, 0);
        public static readonly HouseType Theatre = new HouseType(1553, 30, 1f, 3, 2);
        public static readonly HouseType Hotel = new HouseType(1450, 60, 1.5f, 4, 2);
        public static readonly HouseType Stadium = new HouseType(1483, 10, 0.3f, 2, 2);
        public static readonly HouseType Mall = new HouseType(4406, 20, 1f, 3, 6);
    }
}
