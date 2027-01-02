using System;
using System.Collections.Generic;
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
            public readonly bool Shift, Ctrl;
            public readonly string Name;
            public readonly Action Run;

            public Shortcut(KeyCode key, string name, Action run, bool shift = false, bool ctrl = false)
            {
                Key = key;
                Shift = shift;
                Ctrl = ctrl;
                Name = name;
                Run = run;
            }
        }

        private static string KeyName(KeyCode key)
        {
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9) return ((int)key - (int)KeyCode.Alpha0).ToString();
            return key == KeyCode.Equals ? "+" : key == KeyCode.Minus ? "-" : key.ToString();
        }

        /// <summary>A key with what is held with it, as it is kept: "Ctrl+Shift+S".</summary>
        private static string Chord(KeyCode key, bool shift, bool ctrl) => (ctrl ? "Ctrl+" : "") + (shift ? "Shift+" : "") + key;

        /// <summary>The same as it is shown.</summary>
        private static string ChordName(string chord)
        {
            if (string.IsNullOrEmpty(chord)) return "-";
            int plus = chord.LastIndexOf('+');
            return Enum.TryParse(chord.Substring(plus + 1), out KeyCode key) ? chord.Substring(0, plus + 1) + KeyName(key) : chord;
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

        private void PressToolKey(Tool which)
        {
            if (which == Tool.Remove && CanRemoveWith(tool)) removeOn = !removeOn;
            // A key for track or road picks the one that follows the mouse, or puts that one down.
            else PickTool(playerOptions.openTtdKeys && which == tool && railLock == DragLock.None && roadLock == DragLock.None ? Tool.Look : which);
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
            new Shortcut(KeyCode.F8, "Finances", () => ToggleCompanyWindow(Window.Finances, localCompany)),
            new Shortcut(KeyCode.F9, "Your company", () => Open(Window.Companies)),
            new Shortcut(KeyCode.F10, "Graphs", () => Toggle(Window.Graphs)),
            new Shortcut(KeyCode.F11, "League", () => Open(Window.League)),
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
            new Shortcut(KeyCode.Space, "Pause", TogglePause),
            new Shortcut(KeyCode.N, "Put the newspaper away", () => { if (papers.Count > 0) NextPaper(); }),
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
            new Shortcut(KeyCode.F8, "Finances", () => ToggleCompanyWindow(Window.Finances, localCompany)),
            new Shortcut(KeyCode.F9, "Finances", () => ToggleCompanyWindow(Window.Finances, localCompany)),
            new Shortcut(KeyCode.F10, "Graphs", () => Toggle(Window.Graphs)),
            new Shortcut(KeyCode.F11, "League", () => Toggle(Window.League)),
            new Shortcut(KeyCode.F12, "Industries", () => Toggle(Window.Industries)),
            new Shortcut(KeyCode.Space, "Pause", TogglePause),
        };

        /// <summary>The keys that are for neither windows nor tools, in both sets.</summary>
        private IEnumerable<Shortcut> OtherKeys()
        {
            yield return new Shortcut(KeyCode.X, "See through things, or stop", ToggleSeeThroughAll);
            yield return new Shortcut(KeyCode.X, "See-through options", () => Toggle(Window.SeeThrough), ctrl: true);
            for (int i = 0; i < SeeOptions.Count; i++)
            {
                var kind = (SeeKind)i;
                var key = KeyCode.Alpha1 + i;
                yield return new Shortcut(key, "See through: " + SeeOptions.Names[i], () => CycleSee(kind, SeeMode.SeeThrough), ctrl: true);
                if (SeeOptions.CanHide(kind)) yield return new Shortcut(key, "Hide: " + SeeOptions.Names[i], () => CycleSee(kind, SeeMode.Hidden), true, true);
            }
            yield return new Shortcut(KeyCode.Q, "Quit", () => Show(Screens.Pause), ctrl: true);
            yield return new Shortcut(KeyCode.C, "Centre the view on the pointer", CentreOnPointer);
            yield return new Shortcut(KeyCode.H, "Sound the horn", SoundHorn);
            yield return new Shortcut(KeyCode.U, "Underground view", ToggleUnderground, ctrl: true);
            yield return new Shortcut(KeyCode.Delete, "Close all windows", () => CloseAll(false));
            yield return new Shortcut(KeyCode.Backspace, "Close all windows", () => CloseAll(false));
            yield return new Shortcut(KeyCode.Delete, "Close pinned windows too", () => CloseAll(true), true);
            yield return new Shortcut(KeyCode.Backspace, "Close pinned windows too", () => CloseAll(true), true);
            yield return new Shortcut(KeyCode.Pause, "Pause", TogglePause);
            yield return new Shortcut(KeyCode.Tab, "Fast forward", KeyFastForward);
            yield return new Shortcut(KeyCode.Tab, "Faster fast forward", () => KeyFastSpeed(GameSpeed.Faster(fastSpeed)), true);
            yield return new Shortcut(KeyCode.Tab, "Slower fast forward", () => KeyFastSpeed(GameSpeed.Slower(fastSpeed)), ctrl: true);
            yield return new Shortcut(KeyCode.S, "Screenshot", () => TakeScreenshot(withPanels: true), ctrl: true);
            yield return new Shortcut(KeyCode.S, "Screenshot without panels", () => TakeScreenshot(withPanels: false), true, true);
            yield return new Shortcut(KeyCode.M, ReportName, AskForReport, ctrl: true);
            yield return new Shortcut(KeyCode.G, "Whole map screenshot", TakeMapScreenshot, ctrl: true);
            yield return new Shortcut(KeyCode.F, "Frame rate", () => Toggle(Window.Performance), ctrl: true);
            yield return new Shortcut(KeyCode.F, "Frame rate counter", ToggleFrameCounter, true, true);
        }

        private void ToggleFrameCounter()
        {
            playerOptions.frameCounter = !playerOptions.frameCounter;
            SavePlayerOptions();
        }

        private void CloseAll(bool pinnedToo)
        {
            CloseWindows(w => pinnedToo || !w.Pinned);
            papers.Clear();
            // Pinned toolbars stay.
            openBars.RemoveAll(which => Find(Window.Build, id: (int)which) == null);
            bar = openBars.Count > 0 ? openBars[openBars.Count - 1] : Bar.None;
            PickTool(Tool.Look);
        }

        /// <summary>One thing a key can be given to.</summary>
        private sealed class Bindable
        {
            public KeyBindings.Entry Entry;
            public string Name;
            public Action Run;
            public bool InEditor;
        }

        private readonly KeyBindings bindings = new KeyBindings();
        private List<Bindable> bound;
        private bool boundOpenTtd;
        /// <summary>What the next key pressed is for, while one is being changed.</summary>
        private Bindable listening;

        /// <summary>Everything a key can do in the set the player chose, in the order a key press is offered to it.</summary>
        private List<Bindable> Bound
        {
            get
            {
                if (bound != null && boundOpenTtd == playerOptions.openTtdKeys) return bound;
                bool usual = boundOpenTtd = playerOptions.openTtdKeys;
                string set = usual ? "openttd " : "own ";
                var list = new List<Bindable>();
                var taken = new HashSet<string>();
                void Add(string context, string name, KeyCode key, bool shift, bool ctrl, Action run, bool inEditor)
                {
                    string chord = Chord(key, shift, ctrl);
                    // Some things have two keys, so the usual key is part of what names each.
                    if (!taken.Add(context + "/" + name + " " + chord)) return;
                    list.Add(new Bindable { Entry = new KeyBindings.Entry(set + context, name + " " + chord, chord), Name = name, Run = run, InEditor = inEditor });
                }
                void Tools(string context, (KeyCode key, Tool tool)[] keys)
                {
                    foreach (var (key, picked) in keys)
                    {
                        var which = picked;
                        // The editor has only some of the tools.
                        Add(context, ToolNames[(int)which], key, false, false,
                            () => PressToolKey(which), Array.IndexOf(EditorTools, which) >= 0);
                    }
                }

                if (usual)
                {
                    foreach (var (which, _) in BuildBarButtons) Tools("bar " + which, KeysOn(which));
                    Tools("tools", AnywhereKeys);
                }
                else Tools("tools", LetterKeys);
                foreach (var shortcut in usual ? OpenTtdKeys() : OwnKeys())
                {
                    // The editor has only a few of the windows: zooming, the map, options and saving.
                    bool editor = usual && (shortcut.Name == "Zoom in" || shortcut.Name == "Zoom out" || shortcut.Name == "Game options"
                        || shortcut.Name == "Save game" || (shortcut.Name == "Map" && !shortcut.Shift));
                    Add("windows", shortcut.Name, shortcut.Key, shortcut.Shift, shortcut.Ctrl, shortcut.Run, editor);
                }
                foreach (var shortcut in OtherKeys())
                {
                    Add("windows", shortcut.Name, shortcut.Key, shortcut.Shift, shortcut.Ctrl, shortcut.Run, shortcut.Name.StartsWith("Screenshot") || shortcut.Name == ReportName);
                }
                keyHints.Clear();
                return bound = list;
            }
        }

        private readonly Dictionary<string, string> keyHints = new Dictionary<string, string>();
        private Bar keyHintsBar;

        /// <summary>A button's name with its shortcut key after it, if it has one.</summary>
        private string WithKey(string name)
        {
            var all = Bound;
            // Which key does a thing can differ from one toolbar to another.
            if (keyHintsBar != bar)
            {
                keyHints.Clear();
                keyHintsBar = bar;
            }
            if (keyHints.TryGetValue(name, out var hint)) return hint;
            hint = name;
            // These buttons pick a tool that the key list calls by another name.
            var listed = name == T("Autorail") ? T("Rail") : name == T("Autoroad") ? T("Road") : name == T("Autotram") ? T("Tramway") : name;
            foreach (var one in all)
            {
                var context = one.Entry.Context.Substring(one.Entry.Context.IndexOf(' ') + 1);
                if (context.StartsWith("bar ") && context.Substring(4) != bar.ToString()) continue;
                var key = bindings.KeyOf(one.Entry);
                if (key == "" || T(one.Name) != listed) continue;
                hint = $"{name} ({ChordName(key)})";
                break;
            }
            return keyHints[name] = hint;
        }

        private void LoadKeys()
        {
            bindings.Read(playerOptions.keys);
            keyHints.Clear();
        }

        private void KeepKeys()
        {
            keyHints.Clear();
            playerOptions.keys = bindings.Write();
            SavePlayerOptions();
        }

        /// <summary>True while a text box has the keyboard, so that letters only type.</summary>
        internal static bool Typing { get; private set; }
        /// <summary>The text box last given the keyboard.</summary>
        private static int textControl;

        private void HandleShortcuts(Event e)
        {
            if (listening != null && Find(Window.Keys) == null) listening = null;
            if (listening != null)
            {
                Typing = true;
                TakeNewKey(e);
                return;
            }
            Typing = signTile.HasValue || (textControl != 0 && GUIUtility.keyboardControl == textControl);
            // A click on the map takes the keyboard back from a text box.
            if (e.type == EventType.MouseDown && !OverUi(e.mousePosition) && Typing && !signTile.HasValue)
            {
                textControl = 0;
                GUIUtility.keyboardControl = 0;
            }
            if (e.type != EventType.KeyDown || Typing || e.keyCode == KeyCode.None) return;

            var key = Plain(e.keyCode);
            bool ctrl = e.control || e.command;
            string chord = Chord(key, e.shift, ctrl);
            // A plus sign takes the Shift key on many keyboards.
            string also = key == KeyCode.Equals && e.shift ? Chord(key, false, ctrl) : null;
            foreach (var one in Bound)
            {
                // Only the open toolbar's keys are heard among those of the toolbars.
                int at = one.Entry.Context.IndexOf(' ') + 1;
                if (string.CompareOrdinal(one.Entry.Context, at, "bar ", 0, 4) == 0 && one.Entry.Context.Substring(at + 4) != bar.ToString()) continue;
                string its = bindings.KeyOf(one.Entry);
                if (its != chord && (also == null || its != also)) continue;
                if (simulation.Editing && !one.InEditor) continue;
                one.Run();
                e.Use();
                return;
            }
        }

        private static KeyCode Plain(KeyCode key) => key == KeyCode.KeypadPlus || key == KeyCode.Plus ? KeyCode.Equals : key == KeyCode.KeypadMinus ? KeyCode.Minus : key;

        private void TakeNewKey(Event e)
        {
            if (e.type != EventType.KeyDown) return;
            // Keys also arrive a second time as the letter they type, and Shift and the like come alone first.
            var key = Plain(e.keyCode);
            e.Use();
            if (key == KeyCode.None || (key >= KeyCode.RightShift && key <= KeyCode.LeftWindows) || key == KeyCode.AltGr) return;
            var target = listening;
            listening = null;
            if (key == KeyCode.Escape) return;
            var chord = Chord(key, e.shift, e.control || e.command);
            var all = Bound.ConvertAll(b => b.Entry);
            var lost = bindings.Assign(all, target.Entry, chord);
            KeepKeys();
            if (lost.Count > 0) message = $"{ChordName(chord)}: {T("taken from")} {T(Bound.Find(b => b.Entry.Context == lost[0].Context && b.Entry.Id == lost[0].Id).Name)}";
            else
            {
                var other = Bound.Find(b => b != target && bindings.KeyOf(b.Entry) == chord);
                if (other != null) message = $"{ChordName(chord)}: {T("also used by")} {T(other.Name)}";
            }
        }

        private void DrawKeys()
        {
            bool usual = playerOptions.openTtdKeys;
            string arrows = T("Arrow keys");
            GUILayout.Label($"{(usual ? arrows : "W A S D, " + arrows)}: {T("move")}");
            GUILayout.Label($"Esc: {T("Menu")}");
            GUILayout.Label(T("Click a key to change it, then press the new one. Esc leaves it as it was."));
            if (Small("Reset all"))
            {
                bindings.Reset();
                KeepKeys();
            }
            string shown = null;
            foreach (var one in Bound)
            {
                var context = one.Entry.Context.Substring(one.Entry.Context.IndexOf(' ') + 1);
                if (context != shown)
                {
                    shown = context;
                    GUILayout.Space(6f);
                    if (context == "tools") GUILayout.Label(T("Tools"));
                    else if (context == "windows") GUILayout.Label(T("Windows and the view"));
                    else if (Enum.TryParse(context.Substring(4), out Bar which)) GUILayout.Label($"{T("While this is open")}: {T(BarName(which))}");
                }
                GUILayout.BeginHorizontal();
                GUILayout.Label(T(one.Name));
                GUILayout.FlexibleSpace();
                string label = listening == one ? T("Press a key") : ChordName(bindings.KeyOf(one.Entry));
                if (GUILayout.Button(label, GUILayout.Width(110f))) listening = listening == one ? null : one;
                // Always there, so that the rows keep their shape.
                GUI.enabled = bindings.KeyOf(one.Entry) != "";
                if (GUILayout.Button("x", GUILayout.ExpandWidth(false)))
                {
                    bindings.Assign(new KeyBindings.Entry[0], one.Entry, "");
                    KeepKeys();
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
        }
    }
}
