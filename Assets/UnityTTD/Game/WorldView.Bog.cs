using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Bogs: their ground has water lying in it, drawn by a shader of its own, and reeds stand
    /// about it as upright planes. The reeds are listed and drawn as the trees are (Woods.cs).
    /// </summary>
    public partial class WorldView
    {
        /// <summary>Numbers of the reed clumps among the models, which no sprite has.</summary>
        private const int FirstReeds = -10, ReedKinds = 3;
        private const int MostReeds = 12;

        private static readonly int BogPoolsId = Shader.PropertyToID("_BogPools");
        private static readonly int BogTimeId = Shader.PropertyToID("_BogTime");
        private static readonly int BogSlideId = Shader.PropertyToID("_BogSlide");

        private Shader bogShader;
        private Material reedMaterial;
        private readonly Mesh[] reedMeshes = new Mesh[ReedKinds];

        /// <summary>Gives the bog's ground material its shader, with the pools and the water's picture.</summary>
        private void MakeBog(Material ground)
        {
            if (bogShader != null && ground.shader == bogShader) return;
            if (bogShader == null) bogShader = Resources.Load<Shader>("OpenGFX/Bog");
            if (bogShader == null || !bogShader.isSupported) return;
            ground.shader = bogShader;
            SetBogWater();
        }

        /// <summary>What the bog's water is made of, also from far off: the pools and the game's water.</summary>
        private void SetBogWater()
        {
            Shader.SetGlobalTexture(BogPoolsId, BogPools.Picture());
            var water = models?.Ground("water", groundTemplate);
            if (water != null) Shader.SetGlobalTexture("_BogWaterPicture", water.mainTexture);
        }

        /// <summary>The water in bogs moves with the rest of the water, and stops with it.</summary>
        private void MoveBogWater()
        {
            var water = models?.Water;
            var slide = water != null ? water.mainTextureOffset : Vector2.zero;
            Shader.SetGlobalVector(BogSlideId, new Vector4(slide.x, slide.y, 0f, 0f));
            Shader.SetGlobalFloat(BogTimeId, Still ? 0f : Time.time);
        }

        private bool MakeReeds()
        {
            if (reedMaterial != null) return true;
            var shader = Resources.Load<Shader>("OpenGFX/Reeds");
            var texture = ModAssets.Texture("OpenGFX/reeds");
            if (models == null || shader == null || !shader.isSupported || texture == null) return false;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            reedMaterial = new Material(shader) { mainTexture = texture, enableInstancing = true };
            for (int kind = 0; kind < ReedKinds; kind++)
            {
                reedMeshes[kind] = ReedMesh(kind);
                models.AddRepeated(FirstReeds - kind, reedMeshes[kind], reedMaterial);
            }
            return true;
        }

        /// <summary>Three upright planes crossed, each with the same clump on it.</summary>
        private static Mesh ReedMesh(int kind)
        {
            const float half = 0.065f, high = 0.17f;
            var corners = new Vector3[12];
            var uv = new Vector2[12];
            var triangles = new int[18];
            float left = kind / (float)ReedKinds, right = (kind + 1) / (float)ReedKinds;
            for (int plane = 0; plane < 3; plane++)
            {
                var out_ = Quaternion.Euler(0f, plane * 60f, 0f) * Vector3.right;
                // A little off the middle, so that the clump has some depth.
                var off = Quaternion.Euler(0f, plane * 60f, 0f) * Vector3.forward * 0.02f;
                int first = plane * 4;
                corners[first] = off - out_ * half;
                corners[first + 1] = off - out_ * half + Vector3.up * high;
                corners[first + 2] = off + out_ * half + Vector3.up * high;
                corners[first + 3] = off + out_ * half;
                uv[first] = new Vector2(left, 0f);
                uv[first + 1] = new Vector2(left, 1f);
                uv[first + 2] = new Vector2(right, 1f);
                uv[first + 3] = new Vector2(right, 0f);
                var face = new[] { 0, 1, 2, 0, 2, 3 };
                for (int i = 0; i < 6; i++) triangles[plane * 6 + i] = first + face[i];
            }
            var mesh = new Mesh { name = "Reeds", vertices = corners, uv = uv, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Lists a bog tile's reeds: thick along the shores of its pools, in the shallows and just
        /// above, and a few tufts elsewhere.
        /// </summary>
        private void PlantReeds(TileCoord tile)
        {
            if (!SystemInfo.supportsInstancing || !MakeReeds()) return;
            var trees = new System.Collections.Generic.List<PlantedTree>(MostReeds);
            const int across = 5;
            // Taken in a jumbled order, so that the limit does not leave one side of the tile bare.
            for (int n = 0; n < across * across && trees.Count < MostReeds; n++)
            {
                int i = n * 7 % (across * across);
                int mix = Mix(tile.X, tile.Y, 200 + i);
                float u = (i % across + (mix & 255) / 255f) / across;
                float v = (i / across + (mix >> 8 & 255) / 255f) / across;
                float x = tile.X + u, y = tile.Y + v;
                float shore = BogPools.Shore(x, y, WildGround.Reach(simulation.Map, tile, u, v));
                int chance = Mix(tile.X, tile.Y, 240 + i) % 100;
                bool atShore = shore > -0.22f && shore < 0.06f;
                if (atShore ? chance >= 70 : shore >= -0.22f || chance >= 4) continue;
                var spot = new Vector3(x, HeightOn(tile, x, y), y);
                float size = 0.7f + Mix(tile.X, tile.Y, 270 + i) % 100 / 250f;
                trees.Add(new PlantedTree
                {
                    Model = FirstReeds - Mix(tile.X, tile.Y, 300 + i) % ReedKinds,
                    Place = Matrix4x4.TRS(spot, Quaternion.Euler(0f, mix >> 4 & 127, 0f), Vector3.one * size),
                });
            }
            if (trees.Count > 0) List(tile, trees.ToArray());
        }

        private void DestroyBog()
        {
            foreach (var mesh in reedMeshes)
            {
                if (mesh != null) Destroy(mesh);
            }
            if (reedMaterial != null) Destroy(reedMaterial);
        }
    }
}
