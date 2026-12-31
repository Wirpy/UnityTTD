using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The underground view, as in Locomotion: the land is only a grid of lines, what stands on
    /// it is seen through, and the tunnels below show along their whole length.
    /// </summary>
    public partial class WorldView
    {
        private const string GroundName = "Ground";
        private const string TunnelName = "Tunnel";
        private static readonly int Grid = Shader.PropertyToID("_Grid");

        private readonly List<TunnelPiece> pieces = new List<TunnelPiece>();

        public bool Underground { get; private set; }

        /// <summary>Whether a point of the world is below the surface of the land.</summary>
        public bool BelowGround(Vector3 point) => GroundHeight(point) - point.y > 0.1f;

        public void ShowUnderground(bool on)
        {
            if (on == Underground) return;
            Underground = on;
            if (on)
            {
                DiscardAll();
                // Bare ground standing in for squares to come would hide the tunnels.
                DropAllRough();
            }
            var map = simulation.Map;
            foreach (var pair in tiles)
            {
                var holder = pair.Value;
                Ghost(holder);
                if (on) DrawTunnels(new TileCoord(pair.Key % map.Width, pair.Key / map.Width), holder);
                else
                {
                    var drawn = holder.Find(TunnelName);
                    while (drawn != null)
                    {
                        drawn.SetParent(null);
                        Destroy(drawn.gameObject);
                        drawn = holder.Find(TunnelName);
                    }
                }
            }
            foreach (var curve in curves.Values) Ghost(curve);
            foreach (var industry in industryShapes.Values) Ghost(industry);
            foreach (var pile in piles.Values) Ghost(pile.Holder);
            // The rough picture under a large map would hide the tunnels.
            var backdrop = transform.Find("Backdrop");
            if (backdrop != null) backdrop.gameObject.SetActive(!on);
            // What was solid before goes back to the way it was chosen to be seen.
            if (!on) Show(see);
        }

        /// <summary>
        /// Makes everything under a holder of things on the surface see-through while looking
        /// underground, and solid again after.
        /// </summary>
        private void Ghost(Transform holder)
        {
            foreach (var renderer in holder.GetComponentsInChildren<Renderer>(true))
            {
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                bool ground = renderer.name == GroundName;
                block.SetFloat(ground ? Grid : Fade, Underground ? 1f : 0f);
                renderer.SetPropertyBlock(block);
                // Land that is not there must not leave the tunnels in its shadow.
                renderer.shadowCastingMode = Underground ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
        }

        /// <summary>Draws the tunnels through a tile, after the surface has been made see-through.</summary>
        private void DrawTunnels(TileCoord tile, Transform holder)
        {
            pieces.Clear();
            simulation.Map.TunnelPiecesAt(tile, pieces);
            if (pieces.Count == 0) return;
            var drawn = new GameObject(TunnelName).transform;
            drawn.SetParent(holder, false);
            var was = parent;
            parent = drawn;
            var at = Centre(tile);
            foreach (var piece in pieces)
            {
                var start = at + Edge(piece.From) + Vector3.up * (piece.FromLevel * LevelHeight);
                var end = at + Edge(piece.To) + Vector3.up * (piece.ToLevel * LevelHeight);
                Deck(start, end, piece.Road, piece.Rail);
                // Where tunnels meet, their walls would stand across each other's way.
                if (Meets(piece)) continue;
                var along = end - start;
                var across = Vector3.Cross(Vector3.up, along.normalized);
                var middle = Vector3.Lerp(start, end, 0.5f);
                // Walls, and one rib over the middle, so that it reads as a tunnel.
                foreach (float side in new[] { -0.4f, 0.4f })
                {
                    Bar(middle + across * side + Vector3.up * 0.04f, along, new Vector3(0.05f, 0.08f, along.magnitude), Stone);
                    Bar(middle + across * side + Vector3.up * 0.17f, along, new Vector3(0.04f, 0.34f, 0.05f), Stone);
                }
                Bar(middle + Vector3.up * 0.34f, along, new Vector3(0.84f, 0.04f, 0.05f), Stone);
            }
            parent = was;
        }

        /// <summary>Whether another of the tile's pieces shares a level with this one, as at a branch.</summary>
        private bool Meets(TunnelPiece piece)
        {
            int sharing = 0;
            foreach (var other in pieces)
            {
                if (Mathf.Min(other.FromLevel, other.ToLevel) <= Mathf.Max(piece.FromLevel, piece.ToLevel)
                    && Mathf.Min(piece.FromLevel, piece.ToLevel) <= Mathf.Max(other.FromLevel, other.ToLevel)) sharing++;
            }
            return sharing > 1;
        }
    }
}
