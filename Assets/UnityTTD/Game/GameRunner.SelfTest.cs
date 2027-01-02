using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityTTD.Core;
using Debug = UnityEngine.Debug;

namespace UnityTTD.Game
{
    /// <summary>
    /// The self-test of a built game, started by tools/selftest.ps1 (docs/SELFTEST.md):
    /// UnityTTD -selftest folder [-selftestbaseline folder] [-selftestparts frames,pictures,scenarios,vehicles]
    /// It goes through fixed maps and views, writes what it found into the folder and quits.
    /// </summary>
    public partial class GameRunner
    {
        /// <summary>Seconds without a step of the self-test before it is taken to have hung. A large map takes over a minute.</summary>
        private const int SelfTestPatience = 300;
        private const int SelfTestSeed = 7;

        /// <summary>Set while the self-test holds the game still, so that a view looks the same each time.</summary>
        private bool frozen;

        private string testFolder, testBaseline;
        private readonly StringBuilder testFrames = new StringBuilder(), testPictures = new StringBuilder(), testScenarios = new StringBuilder();
        private readonly List<string> testErrors = new List<string>();
        private bool testFailed;
        private long testBeat;

        private static string Argument(string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, name);
            return at >= 0 && at + 1 < arguments.Length ? arguments[at + 1] : null;
        }

        /// <summary>Starts the self-test if the command line asks for it. True if it did ask.</summary>
        private bool StartSelfTest()
        {
            testFolder = Argument("-selftest");
            if (testFolder == null) return false;
            testBaseline = Argument("-selftestbaseline");
            Directory.CreateDirectory(testFolder);
            Application.runInBackground = true;
            Application.logMessageReceived += NoteTestError;
            AudioListener.volume = 0f;
            Beat();
            new Thread(() =>
            {
                while (true)
                {
                    Thread.Sleep(5000);
                    if ((DateTime.UtcNow.Ticks - Interlocked.Read(ref testBeat)) / TimeSpan.TicksPerSecond <= SelfTestPatience) continue;
                    File.WriteAllText(Path.Combine(testFolder, "hung.txt"), $"No progress for {SelfTestPatience} seconds.");
                    Process.GetCurrentProcess().Kill();
                }
            })
            { IsBackground = true }.Start();
            StartCoroutine(GiveUpOnError(SelfTest()));
            return true;
        }

        /// <summary>
        /// Runs the self-test so that an error in it ends the run with a report. Left to Unity, the
        /// coroutine would only stop, and the game would sit there.
        /// </summary>
        private IEnumerator GiveUpOnError(IEnumerator test)
        {
            var running = new Stack<IEnumerator>();
            running.Push(test);
            while (running.Count > 0)
            {
                object wait;
                try
                {
                    if (!running.Peek().MoveNext())
                    {
                        running.Pop();
                        continue;
                    }
                    wait = running.Peek().Current;
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    File.WriteAllText(Path.Combine(testFolder, "report.txt"),
                        $"RESULT: FAIL{Environment.NewLine}The self-test stopped: {error.GetType().Name}: {error.Message}{Environment.NewLine}");
                    Application.Quit(1);
                    yield break;
                }
                if (wait is IEnumerator inner) running.Push(inner);
                else yield return wait;
            }
        }

        private void Beat() => Interlocked.Exchange(ref testBeat, DateTime.UtcNow.Ticks);

        private void NoteTestError(string condition, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            var line = condition.Split('\n')[0];
            if (!testErrors.Contains(line)) testErrors.Add(line);
        }

