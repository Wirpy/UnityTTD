using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Choosing a picture from the heightmaps folder on the new game screen.</summary>
    public partial class GameRunner
    {
        private const int LargestHeightmap = 4096;
        private readonly List<string> heightmaps = new List<string>();
        private string heightmapFile;
        private string heightmapProblem = "";

        private static string HeightmapFolder => Path.Combine(Application.persistentDataPath, "heightmaps");

        private void FindHeightmaps()
        {
            heightmaps.Clear();
            heightmapProblem = "";
            try
            {
                Directory.CreateDirectory(HeightmapFolder);
                var files = new List<string>(Directory.GetFiles(HeightmapFolder));
                foreach (var mod in ModFolders())
                {
                    var theirs = Path.Combine(mod, "heightmaps");
                    if (Directory.Exists(theirs)) files.AddRange(Directory.GetFiles(theirs));
                }
                foreach (var path in files)
                {
                    var type = Path.GetExtension(path).ToLowerInvariant();
                    if (type == ".png" || type == ".jpg" || type == ".jpeg") heightmaps.Add(path);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                heightmapProblem = e.Message;
            }
            heightmaps.Sort(StringComparer.OrdinalIgnoreCase);
            if (!heightmaps.Contains(heightmapFile)) heightmapFile = null;
        }

        /// <summary>One button that steps through a random map and each picture found.</summary>
        private void DrawHeightmapChoice()
        {
            var name = heightmapFile == null ? "Random" : Path.GetFileNameWithoutExtension(heightmapFile);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Land from", GUILayout.Width(80f));
            if (GUILayout.Button(name, GUILayout.Height(28f)))
            {
                int next = heightmaps.IndexOf(heightmapFile) + 1;
                heightmapFile = next < heightmaps.Count ? heightmaps[next] : null;
                heightmapProblem = "";
                sounds.Play(SoundId.Click);
            }
            if (GUILayout.Button("Open folder", GUILayout.Width(100f), GUILayout.Height(28f))) Application.OpenURL(new Uri(HeightmapFolder).AbsoluteUri);
            GUILayout.EndHorizontal();
            if (heightmapProblem != "") GUILayout.Label(heightmapProblem);
        }

        /// <summary>Starts the game that was picked. False, saying why, if its picture will not do.</summary>
        private bool TryNewGame(NewGameChoices picked)
        {
            if (heightmapFile == null)
            {
                NewGame(picked, editing: forEditor);
                return true;
            }
            try
            {
                NewGame(picked, ReadHeightmap(heightmapFile), forEditor);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException || e is ArgumentException)
            {
                heightmapProblem = e.Message;
                return false;
            }
        }

        private static Heightmap ReadHeightmap(string path)
        {
            var picture = new Texture2D(2, 2);
            try
            {
                if (!picture.LoadImage(File.ReadAllBytes(path))) throw new InvalidOperationException("That file is not a picture the game can read.");
                if (picture.width > LargestHeightmap || picture.height > LargestHeightmap)
                {
                    throw new InvalidOperationException($"A heightmap can be {LargestHeightmap} points across at most.");
                }
                var pixels = picture.GetPixels32();
                var grey = new byte[pixels.Length];
                for (int i = 0; i < pixels.Length; i++)
                {
                    grey[i] = (byte)((pixels[i].r * 299 + pixels[i].g * 587 + pixels[i].b * 114) / 1000);
                }
                return new Heightmap(picture.width, picture.height, grey);
            }
            finally
            {
                Destroy(picture);
            }
        }
    }
}
