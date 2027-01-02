using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Rocks, rough ground, bogs, heath, farm fields, lighthouses and transmitters.</summary>
    public partial class WorldView
    {
        private const int TransmitterModel = 2601;
        private const int LighthouseModel = 2602;

        private static Color CoverColour(GroundCover cover, bool light)
        {
            Color colour;
            switch (cover)
            {
                case GroundCover.Rough: colour = new Color(0.4f, 0.5f, 0.22f); break;
                case GroundCover.Rocks: colour = new Color(0.45f, 0.45f, 0.36f); break;
                // The averages of their pictures, for where they are seen from far off.
                case GroundCover.Crag: colour = new Color(0.376f, 0.369f, 0.334f); break;
                case GroundCover.Bog: colour = new Color(0.221f, 0.346f, 0.1f); break;
                case GroundCover.Heath: colour = new Color(0.217f, 0.325f, 0.125f); break;
                case GroundCover.Field: colour = new Color(0.41f, 0.36f, 0.25f); break;
                case GroundCover.FieldTwo: colour = new Color(0.33f, 0.23f, 0.17f); break;
                case GroundCover.FieldThree: colour = new Color(0.23f, 0.3f, 0.1f); break;
                default: colour = new Color(0.3f, 0.31f, 0.14f); break;
            }
            return light ? colour : colour * 0.96f;
        }

        /// <summary>What stands on open ground. It is settled on the slope with the rest of the tile.</summary>
        private void DrawCountryside(TileCoord tile, Vector3 at)
        {
            var type = simulation.Map[tile];
            int before = parent.childCount;
            if (type == TileType.Lighthouse) DrawLighthouse(at);
            else if (type == TileType.Transmitter) DrawTransmitter(at);
            Mark(parent, before, SeeKind.Structures);
            if (type != TileType.Grass || simulation.Map.SpanAt(tile) != null) return;

            var cover = simulation.Map.CoverAt(tile);
            if (cover == GroundCover.Bog)
            {
                if (GroundPicture(tile) == "bog") PlantReeds(tile);
            }
            else if (cover == GroundCover.Heath)
            {
                if (GroundPicture(tile) == "heath") PlantHeather(tile);
            }
            else if (cover == GroundCover.Crag)
            {
                // A boulder here and there.
                if (Mix(tile.X, tile.Y, 44) % 9 == 0) DrawCoverModel(tile, at, true, 0.65f);
            }
            else if (cover == GroundCover.Rocks || cover == GroundCover.Rough)
            {
                bool rocks = cover == GroundCover.Rocks;
                // Where the ground has its own picture, rough land needs nothing standing on it.
                if (GroundPicture(tile) != null && models?.Ground(rocks ? "rocks" : "rough", GroundMaterial(Color.white)) != null)
                {
                    if (rocks) DrawCoverModel(tile, at, true, 0.65f);
                    return;
                }
                if (DrawCoverModel(tile, at, rocks)) return;
                var colour = rocks ? new Color(0.55f, 0.55f, 0.53f) : new Color(0.3f, 0.43f, 0.18f);
                for (int i = 0; i < (rocks ? 4 : 5); i++)
                {
                    float size = (rocks ? 0.12f : 0.06f) + Mix(tile.X, tile.Y, 40 + i) % 100 / (rocks ? 800f : 2000f);
                    var spot = new Vector3(Mix(tile.X, tile.Y, 50 + i) % 100 / 130f - 0.38f, size * 0.15f, Mix(tile.X, tile.Y, 60 + i) % 100 / 130f - 0.38f);
                    Shape(PrimitiveType.Sphere, at + spot, new Vector3(size * 1.3f, size * (rocks ? 0.8f : 0.7f), size), colour);
                }
            }
            else if (simulation.Map.IsField(tile))
            {
                // The field's picture has its furrows. Without one, as in the snow, rows of crop or
                // bare earth run one way or the other.
                if (GroundPicture(tile) != null && models?.Ground(GroundPicture(tile), GroundMaterial(Color.white)) != null)
                {
                    DrawFences(tile, at);
                    return;
                }
                var row = CoverColour(cover, true) * 0.78f;
                bool alongX = cover == GroundCover.Field || cover == GroundCover.FieldThree;
                for (int i = 0; i < 4; i++)
                {
                    float off = -0.375f + i * 0.25f;
                    Shape(PrimitiveType.Cube, at + (alongX ? new Vector3(0f, 0.008f, off) : new Vector3(off, 0.008f, 0f)),
                        alongX ? new Vector3(1f, 0.016f, 0.08f) : new Vector3(0.08f, 0.016f, 1f), row);
                }
                DrawFences(tile, at);
            }
        }

        /// <summary>
        /// A fence where a field meets something else. Between two fields only one of them puts it up.
        /// </summary>
        private void DrawFences(TileCoord tile, Vector3 at)
        {
            var map = simulation.Map;
            var wood = new Color(0.42f, 0.3f, 0.18f);
            var cover = map.CoverAt(tile);
            foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
            {
                var next = tile.Offset(dx, dy);
                if (map.Contains(next) && map[next] == TileType.Grass && map.IsField(next)
                    && (map.CoverAt(next) == cover || dx > 0 || dy > 0)) continue;
                var out_ = new Vector3(dx, 0f, dy);
                var along = new Vector3(dy, 0f, dx);
                var middle = at + out_ * 0.47f;
                Bar(middle + Vector3.up * 0.06f, along, new Vector3(0.012f, 0.012f, 1f), wood);
                for (int i = -1; i <= 1; i++)
                    Shape(PrimitiveType.Cube, middle + along * (i * 0.33f) + Vector3.up * 0.04f, new Vector3(0.025f, 0.08f, 0.025f), wood);
            }
        }

        private void DrawLighthouse(Vector3 at)
        {
            if (models != null && models.Has(LighthouseModel))
            {
                models.Add(LighthouseModel, parent, at);
                return;
            }
            Shape(PrimitiveType.Cylinder, at + Vector3.up * 0.4f, new Vector3(0.24f, 0.4f, 0.24f), Color.white);
            Shape(PrimitiveType.Cylinder, at + Vector3.up * 0.86f, new Vector3(0.18f, 0.07f, 0.18f), new Color(0.75f, 0.15f, 0.12f));
        }

        private void DrawTransmitter(Vector3 at)
        {
            if (models != null && models.Has(TransmitterModel))
            {
                models.Add(TransmitterModel, parent, at);
                return;
            }
            Shape(PrimitiveType.Cube, at + Vector3.up * 0.7f, new Vector3(0.08f, 1.4f, 0.08f), Color.gray);
            Shape(PrimitiveType.Sphere, at + Vector3.up * 1.42f, new Vector3(0.1f, 0.1f, 0.1f), new Color(0.8f, 0.1f, 0.1f));
        }
    }
}