        private IEnumerator SelfTest()
        {
            var parts = (Argument("-selftestparts") ?? "frames,pictures,scenarios").Split(',');
            bool frames = parts.Contains("frames"), pictures = parts.Contains("pictures"), scenarios = parts.Contains("scenarios");
            bool vehicles = parts.Contains("vehicles");
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            // The size on the command line is not always taken.
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            for (int i = 0; i < 5; i++) yield return null;
            SetUpTestLook();
            var before = frames && testBaseline != null && File.Exists(Path.Combine(testBaseline, "frames.txt"))
                ? FrameResult.Read(File.ReadAllLines(Path.Combine(testBaseline, "frames.txt"))) : new Dictionary<string, FrameResult>();
            var measured = new List<string>();

            if (frames || pictures)
            {
                foreach (int size in new[] { 256, 2048 })
                {
                    // The large map is only for frame rates.
                    if (size > 256 && !frames) continue;
                    Beat();
                    NewTestMap(size);
                    var map = simulation.Map;
                    var middle = new Vector3(map.Width / 2f, 0f, map.Height / 2f);
                    var town = simulation.Towns.Count > 0 ? simulation.Towns[0].Centre : new TileCoord(map.Width / 2, map.Height / 2);
                    var centre = new Vector3(town.X + 0.5f, 0f, town.Y + 0.5f);
                    foreach (var (name, at, distance) in new[] { ("near", centre, 14f), ("middle", centre, 40f), ("far", middle, 110f), ("wide", middle, 400f), ("whole", middle, map.Width * 1.3f) })
                    {
                        yield return Look(at, distance);
                        if (frames) yield return TimeView($"{size}-{name}", null, before, measured);
                        if (pictures && size == 256) yield return Picture($"{name}", false);
                    }
                    if (frames) yield return TimeView($"{size}-pan", centre, before, measured);
                    if (pictures && size == 256)
                    {
                        yield return Look(centre, 25f);
                        underground = true;
                        yield return Picture("underground", false);
                        underground = false;
                        OpenInfo(Subject.Town, default, 0);
                        yield return Picture("town-window", true);
                        CloseWindows(w => true);
                    }
                }
                if (frames) File.WriteAllLines(Path.Combine(testFolder, "frames.txt"), measured);
            }

            if (scenarios)
            {
                foreach (var name in SelfTestScenarios.Names)
                {
                    Beat();
                    var result = SelfTestScenarios.Run(name);
                    testScenarios.AppendLine(result.Passed ? $"  pass  {name}" : $"  FAIL  {name}: {result.Failure}");
                    testFailed |= !result.Passed;
                    if (!pictures || result.Game == null) continue;
                    Begin(result.Game);
                    yield return Look(new Vector3(result.Focus.X + 0.5f, 0f, result.Focus.Y + 0.5f), 10f);
                    yield return Picture("scenario-" + name, false);
                }
            }
            if (vehicles) yield return TimeVehicles();
            FinishSelfTest(frames, pictures, scenarios);
        }

        private void SetUpTestLook()
        {
            screen = Screens.None;
            speed = 0f;
            frozen = true;
        }

        private void NewTestMap(int size)
        {
            var picked = NewGameChoices.From(LoadSettings());
            picked.MapSize = picked.MapHeight = Array.IndexOf(NewGameChoices.MapSizes, size);
            picked.Seed = SelfTestSeed;
            picked.Rivals = 0;
            picked.Towns = 2;
            picked.Sea = 2;
            NewGame(picked);
            SetUpTestLook();
        }

        private IEnumerator Look(Vector3 at, float distance)
        {
            Beat();
            var orbit = Camera.main.GetComponent<OrbitCamera>();
            orbit.LookAt(at, distance);
            world.Stream(orbit.Target, orbit.Distance, allAtOnce: true);
            // Lets what is made a little at a time, such as the small map, finish.
            for (int i = 0; i < 30; i++) yield return null;
        }

        /// <summary>Times the frames of a view, moving across it if <paramref name="panFrom"/> is given.</summary>
        private IEnumerator TimeView(string name, Vector3? panFrom, Dictionary<string, FrameResult> before, List<string> measured)
        {
            Beat();
            var orbit = Camera.main.GetComponent<OrbitCamera>();
            if (panFrom.HasValue)
            {
                orbit.LookAt(panFrom.Value, 40f);
                world.Stream(orbit.Target, orbit.Distance, allAtOnce: true);
            }
            for (int i = 0; i < 60; i++) yield return null;
            var times = new List<double>();
            for (int i = 0; i < 600; i++)
            {
                if (panFrom.HasValue) orbit.LookAt(panFrom.Value + new Vector3(i * 0.1f, 0f, i * 0.05f), 40f);
                yield return null;
                times.Add(Time.unscaledDeltaTime * 1000.0);
            }
            var now = FrameResult.Of(times);
            measured.Add(now.Write(name));
            if (!before.TryGetValue(name, out var was))
            {
                testFrames.AppendLine($"  new   {name}: {now.Median:0.00} / {now.Slowest:0.00} ms");
                yield break;
            }
            bool slower = now.SlowerThan(was);
            testFailed |= slower;
            testFrames.AppendLine($"  {(slower ? "SLOW" : "ok  ")}  {name}: {now.Median:0.00} / {now.Slowest:0.00} ms (was {was.Median:0.00} / {was.Slowest:0.00})");
        }

