using System;

namespace UnityTTD.Core
{
    /// <summary>A locomotive that can be bought. The list is in settings.json.</summary>
    [Serializable]
    public class EngineType
    {
        public string name;
        /// <summary>First year it can be bought.</summary>
        public int year;
        public int price;
        public int runningCostPerYear;
        public float tilesPerSecond;

        public EngineType()
        {
        }

        public EngineType(string name, int year, int price, int runningCostPerYear, float tilesPerSecond)
        {
            this.name = name;
            this.year = year;
            this.price = price;
            this.runningCostPerYear = runningCostPerYear;
            this.tilesPerSecond = tilesPerSecond;
        }

        /// <summary>OpenTTD's steam and diesel engines for normal track in the temperate climate.</summary>
        public static EngineType[] Defaults() => new[]
        {
            new EngineType("Kirby Paul Tank (Steam)", 1925, 8203, 820, 1.14f),
            new EngineType("Chaney 'Jubilee' (Steam)", 1934, 15234, 1968, 2f),
            new EngineType("Ginzu 'A4' (Steam)", 1935, 22265, 2296, 2.29f),
            new EngineType("SH '8P' (Steam)", 1954, 25781, 2132, 2.57f),
            new EngineType("UU '37' (Diesel)", 1959, 19921, 1828, 2.57f),
            new EngineType("SH/Hendry '25' (Diesel)", 1961, 17578, 1447, 2.29f),
            new EngineType("Floss '47' (Diesel)", 1962, 21093, 2132, 2.86f),
        };
    }
}
