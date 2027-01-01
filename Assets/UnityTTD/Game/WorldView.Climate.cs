using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The colours and plants of the climates, in plain shapes.</summary>
    public partial class WorldView
    {
        private bool Toyland => simulation.Settings.climate == "toyland";

        private bool PlainGrass(TileCoord tile) => !Toyland && simulation.ZoneAt(tile) == Zone.Normal && simulation.Map.CoverAt(tile) == GroundCover.None;

        /// <summary>The picture laid on a tile's ground, or null for plain colour.</summary>
        private string GroundPicture(TileCoord tile)
        {
            if (PlainGrass(tile)) return "grass";
            if (Toyland || simulation.Map[tile] != TileType.Grass || simulation.ZoneAt(tile) != Zone.Normal) return null;
            switch (simulation.Map.CoverAt(tile))
            {
                case GroundCover.Rough: return "rough";
                case GroundCover.Rocks: return "rocks";
                case GroundCover.Crag: return "crag";
                case GroundCover.Bog: return "bog";
                case GroundCover.Heath: return "heath";
                case GroundCover.Field: return "field1";
                case GroundCover.FieldTwo: return "field2";
                case GroundCover.FieldThree: return "field3";
                case GroundCover.FieldFour: return "field4";
                default: return null;
            }
        }

        /// <summary>Whether its picture is a sheet that WildGround reads.</summary>
        private static bool IsWild(GroundCover cover) => cover >= GroundCover.Crag;

        private Color ClimateGround(TileCoord tile)
        {
            bool light = (tile.X + tile.Y) % 2 == 0;
            var cover = simulation.Map.CoverAt(tile);
            // Snow and sand lie over bare rock.
            if (cover != GroundCover.None && !(IsWild(cover) && simulation.ZoneAt(tile) != Zone.Normal)) return CoverColour(cover, light);
            switch (simulation.ZoneAt(tile))
            {
                case Zone.Snow: return light ? new Color(0.93f, 0.95f, 0.98f) : new Color(0.89f, 0.92f, 0.96f);
                case Zone.Desert: return light ? new Color(0.86f, 0.74f, 0.46f) : new Color(0.83f, 0.71f, 0.44f);
            }
            if (Toyland) return light ? new Color(0.55f, 0.82f, 0.45f) : new Color(0.62f, 0.86f, 0.5f);
            return light ? new Color(0.36f, 0.6f, 0.27f) : new Color(0.34f, 0.57f, 0.25f);
        }

        /// <summary>Firs in the snow, cactus in the desert and lollipops in Toyland. False elsewhere.</summary>
        private bool DrawClimateTrees(TileCoord tile, Vector3 at)
        {
            var zone = simulation.ZoneAt(tile);
            if (zone == Zone.Normal && !Toyland) return false;
            int count = zone == Zone.Desert ? 1 : 3;
            for (int i = 0; i < count; i++)
            {
                var spot = at + TreeSpot(tile, i);
                if (zone == Zone.Snow)
                {
                    Shape(PrimitiveType.Sphere, spot + Vector3.up * 0.22f, new Vector3(0.22f, 0.45f, 0.22f), new Color(0.18f, 0.34f, 0.3f));
                    Shape(PrimitiveType.Sphere, spot + Vector3.up * 0.42f, new Vector3(0.1f, 0.14f, 0.1f), Color.white);
                }
                else if (zone == Zone.Desert)
                {
                    var green = new Color(0.3f, 0.5f, 0.25f);
                    Shape(PrimitiveType.Cylinder, spot + Vector3.up * 0.2f, new Vector3(0.08f, 0.2f, 0.08f), green);
                    Shape(PrimitiveType.Cube, spot + new Vector3(0.07f, 0.24f, 0f), new Vector3(0.14f, 0.05f, 0.05f), green);
                    Shape(PrimitiveType.Cylinder, spot + new Vector3(0.12f, 0.3f, 0f), new Vector3(0.05f, 0.08f, 0.05f), green);
                }
                else
                {
                    var sweet = Color.HSVToRGB(Mix(tile.X, tile.Y, 30 + i) % 100 / 100f, 0.55f, 1f);
                    Shape(PrimitiveType.Cylinder, spot + Vector3.up * 0.17f, new Vector3(0.04f, 0.17f, 0.04f), Color.white);
                    Shape(PrimitiveType.Sphere, spot + Vector3.up * 0.42f, new Vector3(0.24f, 0.24f, 0.12f), sweet);
                }
            }
            return true;
        }
    }
}