        /// <summary>Takes a picture of the screen, and marks what differs from the one in the baseline.</summary>
        private IEnumerator Picture(string name, bool withPanels)
        {
            Beat();
            hidePanels = !withPanels;
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            var shown = ScreenCapture.CaptureScreenshotAsTexture();
            hidePanels = false;
            var folder = Directory.CreateDirectory(Path.Combine(testFolder, "pictures")).FullName;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), shown.EncodeToPNG());
            var old = testBaseline == null ? null : Path.Combine(testBaseline, "pictures", name + ".png");
            if (old == null || !File.Exists(old))
            {
                testPictures.AppendLine($"  new      {name}");
            }
            else
            {
                var was = new Texture2D(2, 2);
                was.LoadImage(File.ReadAllBytes(old));
                var after = Bytes(shown.GetPixels32());
                var marked = new byte[after.Length];
                bool sameSize = was.width == shown.width && was.height == shown.height;
                double share = sameSize ? PictureCompare.Changed(Bytes(was.GetPixels32()), after, marked) : 1;
                if (share > PictureCompare.Allowed)
                {
                    testFailed = true;
                    var changed = Directory.CreateDirectory(Path.Combine(testFolder, "changed")).FullName;
                    File.Copy(old, Path.Combine(changed, name + "-before.png"), true);
                    File.WriteAllBytes(Path.Combine(changed, name + "-after.png"), shown.EncodeToPNG());
                    if (sameSize)
                    {
                        var diff = new Texture2D(shown.width, shown.height, TextureFormat.RGBA32, false);
                        diff.LoadRawTextureData(marked);
                        File.WriteAllBytes(Path.Combine(changed, name + "-marked.png"), diff.EncodeToPNG());
                        Destroy(diff);
                    }
                    testPictures.AppendLine(sameSize ? $"  CHANGED  {name}: {share:P1} of the picture"
                        : $"  CHANGED  {name}: {was.width}x{was.height} before, {shown.width}x{shown.height} now");
                }
                else testPictures.AppendLine($"  same     {name}");
                Destroy(was);
            }
            Destroy(shown);
        }

        private static byte[] Bytes(Color32[] colours)
        {
            var bytes = new byte[colours.Length * 4];
            for (int i = 0; i < colours.Length; i++)
            {
                bytes[i * 4] = colours[i].r;
                bytes[i * 4 + 1] = colours[i].g;
                bytes[i * 4 + 2] = colours[i].b;
                bytes[i * 4 + 3] = colours[i].a;
            }
            return bytes;
        }

        private void FinishSelfTest(bool frames, bool pictures, bool scenarios)
        {
            testFailed |= testErrors.Count > 0;
            var report = new StringBuilder();
            report.AppendLine(testFailed ? "RESULT: FAIL" : "RESULT: PASS");
            report.AppendLine($"{SystemInfo.graphicsDeviceName}, {Screen.width} x {Screen.height}");
            if (frames) report.AppendLine("Frame time, middle / slowest 1%:").Append(testFrames);
            if (pictures) report.AppendLine("Pictures:").Append(testPictures);
            if (scenarios) report.AppendLine("Scenarios:").Append(testScenarios);
            if (testSteps.Length > 0)
            {
                report.AppendLine("Milliseconds for one game step, nothing drawn (normal speed allows 50):");
                report.AppendLine("  vehicles    whole   trains     road     rest    worst").Append(testSteps);
                report.AppendLine("On screen near the buses (frames in milliseconds; speed 1.00 is normal):");
                report.AppendLine("  vehicles   paused  running  updates    speed").Append(testDrawing);
            }
            report.AppendLine($"Errors logged: {testErrors.Count}");
            foreach (var error in testErrors.Take(10)) report.AppendLine("  " + error);
            File.WriteAllText(Path.Combine(testFolder, "report.txt"), report.ToString());
            Application.Quit(testFailed ? 1 : 0);
        }
    }
}
