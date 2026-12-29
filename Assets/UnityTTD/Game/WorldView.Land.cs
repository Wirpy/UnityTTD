using System.Collections.Generic;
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

        /// <summary>The colour each vehicle was last given.</summary>
        private readonly Dictionary<Transform, (CompanyColour, CompanyColour)> tinted = new Dictionary<Transform, (CompanyColour, CompanyColour)>();
        private MaterialPropertyBlock livery;

        private Color Shade(int company) => CompanyColours[(int)simulation.Companies[Mathf.Max(0, company)].Colour];

        /// <summary>
        /// The colour of liveries in the painted models that belong to no vehicle, such as
        /// stations: the player's own.
        /// </summary>
        public void ShowCompanyColour(CompanyColour own, CompanyColour trim)
        {
            Shader.SetGlobalColor("_CompanyColour", CompanyColours[(int)own]);
            Shader.SetGlobalColor("_CompanyColour2", CompanyColours[(int)trim]);
        }

        /// <summary>Paints each vehicle in its own company's colour for its kind.</summary>
        private void TintVehicles()
        {
            for (int i = 0; i < buses.Count; i++) Tint(buses[i], simulation.Buses[i]);
            for (int i = 0; i < trucks.Count; i++) Tint(trucks[i], simulation.Trucks[i]);
            foreach (var pair in trams) Tint(pair.Value, pair.Key);
            foreach (var pair in ships) Tint(pair.Value, pair.Key);
            foreach (var pair in planes) Tint(pair.Value, pair.Key);
            foreach (var pair in trains)
            {
                foreach (var car in pair.Value) Tint(car, pair.Key);
            }
        }

        private void Tint(Transform shape, IVehicle vehicle)
        {
            var colours = simulation.ColoursOf(vehicle);
            if (tinted.TryGetValue(shape, out var had) && had == colours) return;
            tinted[shape] = colours;
            if (livery == null) livery = new MaterialPropertyBlock();
            livery.SetColor("_CompanyColour", CompanyColours[(int)colours.First]);
            livery.SetColor("_CompanyColour2", CompanyColours[(int)colours.Second]);
            foreach (var renderer in shape.GetComponentsInChildren<Renderer>(true)) renderer.SetPropertyBlock(livery);
        }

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
                    Shape(PrimitiveType.Cube, foot + Vector3.up * 0.07f, new Vector3(0.05f, 0.14f, 0.05f), Shade(map.OwnerAt(tile)));
                }
                return;
            }

            if (map[tile] != TileType.Headquarters || map.OwnerAt(tile) < 0) return;
            var company = simulation.Companies[map.OwnerAt(tile)];
            var corner = company.Headquarters;
            if (!corner.HasValue || !corner.Value.Equals(tile)) return;
            // The middle of the four tiles.
            var middle = new Vector3(tile.X + 1f, map.TileHeight(tile) * LevelHeight, tile.Y + 1f);
            int before = parent.childCount;
            int level = company.HeadquartersLevel;
            if (models != null && models.Has(HeadquartersModel + level))
            {
                models.Add(HeadquartersModel + level, parent, middle);
                return;
            }

            float height = 0.45f + level * 0.3f, width = 1.1f + level * 0.15f;
            Shape(PrimitiveType.Cube, middle + Vector3.up * (height / 2f), new Vector3(width, height, width * 0.8f), new Color(0.82f, 0.79f, 0.72f));
            Shape(PrimitiveType.Cube, middle + Vector3.up * (height + 0.05f), new Vector3(width + 0.1f, 0.1f, width * 0.8f + 0.1f), Shade(company.Id));
            var pole = middle + new Vector3(0.75f, 0f, -0.7f);
            Shape(PrimitiveType.Cylinder, pole + Vector3.up * 0.45f, new Vector3(0.05f, 0.45f, 0.05f), Color.gray);
            Shape(PrimitiveType.Cube, pole + new Vector3(0.14f, 0.82f, 0f), new Vector3(0.26f, 0.16f, 0.02f), Shade(company.Id));
            Mark(parent, before, SeeKind.Buildings);
        }
    }
}
