using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace UnityTTD.Game
{
    /// <summary>
    /// The 3D models, looked up by OpenTTD sprite number: those made by tools/models/build.py,
    /// and for any number that has none, the one cut from OpenGFX's sprites by
    /// tools/gfx/meshes.py. A model stands on the ground at its own middle, facing north.
    /// </summary>
    public class Models
    {
        private class Model
        {
            public int Texture;
            public Vector3[] Corners;
            public Vector2[] Uvs;

            /// <summary>For the painted models, which texture on the sheet each corner uses.</summary>
            public Vector2[] Cells;
            public int[] Triangles;
            public Mesh Mesh;
            /// <summary>For shapes made by the game itself, which bring their own material.</summary>
            public Material Own;
        }

        private static readonly string[] Textures = { "atlas0", "atlas1", "houses", "palette" };

        /// <summary>Textures along a side of the painted models' sheet, as in tools/models/build.py.</summary>
        private const int PaintedCells = 32;

        private readonly Dictionary<int, Model> models = new Dictionary<int, Model>();
        private readonly Dictionary<string, Material> grounds = new Dictionary<string, Material>();
        // One for each texture, and last the painted models' own.
        private readonly Material[] materials = new Material[Textures.Length + 1];

        /// <summary>Null if the graphics are missing, so that plain shapes can be drawn instead.</summary>
        public static Models Load()
        {
            var file = Resources.Load<TextAsset>("OpenGFX/models");
            var shader = Resources.Load<Shader>("OpenGFX/Cutout");
            if (file == null || shader == null) return null;

            var loaded = new Models();
            for (int i = 0; i < Textures.Length; i++)
            {
                var texture = ModAssets.Texture("OpenGFX/" + Textures[i]);
                if (texture == null) return null;
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                loaded.materials[i] = new Material(shader) { mainTexture = texture };
            }
            loaded.Read(file.bytes);
            loaded.LoadPainted();
            return loaded;
        }

        /// <summary>Puts the painted models in place of the older ones with the same numbers.</summary>
        private void LoadPainted()
        {
            var file = Resources.Load<TextAsset>("Models/models");
            var shader = Resources.Load<Shader>("Models/Painted");
            var sheet = ModAssets.Texture("Models/textures");
            var averages = ModAssets.Texture("Models/averages");
            if (file == null || shader == null || !shader.isSupported || sheet == null || averages == null) return;

            foreach (var texture in new[] { sheet, averages })
            {
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
            }
            var material = new Material(shader) { mainTexture = sheet, enableInstancing = true };
            material.SetTexture("_Averages", averages);
            materials[Textures.Length] = material;

            using (var reader = new BinaryReader(new MemoryStream(file.bytes)))
            {
                reader.ReadBytes(4);
                int count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    int number = reader.ReadInt32();
                    models[number] = ReadPainted(reader);
                    models.Remove(WorldView.Ironwork + number); // the new pieces have their own
                }
            }
        }

        private static Model ReadPainted(BinaryReader reader)
        {
            var corners = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cells = new List<Vector2>();
            var triangles = new List<int>();
            int faces = reader.ReadInt32();
            for (int face = 0; face < faces; face++)
            {
                int count = reader.ReadByte(), texture = reader.ReadUInt16(), first = corners.Count;
                var cell = new Vector2(texture % PaintedCells, texture / PaintedCells);
                for (int c = 0; c < count; c++)
                {
                    float x = reader.ReadInt16() / 4096f, y = reader.ReadInt16() / 4096f, z = reader.ReadInt16() / 4096f;
                    corners.Add(new Vector3(x, y, z));
                    float u = reader.ReadInt16() / 1024f, v = reader.ReadInt16() / 1024f;
                    uvs.Add(new Vector2(u, v));
                    cells.Add(cell);
                    if (c < 2) continue;
                    triangles.Add(first);
                    triangles.Add(first + c - 1);
                    triangles.Add(first + c);
                }
            }
            return new Model
            {
                Texture = Textures.Length,
                Corners = corners.ToArray(),
                Uvs = uvs.ToArray(),
                Cells = cells.ToArray(),
                Triangles = triangles.ToArray(),
            };
        }

        private void Read(byte[] bytes)
        {
            using (var reader = new BinaryReader(new MemoryStream(bytes)))
            {
                reader.ReadBytes(4);
                int count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    int number = reader.ReadInt32();
                    var model = new Model { Texture = reader.ReadByte() };
                    int perFace = reader.ReadByte();
                    int corners = reader.ReadInt32();
                    model.Corners = new Vector3[corners];
                    model.Uvs = new Vector2[corners];
                    for (int c = 0; c < corners; c++)
                    {
                        float x = reader.ReadInt16() / 1024f, y = reader.ReadInt16() / 1024f, z = reader.ReadInt16() / 1024f;
                        model.Corners[c] = new Vector3(x, y, z);
                        model.Uvs[c] = new Vector2(reader.ReadUInt16() / 65535f, reader.ReadUInt16() / 65535f);
                    }

                    var triangles = new List<int>();
                    for (int face = 0; face < corners; face += perFace)
                    {
                        for (int c = 1; c + 1 < perFace; c++)
                        {
                            triangles.Add(face);
                            triangles.Add(face + c);
                            triangles.Add(face + c + 1);
                        }
                    }
                    model.Triangles = triangles.ToArray();
                    models[number] = model;
                }
            }
        }

        /// <summary>A material for flat ground, "grass" or "water", made like <paramref name="plain"/>.</summary>
        public Material Ground(string name, Material plain)
        {
            if (grounds.TryGetValue(name, out var material)) return material;
            var texture = ModAssets.Texture("OpenGFX/" + name);
            if (texture != null)
            {
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                material = new Material(plain) { color = Color.white, mainTexture = texture, enableInstancing = true };
                // A sheet of many tiles says so, for the underground view to draw the edges of each.
                if (texture.width >= WildGround.Across * 32) material.SetFloat("_Tiles", WildGround.Across);
            }
            grounds.Add(name, material);
            return material;
        }

        /// <summary>Null until some water has been drawn.</summary>
        public Material Water => grounds.TryGetValue("water", out var found) ? found : null;

        public bool Has(int number) => models.ContainsKey(number);

        /// <summary>Whether the graphics card can draw many of a model at once: the painted ones can.</summary>
        public bool CanRepeat(int number) =>
            SystemInfo.supportsInstancing && models.TryGetValue(number, out var model) && MaterialOf(model).enableInstancing;

        /// <summary>A shape made by the game, to be drawn many at once. Whoever made it destroys it.</summary>
        public void AddRepeated(int number, Mesh mesh, Material material) =>
            models[number] = new Model { Mesh = mesh, Own = material };

        private Material MaterialOf(Model model) => model.Own != null ? model.Own : materials[model.Texture];

        public void ToRepeat(int number, out Mesh mesh, out Material material)
        {
            var model = models[number];
            mesh = MeshOf(model);
            material = MaterialOf(model);
        }

        /// <summary>Puts a copy of a model under <paramref name="parent"/>, at a place measured from it.</summary>
        public Transform Add(int number, Transform parent, Vector3 offset)
        {
            var model = models[number];
            var shape = new GameObject("Model");
            shape.AddComponent<MeshFilter>().sharedMesh = MeshOf(model);
            shape.AddComponent<MeshRenderer>().sharedMaterial = materials[model.Texture];
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = offset;
            return shape.transform;
        }

        /// <summary>Gives a copy made by <see cref="Add"/> another shape painted with the same material.</summary>
        public void Change(Transform shape, int number)
        {
            var filter = shape.GetComponent<MeshFilter>();
            var mesh = MeshOf(models[number]);
            if (filter.sharedMesh != mesh) filter.sharedMesh = mesh;
        }

        private static Mesh MeshOf(Model model)
        {
            if (model.Mesh == null)
            {
                model.Mesh = new Mesh { vertices = model.Corners, uv = model.Uvs, triangles = model.Triangles };
                model.Mesh.RecalculateBounds();
                if (model.Cells != null)
                {
                    model.Mesh.uv2 = model.Cells;
                    model.Mesh.RecalculateNormals(); // no corners are shared, so every face stays flat
                }
            }
            return model.Mesh;
        }

        public void Destroy()
        {
            foreach (var model in models.Values)
            {
                if (model.Mesh != null && model.Own == null) Object.Destroy(model.Mesh);
            }
            foreach (var material in materials)
            {
                if (material != null) Object.Destroy(material);
            }
            foreach (var material in grounds.Values)
            {
                if (material != null) Object.Destroy(material);
            }
        }
    }
}
