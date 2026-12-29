using System;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Shortcut keys, for windows and for tools.</summary>
    public partial class GameRunner
    {
        /// <summary>A key and what it does, which the window of shortcut keys lists too.</summary>
        private readonly struct Shortcut
        {
            public readonly KeyCode Key;
            public readonly bool Shift;
            public readonly string Name;
            public readonly Action Run;

            public Shortcut(KeyCode key, string name, Action run, bool shift = false)
            {
                Key = key;
                Shift = shift;
                Name = name;
                Run = run;
            }

            public string Keys => (Shift ? "Shift+" : "") + KeyName(Key);
        }

        private static string KeyName(KeyCode key)
        {
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9) return ((int)key - (int)KeyCode.Alpha0).ToString();
            return key == KeyCode.Equals ? "+" : key == KeyCode.Minus ? "-" : key.ToString();
        }

        /// <summary>The game's own set, with a letter for nearly every tool.</summary>
        private static readonly (KeyCode key, Tool tool)[] LetterKeys =
        {
            (KeyCode.L, Tool.Look), (KeyCode.Q, Tool.Query), (KeyCode.R, Tool.Road), (KeyCode.E, Tool.Remove),
            (KeyCode.B, Tool.Stop), (KeyCode.K, Tool.TruckStop), (KeyCode.P, Tool.RoadDepot), (KeyCode.T, Tool.Rail),
            (KeyCode.G, Tool.Station), (KeyCode.I, Tool.Signal), (KeyCode.V, Tool.Curve), (KeyCode.C, Tool.Canal),
            (KeyCode.H, Tool.Dock), (KeyCode.J, Tool.Airport), (KeyCode.Z, Tool.Raise), (KeyCode.U, Tool.Lower),
            (KeyCode.F, Tool.Level), (KeyCode.Y, Tool.Trees), (KeyCode.O, Tool.Orders), (KeyCode.N, Tool.Sign),
        };

        /// <summary>OpenTTD's keys that work whichever toolbar is open.</summary>
        private static readonly (KeyCode key, Tool tool)[] AnywhereKeys =
        {
            (KeyCode.Q, Tool.Lower), (KeyCode.W, Tool.Raise), (KeyCode.E, Tool.Level), (KeyCode.D, Tool.Remove), (KeyCode.A, Tool.Rail),
        };

        /// <summary>OpenTTD's keys for the tools of the toolbar that is open.</summary>
        private static (KeyCode key, Tool tool)[] KeysOn(Bar which)
        {
            switch (which)
            {
                case Bar.Rail:
                    return new[]
                    {
                        (KeyCode.Alpha5, Tool.Rail), (KeyCode.Alpha6, Tool.Remove), (KeyCode.Alpha7, Tool.Depot), (KeyCode.Alpha8, Tool.Waypoint),
                        (KeyCode.Alpha9, Tool.Station), (KeyCode.S, Tool.Signal), (KeyCode.B, Tool.RailBridge), (KeyCode.T, Tool.RailTunnel),
                        (KeyCode.R, Tool.Remove), (KeyCode.C, Tool.Convert),
                    };
                case Bar.Road:
                    return new[]
                    {
                        (KeyCode.Alpha3, Tool.Road), (KeyCode.A, Tool.Road), (KeyCode.Alpha4, Tool.Remove), (KeyCode.Alpha5, Tool.RoadDepot),
                        (KeyCode.Alpha6, Tool.Stop), (KeyCode.Alpha7, Tool.TruckStop), (KeyCode.Alpha8, Tool.OneWay),
                        (KeyCode.B, Tool.RoadBridge), (KeyCode.T, Tool.RoadTunnel), (KeyCode.R, Tool.Remove),
                    };
                case Bar.Tram:
                    return new[]
                    {
                        (KeyCode.Alpha3, Tool.Tramway), (KeyCode.A, Tool.Tramway), (KeyCode.Alpha4, Tool.Remove), (KeyCode.Alpha5, Tool.TramDepot),
                        (KeyCode.Alpha6, Tool.Stop), (KeyCode.R, Tool.Remove),
                    };
                case Bar.Water:
                    return new[]
                    {
                        (KeyCode.Alpha1, Tool.Canal), (KeyCode.Alpha2, Tool.Lock), (KeyCode.Alpha3, Tool.Remove), (KeyCode.Alpha4, Tool.ShipDepot),
                        (KeyCode.Alpha5, Tool.Dock), (KeyCode.Alpha6, Tool.Buoy), (KeyCode.Alpha8, Tool.Aqueduct), (KeyCode.B, Tool.Aqueduct),
                    };
                case Bar.Air: return new[] { (KeyCode.Alpha1, Tool.Airport), (KeyCode.Alpha2, Tool.Remove) };
                case Bar.Land: return new[] { (KeyCode.U, Tool.BuyLand), (KeyCode.I, Tool.Trees), (KeyCode.O, Tool.Sign) };
                default: return new (KeyCode, Tool)[0];
            }
        }

        private Shortcut[] openTtdKeys, ownKeys;

        /// <summary>The keys for windows and the rest of the toolbar, in the set the player chose.</summary>
        private Shortcut[] WindowKeys => playerOptions.openTtdKeys ? openTtdKeys ?? (openTtdKeys = OpenTtdKeys()) : ownKeys ?? (ownKeys = OwnKeys());

        private void TogglePause()
        {
            if (!Joined) speed = speed > 0f ? 0f : 1f;
        }

        private void ToggleVehicleList(VehicleKind kind)
        {
            var open = Find(Window.Vehicles, id: ListId(kind));
            if (open != null) Shut(open);
            else ShowVehicleList(kind);
        }

        private Shortcut[] OpenTtdKeys() => new[]
        {
            new Shortcut(KeyCode.F1, "Pause", TogglePause),
            new Shortcut(KeyCode.F2, "Game options", () => Show(Screens.Options)),
            new Shortcut(KeyCode.F3, "Save game", () => OpenSaves(Screens.Save)),
            new Shortcut(KeyCode.F4, "Map", () => Toggle(Window.Map)),
            new Shortcut(KeyCode.M, "Map", () => Toggle(Window.Map)),
            new Shortcut(KeyCode.F5, "Towns", () => Toggle(Window.Towns)),
            new Shortcut(KeyCode.F6, "Subsidies", () => Toggle(Window.Subsidies)),
            new Shortcut(KeyCode.F7, "Stations", () => Toggle(Window.Stations)),
            new Shortcut(KeyCode.F8, "Finances", () => Toggle(Window.Finances)),
            new Shortcut(KeyCode.F9, "Your company", () => ShowCompanyPage(CompanyPage.Yours)),
            new Shortcut(KeyCode.F10, "Graphs", () => Toggle(Window.Graphs)),
            new Shortcut(KeyCode.F11, "League", () => ShowCompanyPage(CompanyPage.League)),
            new Shortcut(KeyCode.F12, "Industries", () => Toggle(Window.Industries)),
            new Shortcut(KeyCode.F1, "Trains", () => ToggleVehicleList(VehicleKind.Train), true),
            new Shortcut(KeyCode.F2, "Road vehicles", () => ToggleVehicleList(VehicleKind.Bus), true),
            new Shortcut(KeyCode.F3, "Ships", () => ToggleVehicleList(VehicleKind.Ship), true),
            new Shortcut(KeyCode.F4, "Aircraft", () => ToggleVehicleList(VehicleKind.Aircraft), true),
            new Shortcut(KeyCode.F5, "Zoom in", () => Zoom(0.8f), true),
            new Shortcut(KeyCode.F6, "Zoom out", () => Zoom(1.25f), true),
            new Shortcut(KeyCode.F7, BarName(Bar.Rail), () => ToggleBar(Bar.Rail), true),
            new Shortcut(KeyCode.F8, BarName(Bar.Road), () => ToggleBar(Bar.Road), true),
            new Shortcut(KeyCode.F9, BarName(Bar.Water), () => ToggleBar(Bar.Water), true),
            new Shortcut(KeyCode.F10, BarName(Bar.Air), () => ToggleBar(Bar.Air), true),
            new Shortcut(KeyCode.F11, "Plant trees", () => PickTool(Tool.Trees), true),
            new Shortcut(KeyCode.F12, "Music", () => { sounds.Options.music = !sounds.Options.music; sounds.SaveOptions(); }, true),
            new Shortcut(KeyCode.L, BarName(Bar.Land), () => ToggleBar(Bar.Land)),
            new Shortcut(KeyCode.Equals, "Zoom in", () => Zoom(0.8f)),
            new Shortcut(KeyCode.Minus, "Zoom out", () => Zoom(1.25f)),
            new Shortcut(KeyCode.Space, "Put the newspaper away", () => { if (papers.Count > 0) NextPaper(); }),
        };

        private Shortcut[] OwnKeys() => new[]
        {
            new Shortcut(KeyCode.F1, "Shortcut keys", () => Toggle(Window.Keys)),
            new Shortcut(KeyCode.F2, "Road vehicles", () => ToggleVehicleList(VehicleKind.Bus)),
            new Shortcut(KeyCode.F3, "News", () => Toggle(Window.News)),
            new Shortcut(KeyCode.F4, "Map", () => Toggle(Window.Map)),
            new Shortcut(KeyCode.M, "Map", () => Toggle(Window.Map)),
            new Shortcut(KeyCode.F5, "Towns", () => Toggle(Window.Towns)),
            new Shortcut(KeyCode.F6, "Subsidies", () => Toggle(Window.Subsidies)),
            new Shortcut(KeyCode.F7, "Stations", () => Toggle(Window.Stations)),
            new Shortcut(KeyCode.F8, "Finances", () => Toggle(Window.Finances)),
            new Shortcut(KeyCode.F9, "Finances", () => Toggle(Window.Finances)),
            new Shortcut(KeyCode.F10, "Graphs", () => Toggle(Window.Graphs)),
            new Shortcut(KeyCode.F11, "Companies", () => Toggle(Window.Companies)),
            new Shortcut(KeyCode.F12, "Industries", () => Toggle(Window.Industries)),
            new Shortcut(KeyCode.Space, "Pause", TogglePause),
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

            if (playerOptions.openTtdKeys)
            {
                // The open toolbar has the first say in what a key does.
                if (!e.shift && (PickByKey(KeysOn(bar), e) || PickByKey(AnywhereKeys, e))) return;
            }
            else if (PickByKey(LetterKeys, e)) return;

            var pressed = e.keyCode == KeyCode.KeypadPlus || e.keyCode == KeyCode.Plus ? KeyCode.Equals : e.keyCode == KeyCode.KeypadMinus ? KeyCode.Minus : e.keyCode;
            foreach (var shortcut in WindowKeys)
            {
                // A plus sign takes the Shift key on many keyboards.
                if (shortcut.Key != pressed || (shortcut.Shift != e.shift && pressed != KeyCode.Equals)) continue;
                if (simulation.Editing && !WorksInEditor(pressed, e.shift)) return;
                shortcut.Run();
                e.Use();
                return;
            }
            if (simulation.Editing) return;
            switch (e.keyCode)
            {
                case KeyCode.X: SetSeeThrough(!seeThrough); break;
                case KeyCode.Delete:
                case KeyCode.Backspace:
                    CloseWindows(w => e.shift || !w.Pinned);
                    papers.Clear();
                    if (Find(Window.Build) == null) bar = Bar.None;
                    PickTool(Tool.Look);
                    break;
                case KeyCode.Pause: TogglePause(); break;
                case KeyCode.Tab: if (!Joined) speed = speed > 1f ? 1f : 4f; break;
                default: return;
            }
            e.Use();
        }

        /// <summary>The editor has only a few of the windows: here zooming, the map, options and saving.</summary>
        private bool WorksInEditor(KeyCode key, bool shift) => playerOptions.openTtdKeys
            && (key == KeyCode.Equals || key == KeyCode.Minus || key == KeyCode.M || (!shift && (key == KeyCode.F2 || key == KeyCode.F3 || key == KeyCode.F4))
                || (shift && (key == KeyCode.F5 || key == KeyCode.F6)));

        private bool PickByKey((KeyCode key, Tool tool)[] keys, Event e)
        {
            foreach (var (key, picked) in keys)
            {
                if (e.keyCode != key) continue;
                // The editor has only some of the tools.
                if (!simulation.Editing || Array.IndexOf(EditorTools, picked) >= 0)
                {
                    // Pressed again it puts the tool down, as its button does.
                    PickTool(playerOptions.openTtdKeys && picked == tool ? Tool.Look : picked);
                }
                e.Use();
                return true;
            }
            return false;
        }

        private void SetSeeThrough(bool on)
        {
            seeThrough = on;
            world.SeeThrough = on;
        }

        private void DrawKeys()
        {
            bool usual = playerOptions.openTtdKeys;
            string arrows = T("Arrow keys");
            GUILayout.Label($"{(usual ? arrows : "W A S D, " + arrows)}: {T("move")}");
            GUILayout.Label($"Esc: {T("Menu")}");
            foreach (var shortcut in WindowKeys) GUILayout.Label($"{shortcut.Keys}: {T(shortcut.Name)}");
            ListTools(usual ? AnywhereKeys : LetterKeys);
            if (usual)
            {
                foreach (var (which, _) in BuildBarButtons)
                {
                    GUILayout.Label($"{T("While this is open")}: {T(BarName(which))}");
                    ListTools(KeysOn(which));
                }
                GUILayout.Label("");
            }
            GUILayout.Label($"X: {T("See-through buildings")}");
            GUILayout.Label($"Delete, Backspace: {T("Close all windows")}");
            GUILayout.Label($"Shift+Delete: {T("Close pinned windows too")}");
            GUILayout.Label($"Tab: {T("Fast forward")}");
            GUILayout.Label($"Ctrl+S: {T("Screenshot")}");
            GUILayout.Label($"Ctrl+Shift+S: {T("Screenshot without panels")}");
        }

        private static void ListTools((KeyCode key, Tool tool)[] keys)
        {
            foreach (var (key, picked) in keys) GUILayout.Label($"{KeyName(key)}: {T(ToolNames[(int)picked])}");
        }
    }
}
