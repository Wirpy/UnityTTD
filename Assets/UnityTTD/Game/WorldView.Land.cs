using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The company's own land, its headquarters and its colour.</summary>
    public partial class WorldView
    {
        /// <summary>The model numbers of the headquarters, one for each size.</summary>
        private const int HeadquartersModel = 2603;

        /// <summary>In the order of <see cref="CompanyColour"/>.</summary>
        public static readonly Color[] CompanyColours =
        {
            new Color(0.16f, 0.28f, 0.62f), new Color(0.55f, 0.72f, 0.55f), new Color(0.86f, 0.45f, 0.6f), new Color(0.93f, 0.8f, 0.15f),
            new Color(0.78f, 0.12f, 0.1f), new Color(0.35f, 0.65f, 0.85f), new Color(0.3f, 0.62f, 0.22f), new Color(0.1f, 0.38f, 0.18f),
            new Color(0.15f, 0.45f, 0.85f), new Color(0.88f, 0.8f, 0.58f), new Color(0.58f, 0.45f, 0.7f), new Color(0.42f, 0.18f, 0.55f),
            new Color(0.92f, 0.5f, 0.1f), new Color(0.48f, 0.3f, 0.16f), new Color(0.5f, 0.5f, 0.52f), new Color(0.92f, 0.92f, 0.9f),
        };

        private Color CompanyShade => CompanyColours[(int)simulation.Company.Colour];

        /// <summary>Tells the shader of the painted models what colour their liveries are.</summary>
        public void ShowCompanyColour() => Shader.SetGlobalColor("_CompanyColour", CompanyShade);

        /// <summary>Drawn at its true height, after the rest of a tile.</summary>
        private void DrawLand(TileCoord tile)
        {
            var map = simulation.Map;
            if (map[tile] == TileType.OwnedLand)
            {
                // A post in each corner.
                for (int i = 0; i < 4; i++)
                {
                    float x = tile.X + (i % 2 == 0 ? 0.08f : 0.92f), z = tile.Y + (i < 2 ? 0.08f : 0.92f);
                    var foot = OnGround(new Vector3(x, 0f, z));
                    Shape(PrimitiveType.Cube, foot + Vector3.up * 0.07f, new Vector3(0.05f, 0.14f, 0.05f), CompanyShade);
                }
                return;
            }

            var corner = simulation.Company.Headquarters;
            if (!corner.HasValue || !corner.Value.Equals(tile)) return;
            // The middle of the four tiles.
            var middle = new Vector3(tile.X + 1f, map.TileHeight(tile) * LevelHeight, tile.Y + 1f);
            int level = simulation.Company.HeadquartersLevel;
            if (models != null && models.Has(HeadquartersModel + level))
            {
                models.Add(HeadquartersModel + level, parent, middle);
                return;
            }

            float height = 0.45f + level * 0.3f, width = 1.1f + level * 0.15f;
            Shape(PrimitiveType.Cube, middle + Vector3.up * (height / 2f), new Vector3(width, height, width * 0.8f), new Color(0.82f, 0.79f, 0.72f));
            Shape(PrimitiveType.Cube, middle + Vector3.up * (height + 0.05f), new Vector3(width + 0.1f, 0.1f, width * 0.8f + 0.1f), CompanyShade);
            var pole = middle + new Vector3(0.75f, 0f, -0.7f);
            Shape(PrimitiveType.Cylinder, pole + Vector3.up * 0.45f, new Vector3(0.05f, 0.45f, 0.05f), Color.gray);
            Shape(PrimitiveType.Cube, pole + new Vector3(0.14f, 0.82f, 0f), new Vector3(0.26f, 0.16f, 0.02f), CompanyShade);
        }
    }
}
