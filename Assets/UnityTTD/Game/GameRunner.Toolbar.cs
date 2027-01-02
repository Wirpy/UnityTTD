using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The main toolbar across the top, its drop-down menus, and the status bar along the bottom,
    /// laid out as in OpenTTD.
    /// </summary>
    public partial class GameRunner
    {
        private const float ToolButton = 28f;
        private const float ToolGap = 8f;
        private const float BarHeight = 30f;
        private const float StatusHeight = 24f;
        private const float MessageSeconds = 10f;
        private const float MenuRow = 24f;

        private sealed class ToolbarButton
        {
            public string Icon, Name;
            public bool Down, Off;
            public Action<Rect> Press;
        }

        private struct Choosable
        {
            public string Text;
            public bool Ticked;
            public Action Run;
        }

        private float toolbarBottom = BarHeight;
        private readonly List<Rect> bars = new List<Rect>();
        /// <summary>The open drop-down menu, or null.</summary>
        private List<Choosable> menu;
        private Rect menuArea;
        private string menuName;
        /// <summary>The menu that the mouse press now under way shut.</summary>
        private string justShut;
        /// <summary>Set when the button just pressed has a drop-down.</summary>
        private bool dropped;
        private string seenMessage = "";
        private float messageAt;

        private bool OverBars(Vector2 point) => bars.Exists(b => b.Contains(point)) || (menu != null && menuArea.Contains(point));
        private bool OverBars(Rect area) => bars.Exists(b => b.Overlaps(area));

        private static ToolbarButton Button(string icon, string name, Action<Rect> press, bool down = false, bool off = false) =>
            new ToolbarButton { Icon = icon, Name = T(name), Press = press, Down = down, Off = off };

        private static Choosable Item(string text, Action run, bool ticked = false) => new Choosable { Text = T(text), Run = run, Ticked = ticked };

        private void Drop(string name, Rect under, params Choosable[] items)
        {
            dropped = true;
            // Pressed while its own menu was open, which that press shut.
            if (justShut == name)
            {
                justShut = null;
                return;
            }
            menuName = name;
            menu = new List<Choosable>(items);
            float width = 120f;
            var style = GUI.skin.button;
            foreach (var item in items) width = Mathf.Max(width, style.CalcSize(new GUIContent("✓ " + item.Text)).x + 16f);
            menuArea = new Rect(Mathf.Clamp(under.x, 0f, Mathf.Max(0f, ScreenW - width)), under.yMax, width, items.Length * MenuRow + 4f);
        }

        private void Zoom(float factor)
        {
            var orbit = Orbit();
            if (orbit != null) orbit.Zoom(factor);
        }

        /// <summary>The buttons from left to right; null leaves a gap between groups, as in OpenTTD.</summary>
        private List<ToolbarButton> ToolbarButtons()
        {
            bool editing = simulation.Editing;
            var buttons = new List<ToolbarButton>();
            if (!editing)
            {
                // Only the host of a shared game sets its speed.
                buttons.Add(Button("pause", Joined ? "The host sets the speed." : "Pause", _ => speed = speed == 0f ? 1f : 0f, speed == 0f, Joined));
                buttons.Add(Button("fast", "Fast forward", at => Drop("speed", at,
                    Array.ConvertAll(Speeds, one => Item($"{one}x speed", () => speed = one))), speed > 1f, Joined));
            }
            buttons.Add(Button("menu", "Options", at => Drop("options", at,
                Item("Game options", () => Show(Screens.Options)),
                Item("Game settings", () => Show(Screens.Rules)),
                Item("Town names", () => { playerOptions.townNames = !playerOptions.townNames; SavePlayerOptions(); }, playerOptions.townNames),
                Item("Station names", () => { playerOptions.stationNames = !playerOptions.stationNames; SavePlayerOptions(); }, playerOptions.stationNames),
                Item("Waypoint names", () => { playerOptions.waypointNames = !playerOptions.waypointNames; SavePlayerOptions(); }, playerOptions.waypointNames),
                Item("Rivals' names and signs", () => { playerOptions.rivalSigns = !playerOptions.rivalSigns; SavePlayerOptions(); }, playerOptions.rivalSigns),
                Item("Industry names", () => { playerOptions.industryNames = !playerOptions.industryNames; SavePlayerOptions(); }, playerOptions.industryNames),
                Item("Waiting cargo and loads", () => { playerOptions.cargoLabels = !playerOptions.cargoLabels; SavePlayerOptions(); }, playerOptions.cargoLabels),
                Item("See-through options", () => Toggle(Window.SeeThrough)),
                Item("Underground view", ToggleUnderground, underground),
                Item("Smoke and explosions", () => { playerOptions.effects = !playerOptions.effects; SavePlayerOptions(); }, playerOptions.effects))));
            buttons.Add(Button("save", "Save, load or quit", at =>
            {
                var items = new List<Choosable> { Item(editing ? "Save scenario" : "Save game", () => OpenSaves(Screens.Save)) };
                if (!editing && !Joined) items.Add(Item("Load game", () => OpenSaves(Screens.Load)));
                items.Add(Item("Menu (Esc)", () => Show(Screens.Pause)));
                Drop("save", at, items.ToArray());
            }));
            buttons.Add(null);
            buttons.Add(Button("map", "Map", at => Drop("map", at,
                Item("Map", () => Toggle(Window.Map), Find(Window.Map) != null),
                Item("Extra viewport", () => OpenExtraView()),
                Item("Sign list", () => Toggle(Window.Signs))), Find(Window.Map) != null));
            if (!editing)
            {
                buttons.Add(Button("towns", "Towns", _ => Toggle(Window.Towns)));
                buttons.Add(Button("subsidies", "Subsidies", _ => Toggle(Window.Subsidies)));
                buttons.Add(Button("stations", "Stations", _ => Toggle(Window.Stations)));
                buttons.Add(null);
                buttons.Add(Button("finances", "Finances (right click: other companies)", at => PressCompanyButton(Window.Finances, at)));
                buttons.Add(Button("companies", "Your company (right click: all companies)", at => PressCompanyButton(Window.Company, at,
                    Item("Company League Table", () => Open(Window.League)),
                    Item("Detailed Performance Rating", () => Open(Window.Rating)),
                    Item("Goals", () => Open(Window.Goals)))));
                buttons.Add(Button("graphs", "Graphs", at =>
                {
                    var items = new List<Choosable>();
                    for (int i = 0; i < GraphNames.Length; i++)
                    {
                        int which = i;
                        items.Add(Item(GraphTitles[which], () => ShowGraph(which), Find(Window.Graphs) != null && graph == which));
                    }
                    Drop("graphs", at, items.ToArray());
                }));
                buttons.Add(Button("industries", "Industries", at => Drop("industries", at,
                    Item("Industries", () => Open(Window.Industries)),
                    Item("Industry chain", () => Open(Window.Chain)))));
                buttons.Add(null);
                buttons.Add(Button("train", "Trains", _ => ShowVehicleList(VehicleKind.Train)));
                buttons.Add(Button("road_vehicles", "Road vehicles", _ => ShowVehicleList(VehicleKind.Bus)));
                buttons.Add(Button("ship", "Ships", _ => ShowVehicleList(VehicleKind.Ship)));
                buttons.Add(Button("aircraft", "Aircraft", _ => ShowVehicleList(VehicleKind.Aircraft)));
            }
            buttons.Add(null);
            buttons.Add(Button("zoom_in", "Zoom in", _ => Zoom(0.8f)));
            buttons.Add(Button("zoom_out", "Zoom out", _ => Zoom(1.25f)));
            buttons.Add(null);
            if (editing)
            {
                buttons.Add(Button("landscaping", "Scenario editor", _ => Toggle(Window.Editor), Find(Window.Editor) != null));
                buttons.Add(Button("build_road", "Editing tools", _ => ToggleBar(Bar.Editor), openBars.Contains(Bar.Editor)));
            }
            else
            {
                foreach (var (kind, icon) in BuildBarButtons)
                {
                    var which = kind;
                    buttons.Add(Button(icon, BarName(which), _ => ToggleBar(which), openBars.Contains(which)));
                }
            }
            buttons.Add(null);
            buttons.Add(Button("music", "Sound and music", at => Drop("music", at,
                Item("Music", () => { sounds.Options.music = !sounds.Options.music; sounds.SaveOptions(); }, sounds.Options.music),
                Item("Next tune", () => music.Next()),
                Item("Music player", () => Open(Window.Music)),
                Item("Sound options", () => Show(Screens.Options)))));
            if (!editing) buttons.Add(Button("news", "News", _ => Toggle(Window.News)));
            buttons.Add(Button("query", "Help", at => Drop("help", at,
                Item("Land information", () => PickTool(Tool.Query), tool == Tool.Query),
                Item("Shortcut keys", () => Toggle(Window.Keys)),
                Item("Frame rate", () => Toggle(Window.Performance), Find(Window.Performance) != null),
                Item("Frame rate counter", ToggleFrameCounter, playerOptions.frameCounter),
                Item("Screenshot", () => TakeScreenshot(withPanels: false)),
                Item("Whole map screenshot", TakeMapScreenshot),
                Item("Screenshot with panels", () => TakeScreenshot(withPanels: true)),
                Item(ReportName, AskForReport))));
            return buttons;
        }

        private void DrawToolbar()
        {
            bars.Clear();
            var buttons = ToolbarButtons();
            // A narrow screen takes the toolbar in more than one row, broken between groups.
            var rows = new List<List<ToolbarButton>> { new List<ToolbarButton>() };
            var widths = new List<float> { 0f };
            var group = new List<ToolbarButton>();
            buttons.Add(null);
            foreach (var button in buttons)
            {
                if (button != null)
                {
                    group.Add(button);
                    continue;
                }
                float wide = group.Count * ToolButton;
                int last = rows.Count - 1;
                if (rows[last].Count > 0 && widths[last] + ToolGap + wide > ScreenW)
                {
                    rows.Add(new List<ToolbarButton>());
                    widths.Add(0f);
                    last++;
                }
                if (rows[last].Count > 0)
                {
                    rows[last].Add(null);
                    widths[last] += ToolGap;
                }
                rows[last].AddRange(group);
                widths[last] += wide;
                group.Clear();
            }

            var panel = panels[(int)Tint.Grey];
            for (int row = 0; row < rows.Count; row++)
            {
                float x = Mathf.Round((ScreenW - widths[row]) / 2f), y = row * BarHeight;
                var whole = new Rect(x - 2f, y, widths[row] + 4f, BarHeight);
                GUI.Box(whole, GUIContent.none, panel);
                bars.Add(whole);
                foreach (var button in rows[row])
                {
                    if (button == null)
                    {
                        x += ToolGap;
                        continue;
                    }
                    var area = new Rect(x, y + 1f, ToolButton, ToolButton);
                    GUI.enabled = !button.Off;
                    if (IconButtonAt(area, button.Icon, button.Name, button.Down, barButtons[(int)Tint.Grey]))
                    {
                        // Any button but one with a drop-down shuts the menu that is open.
                        dropped = false;
                        button.Press(area);
                        if (!dropped) menu = null;
                        sounds.Play(SoundId.Click);
                    }
                    GUI.enabled = true;
                    x += ToolButton;
                }
            }
            toolbarBottom = rows.Count * BarHeight;
        }

        /// <summary>The mouse in the units of the interface, for use before those are in force.</summary>
        private static Vector2 MousePlace(Event e) => e.mousePosition / uiScale;

        /// <summary>A click anywhere else shuts the drop-down menu. Called before anything is drawn.</summary>
        private void CloseMenuOnClick(Event e)
        {
            if (e.type == EventType.MouseDown) justShut = null;
            if (menu == null) return;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                menu = null;
                e.Use();
                return;
            }
            if (e.type != EventType.MouseDown || menuArea.Contains(MousePlace(e))) return;
            justShut = menuName;
            menu = null;
        }

        private void DrawMenuList()
        {
            if (menu == null) return;
            var shown = menu;
            GUI.Window(MenuWindowId, menuArea, _ =>
            {
                for (int i = 0; i < shown.Count; i++)
                {
                    var area = new Rect(2f, 2f + i * MenuRow, menuArea.width - 4f, MenuRow);
                    if (!GUI.Button(area, (shown[i].Ticked ? "✓ " : "") + shown[i].Text)) continue;
                    menu = null;
                    shown[i].Run();
                    sounds.Play(SoundId.Click);
                }
            }, GUIContent.none, panels[(int)Tint.Grey]);
            GUI.BringWindowToFront(MenuWindowId);
        }

        private const int MenuWindowId = 1, TipWindowId = 2, PaperWindowId = 3, CarriedWindowId = 4;

        private void DrawStatusBar()
        {
            float width = Mathf.Min(640f, ScreenW - 8f);
            var whole = new Rect(Mathf.Round((ScreenW - width) / 2f), ScreenH - StatusHeight, width, StatusHeight);
            GUI.Box(whole, GUIContent.none, panels[(int)Tint.Grey]);
            bars.Add(whole);
            var style = barButtons[(int)Tint.Grey];
            const float side = 140f;
            var date = new Rect(whole.x + 1f, whole.y + 1f, side, StatusHeight - 2f);
            var money = new Rect(whole.xMax - side - 1f, date.y, side, date.height);
            var middle = new Rect(date.xMax, date.y, money.x - date.xMax, date.height);

            GUI.Box(date, $"{simulation.Calendar.Date:d MMM yyyy}", style);
            string words = speed == 0f && !Joined ? T("Paused") : Watching ? T("You are watching.")
                : LatestNews() ?? (simulation.Economy.InRecession ? T("Recession: industries send out half as much.") : "");
            // Words too long for their place go past sideways, as on the television news.
            float wide = style.CalcSize(new GUIContent(words)).x;
            bool slides = wide > middle.width - 8f;
            if (GUI.Button(middle, slides ? "" : words, style) && !simulation.Editing) Toggle(Window.News);
            if (slides) DrawTicker(new Rect(middle.x + 4f, middle.y, middle.width - 8f, middle.height), words, wide);
            if (GUI.Button(money, Money(MyCompany.Money), style) && !simulation.Editing) ToggleCompanyWindow(Window.Finances, localCompany);

            DrawMessage(whole.y);
        }

        /// <summary>The words now sliding past in the status bar, and when they began.</summary>
        private string tickerWords;
        private float tickerSince;
        private GUIStyle tickerStyle;
        /// <summary>How fast they go, how long the start stands still first, and the room before they come round again.</summary>
        private const float TickerSpeed = 45f, TickerRest = 1.5f, TickerGap = 60f;

        private void DrawTicker(Rect area, string words, float wide)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (words != tickerWords)
            {
                tickerWords = words;
                tickerSince = Time.unscaledTime;
            }
            if (tickerStyle == null) tickerStyle = new GUIStyle(oneLine) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Overflow };
            float round = wide + TickerGap;
            float slid = Mathf.Repeat(Mathf.Max(0f, Time.unscaledTime - tickerSince - TickerRest) * TickerSpeed, round);
            GUI.BeginGroup(area);
            for (float x = -slid; x < area.width; x += round) GUI.Label(new Rect(x, 0f, wide, area.height), words, tickerStyle);
            GUI.EndGroup();
        }

        /// <summary>What the last action had to say, above the status bar for a few seconds.</summary>
        private void DrawMessage(float above)
        {
            if (message != seenMessage)
            {
                seenMessage = message;
                messageAt = Time.unscaledTime;
            }
            else if (Event.current.type == EventType.Layout && !string.IsNullOrEmpty(message) && Time.unscaledTime - messageAt > MessageSeconds)
            {
                message = seenMessage = "";
            }

            if (MyCompany.Closed)
            {
                var again = new Rect((ScreenW - 360f) / 2f, above - 30f, 360f, 28f);
                bars.Add(again);
                if (GUI.Button(again, T("Your company is gone. Start a new company"))) Do(new RestartCompanyCommand(), r => message = r.Error ?? "A fresh start.");
                above = again.y;
            }
            var offer = simulation.Editing || MyCompany.Closed ? null : simulation.OfferFor(localCompany);
            if (offer != null)
            {
                var take = new Rect((ScreenW - 520f) / 2f, above - 30f, 520f, 28f);
                bars.Add(take);
                if (GUI.Button(take, $"Offered to you first, for {simulation.Duration(offer.DaysLeft)} more: {offer.Model}. Click to take it."))
                {
                    var model = offer.Model;
                    Do(new AcceptOfferCommand(model), r => message = r.Error ?? $"You can buy the {model}.");
                }
                above = take.y;
            }
            if (string.IsNullOrEmpty(message)) return;
            var content = new GUIContent(Units.Sums(message, currency));
            float width = Mathf.Min(520f, nameStyle.CalcSize(content).x + 4f);
            var style = new GUIStyle(nameStyle) { wordWrap = true };
            float height = style.CalcHeight(content, width);
            GUI.Box(new Rect((ScreenW - width) / 2f, above - height - 4f, width, height), content, style);
        }
    }
}
