using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Draws smoke, sparks and explosions: OpenGFX's sprite for each cloud's frame, standing
    /// upright towards the camera. What appears where is decided by <see cref="EffectWatcher"/>.
    /// </summary>
    public partial class WorldView
    {
        /// <summary>Sprite pixels in one tile length, and one pixel up, as in tools/models/kit.py.</summary>
        private const float PixelsPerUnit = 45.25f, PixelUp = 1.1547f / PixelsPerUnit;

        private EffectWatcher effects;
        private Material effectMaterial;
        private Dictionary<string, SpriteRect> effectSprites;
        private readonly Dictionary<string, Mesh> effectMeshes = new Dictionary<string, Mesh>();
        private readonly List<(Transform shape, MeshFilter filter, MeshRenderer renderer)> effectShapes =
            new List<(Transform, MeshFilter, MeshRenderer)>();

        /// <summary>Set from the player's options.</summary>
        public bool ShowEffects = true;

        private void LoadEffects()
        {
            var list = Resources.Load<TextAsset>("OpenGFX/effects");
            var shader = Resources.Load<Shader>("OpenGFX/Billboard");
            var sheet = ModAssets.Texture("OpenGFX/effects");
            if (list == null || shader == null || sheet == null) return;
            sheet.filterMode = FilterMode.Point;
            sheet.wrapMode = TextureWrapMode.Clamp;
            effectSprites = SpriteList.Parse(list.text);
            effectMaterial = new Material(shader) { mainTexture = sheet };
        }

        /// <summary>An explosion that the simulation knows nothing of, for something the player cleared.</summary>
        public void ClearedAway(TileCoord tile) => effects?.Add(EffectKind.ExplosionSmall, tile.X + 0.5f, tile.Y + 0.5f, 2);

        private void RefreshEffects()
        {
            if (effects == null)
            {
                effects = new EffectWatcher(simulation);
                // On a large map only what is near is worth the trouble.
                if (Streamed) effects.InView = (x, y) => IsDrawn(new TileCoord((int)x, (int)y));
                LoadEffects();
            }
            effects.Update();

            var camera = Camera.main;
            int used = 0;
            if (ShowEffects && effectMaterial != null && camera != null)
            {
                // The shader turns each to whatever camera draws it, such as a vehicle's view. The
                // rotation here only keeps its bounds right for the main one.
                var facing = camera.transform.rotation;
                foreach (var puff in effects.Puffs)
                {
                    int frame = puff.Frame;
                    if (frame < 0) continue;
                    var mesh = EffectMesh(SpriteList.Frame(puff.Kind, frame));
                    if (mesh == null) continue;
                    var at = new Vector3(puff.X, 0f, puff.Y);
                    at.y = (float.IsNaN(puff.Level) ? GroundHeight(at) : puff.Level * LevelHeight) + (puff.Lift + puff.Rise) * PixelUp;
                    var (shape, filter, renderer) = EffectShape(used++);
                    shape.position = at;
                    shape.rotation = facing;
                    filter.sharedMesh = mesh;
                    renderer.enabled = true;
                }
            }
            for (int i = used; i < effectShapes.Count; i++) effectShapes[i].renderer.enabled = false;
        }

        private (Transform, MeshFilter, MeshRenderer) EffectShape(int index)
        {
            if (index < effectShapes.Count) return effectShapes[index];
            var made = new GameObject("Effect");
            made.transform.SetParent(transform, false);
            var filter = made.AddComponent<MeshFilter>();
            var renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = effectMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            effectShapes.Add((made.transform, filter, renderer));
            return effectShapes[index];
        }

        /// <summary>A flat piece with one sprite on it, placed around its spot as OpenGFX places it.</summary>
        private Mesh EffectMesh(string name)
        {
            if (effectMeshes.TryGetValue(name, out var mesh)) return mesh;
            if (!effectSprites.TryGetValue(name, out var sprite)) return null;
            var sheet = effectMaterial.mainTexture;
            float left = sprite.OffsetX / PixelsPerUnit, right = (sprite.OffsetX + sprite.Width) / PixelsPerUnit;
            float top = -sprite.OffsetY / PixelsPerUnit, bottom = -(sprite.OffsetY + sprite.Height) / PixelsPerUnit;
            float u0 = sprite.X / (float)sheet.width, u1 = (sprite.X + sprite.Width) / (float)sheet.width;
            float v1 = 1f - sprite.Y / (float)sheet.height, v0 = 1f - (sprite.Y + sprite.Height) / (float)sheet.height;
            mesh = new Mesh
            {
                vertices = new[] { new Vector3(left, bottom), new Vector3(left, top), new Vector3(right, top), new Vector3(right, bottom) },
                uv = new[] { new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            mesh.RecalculateBounds();
            effectMeshes.Add(name, mesh);
            return mesh;
        }

        private void DestroyEffects()
        {
            foreach (var mesh in effectMeshes.Values) Destroy(mesh);
            if (effectMaterial != null) Destroy(effectMaterial);
        }
    }
}
