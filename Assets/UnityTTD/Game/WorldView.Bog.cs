using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Bogs and heaths. A bog's ground has water lying in it, drawn by a shader of its own, and reeds
    /// stand about it as upright planes; heather stands on a heath the same way. Both are listed and drawn as the trees are (Woods.cs).
    /// </summary>
    public partial class WorldView
    {
        /// <summary>Numbers of the reed clumps among the models, which no sprite has.</summary>
        private const int FirstReeds = -10, FirstHeather = -20, ClumpKinds = 3;
        /// <summary>The most clusters of heather on a tile, and the tufts in one.</summary>
        private const int HeatherClusters = 2, HeatherTufts = 5;
        private const int MostReeds = 12;

        private static readonly int BogPoolsId = Shader.PropertyToID("_BogPools");
        private static readonly int BogTimeId = Shader.PropertyToID("_BogTime");
        private static readonly int BogSlideId = Shader.PropertyToID("_BogSlide");

        private Shader bogShader;
        private readonly Clumps reeds = new Clumps(), heather = new Clumps();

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

        /// <summary>
        /// Clumps of upright planes that share a picture of three kinds side by side, listed among
        /// the models from the first number down.
        /// </summary>
        private sealed class Clumps
        {
            public Material Material;
            public readonly Mesh[] Meshes = new Mesh[ClumpKinds];
        }

        private bool MakeClumps(Clumps clumps, string picture, int first, float half, float high)
        {
            if (clumps.Material != null) return true;
            var shader = Resources.Load<Shader>("OpenGFX/Reeds");
            var texture = ModAssets.Texture("OpenGFX/" + picture);
            if (models == null || shader == null || !shader.isSupported || texture == null) return false;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            clumps.Material = new Material(shader) { mainTexture = texture, enableInstancing = true };
            for (int kind = 0; kind < ClumpKinds; kind++)
            {
                clumps.Meshes[kind] = ClumpMesh(kind, half, high);
                models.AddRepeated(first - kind, clumps.Meshes[kind], clumps.Material);
            }
            return true;
        }

        /// <summary>
        /// Lists a heath tile's heather: clusters of tufts of unlike size, fewer toward its edges.
        /// </summary>
        private void PlantHeather(TileCoord tile)
        {
            if (!SystemInfo.supportsInstancing || !MakeClumps(heather, "heather", FirstHeather, 0.085f, 0.125f)) return;
            var tufts = new System.Collections.Generic.List<PlantedTree>(HeatherClusters * HeatherTufts);
            // None, one or two clusters, so that there are bare stretches between them.
            int clusters = (Mix(tile.X, tile.Y, 400) % 100 + 30) / (100 / HeatherClusters);
            for (int cluster = 0; cluster < Mathf.Min(clusters, HeatherClusters); cluster++)
            {
                int middle = Mix(tile.X, tile.Y, 401 + cluster);
                var centre = new Vector2(0.15f + (middle & 255) / 364f, 0.15f + (middle >> 8 & 255) / 364f);
                for (int i = 0; i < HeatherTufts; i++)
                {
                    int number = 410 + cluster * HeatherTufts + i;
                    int mix = Mix(tile.X, tile.Y, number);
                    // Round the middle, each in its own direction.
                    float turn = (i + (mix & 255) / 255f) * Mathf.PI * 2f / HeatherTufts, out_ = i == 0 ? 0f : 0.07f + (mix >> 8 & 255) / 2000f;
                    float u = Mathf.Clamp01(centre.x + Mathf.Cos(turn) * out_), v = Mathf.Clamp01(centre.y + Mathf.Sin(turn) * out_);
                    if (WildGround.Reach(simulation.Map, tile, u, v) < 0.5f) continue;
                    float x = tile.X + u, y = tile.Y + v;
                    // A little into the ground, so that no corner hangs in the air on a slope.
                    var spot = new Vector3(x, HeightOn(tile, x, y) - 0.012f, y);
                    // The middle one of a cluster stands tallest.
                    float size = (i == 0 ? 1.1f : 0.65f) + Mix(tile.X, tile.Y, number + 40) % 100 / 220f;
                    tufts.Add(new PlantedTree
                    {
                        Model = FirstHeather - Mix(tile.X, tile.Y, 460 + cluster) % ClumpKinds,
                        Place = Matrix4x4.TRS(spot, Quaternion.Euler(0f, mix >> 4 & 127, 0f), Vector3.one * size),
                    });
                }
            }
            if (tufts.Count > 0) List(tile, tufts.ToArray());
        }

        /// <summary>Three upright planes crossed, each with the same clump on it.</summary>
        private static Mesh ClumpMesh(int kind, float half, float high)
        {
            var corners = new Vector3[12];
            var uv = new Vector2[12];
            var triangles = new int[18];
            float left = kind / (float)ClumpKinds, right = (kind + 1) / (float)ClumpKinds;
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
            var mesh = new Mesh { name = "Clump", vertices = corners, uv = uv, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Lists a bog tile's reeds: thick along the shores of its pools, in the shallows and just
        /// above, and a few tufts elsewhere.
        /// </summary>
        private void PlantReeds(TileCoord tile)
        {
            if (!SystemInfo.supportsInstancing || !MakeClumps(reeds, "reeds", FirstReeds, 0.065f, 0.17f)) return;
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
                    Model = FirstReeds - Mix(tile.X, tile.Y, 300 + i) % ClumpKinds,
                    Place = Matrix4x4.TRS(spot, Quaternion.Euler(0f, mix >> 4 & 127, 0f), Vector3.one * size),
                });
            }
            if (trees.Count > 0) List(tile, trees.ToArray());
        }

        private void DestroyBog()
        {
            foreach (var clumps in new[] { reeds, heather })
            {
                foreach (var mesh in clumps.Meshes)
                {
                    if (mesh != null) Destroy(mesh);
                }
                if (clumps.Material != null) Destroy(clumps.Material);
            }
        }
    }
}
