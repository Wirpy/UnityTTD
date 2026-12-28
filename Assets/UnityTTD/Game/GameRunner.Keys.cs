using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Shortcut keys, for windows and for tools.</summary>
    public partial class GameRunner
    {
        private static readonly (KeyCode key, Tool tool)[] ToolKeys =
        {
            (KeyCode.L, Tool.Look), (KeyCode.Q, Tool.Query), (KeyCode.R, Tool.Road), (KeyCode.E, Tool.Remove),
            (KeyCode.B, Tool.Stop), (KeyCode.K, Tool.TruckStop), (KeyCode.P, Tool.RoadDepot), (KeyCode.T, Tool.Rail),
            (KeyCode.G, Tool.Station), (KeyCode.I, Tool.Signal), (KeyCode.V, Tool.Curve), (KeyCode.C, Tool.Canal),
            (KeyCode.H, Tool.Dock), (KeyCode.J, Tool.Airport), (KeyCode.Z, Tool.Raise), (KeyCode.U, Tool.Lower),
            (KeyCode.F, Tool.Level), (KeyCode.Y, Tool.Trees), (KeyCode.O, Tool.Orders), (KeyCode.N, Tool.Sign),
        };

        private static readonly (KeyCode key, Window window)[] WindowKeys =
        {
            (KeyCode.F1, Window.Keys), (KeyCode.F2, Window.Vehicles), (KeyCode.F3, Window.News), (KeyCode.F5, Window.Towns),
            (KeyCode.F6, Window.Subsidies), (KeyCode.F7, Window.Stations), (KeyCode.F10, Window.Graphs),
            (KeyCode.F12, Window.Industries),
        };

        /// <summary>True while a text box has the keyboard, so that letters only type.</summary>
        internal static bool Typing { get; private set; }
        /// <summary>The text box last given the keyboard.</summary>
        private static int textControl;

        private bool seeThrough;

        private void HandleShortcuts(Event e)
        {
            Typing = signTile.HasValue || (textControl != 0 && GUIUtility.keyboardControl == textControl);
            // A click on the map takes the keyboard back from a text box.
            if (e.type == EventType.MouseDown && !OverUi(e.mousePosition) && Typing && !signTile.HasValue)
            {
                textControl = 0;
                GUIUtility.keyboardControl = 0;
            }
            if (e.type != EventType.KeyDown || Typing) return;

            if (e.control || e.command)
            {
                if (e.keyCode == KeyCode.S)
                {
                    TakeScreenshot(withPanels: !e.shift);
                    e.Use();
                }
                return;
            }

            foreach (var (key, picked) in ToolKeys)
            {
                if (e.keyCode != key) continue;
                // The editor has only some of the tools.
                if (!simulation.Editing || System.Array.IndexOf(EditorTools, picked) >= 0) PickTool(picked);
                e.Use();
                return;
            }
            if (simulation.Editing) return;

            foreach (var (key, shown) in WindowKeys)
            {
                if (e.keyCode != key) continue;
                Toggle(shown);
                e.Use();
                return;
            }
            switch (e.keyCode)
            {
                case KeyCode.M:
                case KeyCode.F4: Toggle(Window.Map); break;
                case KeyCode.F8:
                case KeyCode.F9: Toggle(Window.Finances); break;
                case KeyCode.F11: Toggle(Window.Companies); break;
                case KeyCode.X: SetSeeThrough(!seeThrough); break;
                case KeyCode.Delete:
                case KeyCode.Backspace:
                    CloseWindows(_ => true);
                    bar = Bar.None;
                    PickTool(Tool.Look);
                    break;
                case KeyCode.Space: if (!Joined) speed = speed > 0f ? 0f : 1f; break;
                case KeyCode.Tab: if (!Joined) speed = speed > 1f ? 1f : 4f; break;
                default: return;
            }
            e.Use();
        }

        private void SetSeeThrough(bool on)
        {
            seeThrough = on;
            world.SeeThrough = on;
        }

        private void DrawKeys()
        {
            GUILayout.Label($"W A S D: {T("move")}");
            GUILayout.Label($"Esc: {T("Menu")}");
            foreach (var (key, picked) in ToolKeys) GUILayout.Label($"{key}: {T(ToolNames[(int)picked])}");
            foreach (var (key, shown) in WindowKeys) GUILayout.Label($"{key}: {T(TitleWords(shown))}");
            GUILayout.Label($"M, F4: {T("Map")}");
            GUILayout.Label($"F8, F9: {T("Finances")}");
            GUILayout.Label($"F11: {T("Companies")}");
            GUILayout.Label($"X: {T("See-through buildings")}");
            GUILayout.Label($"Delete, Backspace: {T("Close all windows")}");
            GUILayout.Label($"Space: {T("Pause")}");
            GUILayout.Label($"Tab: {T("Fast forward")}");
            GUILayout.Label($"Ctrl+S: {T("Screenshot")}");
            GUILayout.Label($"Ctrl+Shift+S: {T("Screenshot without panels")}");
        }
    }
}
