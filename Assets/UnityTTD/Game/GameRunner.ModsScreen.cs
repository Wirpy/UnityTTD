using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The screen for turning mods on and off and installing them.</summary>
    public partial class GameRunner
    {
        private string modSource = "", modNote = "";
        private Task<byte[]> downloading;
        private Vector2 modScroll;

        private void DrawMods()
        {
            GUILayout.Label("Mods change new games. Pictures and sounds show after the game is started again.");
            modScroll = GUILayout.BeginScrollView(modScroll);
            foreach (var folder in AllModFolders())
            {
                var name = Path.GetFileName(folder);
                if (name == "_installing") continue;
                bool on = !name.StartsWith("_", StringComparison.Ordinal);
                if (GUILayout.Toggle(on, on ? name : name.Substring(1)) == on) continue;
                TurnMod(folder, !on);
            }
            GUILayout.EndScrollView();

            modSource = Field("Install a mod: a .zip file on this computer, or its web address", modSource);
            GUI.enabled = downloading == null && modSource.Trim().Length > 0;
            if (MenuButton("Install")) InstallMod(modSource.Trim());
            GUI.enabled = true;
            if (GUILayout.Button("Open mods folder", GUILayout.Height(28f)))
            {
                Directory.CreateDirectory(ModsFolder);
                Application.OpenURL(new Uri(ModsFolder).AbsoluteUri);
            }
            GUILayout.Label(modNote);
            if (MenuButton("Back")) Show(Screens.Options);
        }

        private void TurnMod(string folder, bool on)
        {
            var name = Path.GetFileName(folder).TrimStart('_');
            try
            {
                Directory.Move(folder, Path.Combine(ModsFolder, on ? name : "_" + name));
                modNote = "";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                modNote = e.Message;
            }
        }

        private void InstallMod(string source)
        {
            if (source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                modNote = "Downloading...";
                downloading = Download(source);
                return;
            }
            try
            {
                using (var file = File.OpenRead(source.Trim('"')))
                {
                    Install(file, source);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                modNote = e.Message;
            }
        }

        private void Install(Stream zip, string source)
        {
            try
            {
                Directory.CreateDirectory(ModsFolder);
                modNote = $"Installed {ModPackage.Install(zip, ModsFolder, source.Trim('"'))}.";
                modSource = "";
            }
            catch (ModException error)
            {
                modNote = error.Message;
            }
        }

        private static async Task<byte[]> Download(string address)
        {
            using (var client = new HttpClient { MaxResponseContentBufferSize = ModPackage.LargestPackage })
            using (var patience = new CancellationTokenSource(TimeSpan.FromMinutes(5)))
            using (var response = await client.GetAsync(address, patience.Token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            }
        }

        /// <summary>Call every frame.</summary>
        private void PollDownload()
        {
            if (downloading == null || !downloading.IsCompleted) return;
            var done = downloading;
            downloading = null;
            if (done.IsFaulted || done.IsCanceled)
            {
                modNote = $"The download failed: {done.Exception?.GetBaseException().Message ?? "it took too long"}";
                return;
            }
            Install(new MemoryStream(done.Result), modSource);
        }
    }
}
