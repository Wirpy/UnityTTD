using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace UnityTTD.Game
{
    /// <summary>
    /// The 3D models built from OpenGFX's sprites by tools/gfx/meshes.py, looked up by
    /// OpenTTD sprite number. A model stands on the ground at its own middle, facing north.
    /// </summary>
    public class Models
    {
        private class Model
        {
            public int Texture;
            public Vector3[] Corners;
            public Vector2[] Uvs;
            public int[] Triangles;
            public Mesh Mesh;
        }

        private static readonly string[] Textures = { "atlas0", "atlas1", "houses", "palette" };

        private readonly Dictionary<int, Model> models = new Dictionary<int, Model>();
        private readonly Dictionary<string, Material> grounds = new Dictionary<string, Material>();
        private readonly Material[] materials = new Material[Textures.Length];

        /// <summary>Null if the graphics are missing, so that plain shapes can be drawn instead.</summary>
        public static Models Load()
        {
            var file = Resources.Load<TextAsset>("OpenGFX/models");
            var shader = Resources.Load<Shader>("OpenGFX/Cutout");
            if (file == null || shader == null) return null;

            var loaded = new Models();
            for (int i = 0; i < Textures.Length; i++)
            {
                var texture = Resources.Load<Texture2D>("OpenGFX/" + Textures[i]);
                if (texture == null) return null;
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                loaded.materials[i] = new Material(shader) { mainTexture = texture };
            }
            loaded.Read(file.bytes);
            return loaded;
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
            var texture = Resources.Load<Texture2D>("OpenGFX/" + name);
            if (texture != null)
            {
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                material = new Material(plain) { color = Color.white, mainTexture = texture, enableInstancing = true };
            }
            grounds.Add(name, material);
            return material;
        }

        public bool Has(int number) => models.ContainsKey(number);

        /// <summary>Puts a copy of a model under <paramref name="parent"/>, at a place measured from it.</summary>
        public Transform Add(int number, Transform parent, Vector3 offset)
        {
            var model = models[number];
            if (model.Mesh == null)
            {
                model.Mesh = new Mesh { vertices = model.Corners, uv = model.Uvs, triangles = model.Triangles };
                model.Mesh.RecalculateBounds();
            }

            var shape = new GameObject("Model");
            shape.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
            shape.AddComponent<MeshRenderer>().sharedMaterial = materials[model.Texture];
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = offset;
            return shape.transform;
        }

        public void Destroy()
        {
            foreach (var model in models.Values)
            {
                if (model.Mesh != null) Object.Destroy(model.Mesh);
            }
            foreach (var material in materials) Object.Destroy(material);
            foreach (var material in grounds.Values)
            {
                if (material != null) Object.Destroy(material);
            }
        }
    }
}
