using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Diagnostics: a frame rate counter, a window of how long each part of the game takes, and a
    /// report to copy. OpenTTD has a frame rate window too; this is our own.
    /// </summary>
    public partial class GameRunner
    {
        private const int ShortAverage = 32, GraphBars = 200;

        private readonly FrameTimings timings = new FrameTimings();
        private Timing graphed = Timing.Frame;
        private readonly List<ProfilerCounter> counters = new List<ProfilerCounter>();
        private readonly FrameTiming[] frameTiming = new FrameTiming[1];
        private double gpuMilliseconds;
        private readonly List<string> problems = new List<string>();
        private int problemCount;
        private GUIStyle counterStyle;

        /// <summary>One of Unity's own counts. Most of those about drawing are only there in the editor and in development builds.</summary>
        private sealed class ProfilerCounter
        {
            public string Name;
            public bool Bytes;
            public ProfilerRecorder Recorder;
        }

        private bool DiagnosticsShown => playerOptions.frameCounter || Find(Window.Performance) != null;

        private void StartDiagnostics() => Application.logMessageReceived += NoteProblem;

        private void StopDiagnostics()
        {
            Application.logMessageReceived -= NoteProblem;
            foreach (var counter in counters) counter.Recorder.Dispose();
            counters.Clear();
        }

        /// <summary>Keeps the last few errors, for the report.</summary>
        private void NoteProblem(string condition, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            problemCount++;
            var at = stack.Split('\n').FirstOrDefault() ?? "";
            problems.Add($"{type}: {condition}" + (at.Length > 0 ? $" ({at.Trim()})" : ""));
            if (problems.Count > 10) problems.RemoveAt(0);
        }

        /// <summary>Called once a frame, before anything is timed for the next one.</summary>
        private void TickDiagnostics()
        {
            timings.EndFrame(Time.unscaledDeltaTime);
            if (!DiagnosticsShown) return;
            if (counters.Count == 0)
            {
                AddCounter(ProfilerCategory.Render, "Draw Calls Count", "Draw calls");
                AddCounter(ProfilerCategory.Render, "Batches Count", "Batches");
                AddCounter(ProfilerCategory.Render, "SetPass Calls Count", "Material changes");
                AddCounter(ProfilerCategory.Render, "Triangles Count", "Triangles");
                AddCounter(ProfilerCategory.Memory, "Total Used Memory", "Memory in use", true);
                AddCounter(ProfilerCategory.Memory, "GC Used Memory", "Of which the game's scripts", true);
                AddCounter(ProfilerCategory.Memory, "GC Allocated In Frame", "Allocated each frame", true);
            }
            // The graphics card's time is not told on every machine.
            FrameTimingManager.CaptureFrameTimings();
            gpuMilliseconds = FrameTimingManager.GetLatestTimings(1, frameTiming) > 0 ? frameTiming[0].gpuFrameTime : 0;
        }

        private void AddCounter(ProfilerCategory category, string unityName, string name, bool bytes = false) =>
            counters.Add(new ProfilerCounter { Name = name, Bytes = bytes, Recorder = ProfilerRecorder.StartNew(category, unityName) });

        private static string CounterValue(ProfilerCounter counter)
        {
            if (!counter.Recorder.Valid || counter.Recorder.LastValue <= 0) return "not available";
            long value = counter.Recorder.LastValue;
            return !counter.Bytes ? value.ToString("N0") : value < 1024 * 1024 ? $"{value / 1024.0:N0} KiB" : $"{value / (1024.0 * 1024.0):N0} MiB";
        }

        private static Color Judge(double value, double good, double bad) =>
            value <= good ? new Color(0.45f, 1f, 0.45f) : value < bad ? new Color(1f, 0.9f, 0.3f) : new Color(1f, 0.45f, 0.4f);

        private static Color JudgeFrameRate(double rate) => Judge(-rate, -55, -30);

        /// <summary>Good and bad times for one row, in milliseconds.</summary>
        private static Color JudgeTime(Timing timing, double milliseconds) =>
            timing >= Timing.Frame ? Judge(milliseconds, 17.5, 33) : Judge(milliseconds, 8, 25);

        private void DrawFrameCounter()
        {
            if (!playerOptions.frameCounter) return;
            if (counterStyle == null) counterStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            string game = speed <= 0f ? T("Paused") : $"{timings.SpeedFactor:0.0}x";
            var text = new GUIContent($"{timings.FramesPerSecond:0} FPS   {timings[Timing.Frame].Average(ShortAverage):0.0} ms   {game}");
            var size = counterStyle.CalcSize(text);
            var colour = GUI.contentColor;
            GUI.contentColor = JudgeFrameRate(timings.FramesPerSecond);
            GUI.Box(new Rect(4f, toolbarBottom + 4f, size.x + 8f, size.y + 2f), text, counterStyle);
            GUI.contentColor = colour;
        }

        private static string FrameLimit()
        {
            if (QualitySettings.vSyncCount > 0)
            {
                double refresh = Screen.currentResolution.refreshRateRatio.value / QualitySettings.vSyncCount;
                return $"held to the screen's {refresh:0} Hz (VSync)";
            }
            return Application.targetFrameRate > 0 ? $"held to {Application.targetFrameRate}" : "not held back";
        }

        private void Coloured(string text, Color colour, params GUILayoutOption[] options)
        {
            var was = GUI.contentColor;
            GUI.contentColor = colour;
            GUILayout.Label(text, options);
            GUI.contentColor = was;
        }

        private void DrawPerformance()
        {
            double rate = timings.FramesPerSecond;
            Coloured($"Frames a second: {rate:0.0}   (slowest 1%: {timings.LowFramesPerSecond:0.0})", JudgeFrameRate(rate));
            GUILayout.Label($"Frame rate is {FrameLimit()}. Screen {Screen.width} x {Screen.height}.");
            GUILayout.Label(speed <= 0f ? "The game is paused." : $"Game steps a second: {timings.StepsPerSecond:0.0}   (speed {timings.SpeedFactor:0.00}x of {speed:0}x asked)");
            if (gpuMilliseconds > 0) GUILayout.Label($"Graphics card: {gpuMilliseconds:0.0} ms a frame");

            GUILayout.BeginHorizontal();
            GUILayout.Label("Milliseconds (click for a graph)");
            GUILayout.Label("Now", GUILayout.Width(55f));
            GUILayout.Label("Average", GUILayout.Width(60f));
            GUILayout.Label("Worst", GUILayout.Width(55f));
            GUILayout.EndHorizontal();
            foreach (var timing in new[] { Timing.Frame, Timing.World, Timing.Interface, Timing.Step })
            {
                TimingRow(timing, false);
            }
            for (var timing = Timing.Daily; timing <= Timing.Towns; timing++) TimingRow(timing, true);

            DrawTimingGraph(timings[graphed]);

            foreach (var counter in counters) GUILayout.Label($"{counter.Name}: {CounterValue(counter)}");
            GUILayout.Label($"Map {simulation.Map.Width} x {simulation.Map.Height}. {VehicleCounts()}");

            if (problemCount > 0) Coloured($"Errors and warnings: {problemCount}. Last: {problems[problems.Count - 1]}", Judge(1, 0, 2));

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Copy report"))
            {
                GUIUtility.systemCopyBuffer = DiagnosticsReport();
                message = "The diagnostics report is copied. Paste it where you want it.";
            }
            if (GUILayout.Button("Start measuring again")) timings.Clear();
            bool shown = GUILayout.Toggle(playerOptions.frameCounter, "Counter on screen", GUILayout.ExpandWidth(false));
            if (shown != playerOptions.frameCounter) ToggleFrameCounter();
            GUILayout.EndHorizontal();
        }

        private void TimingRow(Timing timing, bool part)
        {
            var series = timings[timing];
            GUILayout.BeginHorizontal();
            string name = (part ? "    " : "") + FrameTimings.Names[(int)timing];
            if (GUILayout.Button((timing == graphed ? "> " : "") + name, GUI.skin.label)) graphed = timing;
            double now = series.Average(ShortAverage), average = series.Average(), worst = series.Worst();
            Coloured($"{now:0.00}", JudgeTime(timing, now), GUILayout.Width(55f));
            Coloured($"{average:0.00}", JudgeTime(timing, average), GUILayout.Width(60f));
            Coloured($"{worst:0.0}", JudgeTime(timing, worst), GUILayout.Width(55f));
            GUILayout.EndHorizontal();
        }

        private void DrawTimingGraph(TimingSeries series)
        {
            double top = Math.Max(series.Worst(GraphBars), 1);
            GUILayout.Label($"{FrameTimings.Names[(int)graphed]}: the last {Math.Min(GraphBars, series.Count)} measurements, 0 to {top:0.0} ms");
            var area = GUILayoutUtility.GetRect(100f, 80f, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            var colour = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            float width = area.width / GraphBars;
            for (int i = 0; i < Math.Min(GraphBars, series.Count); i++)
            {
                float value = series.Ago(i);
                float height = (float)(value / top) * area.height;
                GUI.color = JudgeTime(graphed, value);
                GUI.DrawTexture(new Rect(area.xMax - (i + 1) * width, area.yMax - height, Mathf.Max(1f, width), height), Texture2D.whiteTexture);
            }
            GUI.color = colour;
        }

        private string VehicleCounts()
        {
            var kinds = simulation.Vehicles.GroupBy(v => v.Kind).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}");
            return $"Towns: {simulation.Towns.Count}. Vehicles: {simulation.Vehicles.Count()} ({string.Join(", ", kinds)}).";
        }

        private string DiagnosticsReport()
        {
            var text = new StringBuilder();
            text.AppendLine($"UnityTTD diagnostics. Unity {Application.unityVersion}, {(Application.isEditor ? "editor" : "build")}.");
            text.AppendLine($"{SystemInfo.operatingSystem}. {SystemInfo.processorType} ({SystemInfo.processorCount} threads), {SystemInfo.systemMemorySize} MB.");
            text.AppendLine($"{SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}), {SystemInfo.graphicsMemorySize} MB.");
            text.AppendLine($"Screen {Screen.width} x {Screen.height}, frame rate {FrameLimit()}.");
            text.AppendLine($"Map {simulation.Map.Width} x {simulation.Map.Height}, date {simulation.Calendar.Date:yyyy-MM-dd}. {VehicleCounts()}");
            text.Append(timings.Report());
            if (gpuMilliseconds > 0) text.AppendLine($"Graphics card: {gpuMilliseconds:0.00} ms");
            foreach (var counter in counters) text.AppendLine($"{counter.Name}: {CounterValue(counter)}");
            text.AppendLine($"Errors and warnings: {problemCount}");
            foreach (var problem in problems) text.AppendLine("  " + problem);
            return text.ToString();
        }
    }
}
