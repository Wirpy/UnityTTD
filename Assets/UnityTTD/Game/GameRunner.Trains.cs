using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>What trains have aboard, and refitting them.</summary>
    public partial class GameRunner
    {
        private bool OverUi(Vector2 point) => OverBars(point) || OverWindows(point) || OverPaper(point) || (ChatShown && ChatArea.Contains(point));

        private void SendWaiting()
        {
            foreach (var (command, done) in waiting) Do(command, done);
            waiting.Clear();
        }

        /// <summary>
        /// Changes to what the panel lists, made once it has been drawn: a list that changes
        /// halfway through upsets Unity's layout.
        /// </summary>
        private readonly List<(Command, System.Action<CommandResult>)> waiting = new List<(Command, System.Action<CommandResult>)>();

        private void Later(Command command, System.Action<CommandResult> done) => waiting.Add((command, done));

        private string WagonName(string cargoId) =>
            string.IsNullOrEmpty(cargoId) ? "Passengers" : simulation.Cargo.Content.Cargo(cargoId).name;

        /// <summary>What a train has aboard, one line for each kind of carriage or wagon.</summary>
        private void DrawLoads(Train train)
        {
            int seats = simulation.Seats(train);
            if (seats > 0) GUILayout.Label($"Passengers: {train.Passengers} of {seats}");
            foreach (var type in simulation.Cargo.Content.cargo)
            {
                int load = type.id == "mail" ? train.EngineMailLoad : 0, room = type.id == "mail" ? train.EngineMailRoom : 0;
                foreach (var wagon in train.Wagons)
                {
                    if (wagon.CargoId != type.id) continue;
                    load += wagon.Load;
                    room += simulation.WagonCapacity(wagon, train.RailType);
                }
                if (room > 0) GUILayout.Label($"{type.name}: {load} of {room}");
            }
        }

        /// <summary>How far the train in the refit window is slid along.</summary>
        private const float RefitStrip = 24f;

        /// <summary>
        /// Refitting a train, as in OpenTTD: the train along the top with the cars to be refitted
        /// framed, all of them to begin with. A click picks one, a drag several and Ctrl+click one
        /// and all behind it; under it the cargoes, what that would hold and cost, and the button.
        /// </summary>
        private void DrawTrainRefit(Train train)
        {
            if (train.State != TrainState.InDepot)
            {
                GUILayout.Label(T("A train is refitted in a depot."));
                return;
            }
            var shown = current;
            // As it was when this event began, so that a click does not change the layout halfway.
            int last = train.Cars - 1;
            int from = shown.RefitFrom < 0 ? 0 : Mathf.Min(Mathf.Min(shown.RefitFrom, shown.RefitTo), last);
            int to = shown.RefitFrom < 0 ? last : Mathf.Min(Mathf.Max(shown.RefitFrom, shown.RefitTo), last);
            string cargo = shown.RefitCargo;

            DrawRefitStrip(train, from, to);

            int cars = 0;
            var wanted = new List<string>();
            bool changes = false;
            for (int i = 0; i < train.Wagons.Count; i++)
            {
                var wagon = train.Wagons[i];
                bool picked = !wagon.IsEngine && i + 1 >= from && i + 1 <= to;
                if (picked) cars++;
                wanted.Add(picked && cargo != null ? cargo : wagon.CargoId);
                changes |= picked && cargo != null && cargo != wagon.CargoId;
            }

            GUILayout.Label(T("Select cargo type to carry:"));
            bool refit = false;
            if (cars == 0) GUILayout.Label(T("What is picked carries nothing."));
            else
            {
                var kinds = new List<string> { "" };
                foreach (var type in simulation.Cargo.Content.cargo) kinds.Add(type.id);
                foreach (var kind in kinds)
                {
                    bool on = GUILayout.Toggle(kind == cargo, T(WagonName(kind)), GUI.skin.button);
                    // A press changes the answer, on the picked one too.
                    if (on == (kind == cargo)) continue;
                    shown.RefitCargo = kind;
                    // A double click on a cargo refits at once.
                    refit = kind == cargo && Event.current.clickCount == 2;
                }
            }

            string words = "";
            if (cars > 0 && cargo != null)
            {
                int room = cars * simulation.WagonCapacity(cargo, train.RailType);
                var cost = changes ? simulation.Price(simulation.TrainRefitPrice(train, wanted)) : 0;
                words = $"{T("New capacity")}: {room} {(cargo == "" ? T("Passengers").ToLowerInvariant() : CargoWord(cargo))}\n{T("Cost of refit")}: {Money(cost)}";
            }
            GUILayout.Label(words, GUILayout.MinHeight(34f));
            bool was = GUI.enabled;
            GUI.enabled = was && changes;
            refit |= GUILayout.Button(T("Refit train"));
            GUI.enabled = was;
            if (!refit || !changes) return;
            bool whole = from == 0 && to == last;
            Do(new RefitTrainCommand(train, wanted), r =>
            {
                Report(r, "Refitted.");
                // With all of it refitted there is nothing more to do here.
                if (r.Ok && whole) shown.Closed = true;
            });
        }

        private void DrawRefitStrip(Train train, int from, int to)
        {
            var area = GUILayoutUtility.GetRect(10f, RefitStrip, GUILayout.ExpandWidth(true));
            var pictures = PicturesOf(train);
            var lefts = new List<float> { 0f };
            foreach (int picture in pictures) lefts.Add(lefts[lefts.Count - 1] + PictureSize(picture).x + 1f);
            float wide = lefts[lefts.Count - 1];
            var bar = GUILayoutUtility.GetRect(10f, 14f, GUILayout.ExpandWidth(true));
            if (wide > area.width) current.RefitSlid = GUI.HorizontalScrollbar(bar, current.RefitSlid, area.width, 0f, wide);
            float left = wide > area.width ? -Mathf.Clamp(current.RefitSlid, 0f, wide - area.width) : Mathf.Floor((area.width - wide) / 2f);

            var e = Event.current;
            int control = GUIUtility.GetControlID(FocusType.Passive);
            // Which car the mouse is on, or -1 before the train and the count after it.
            float at = e.mousePosition.x - area.x - left;
            int over = at < 0f ? -1 : 0;
            while (over >= 0 && over < pictures.Count && at >= lefts[over + 1]) over++;
            if (e.type == EventType.MouseDown && e.button == 0 && area.Contains(e.mousePosition))
            {
                if (over < 0 || over >= pictures.Count) current.RefitFrom = current.RefitTo = -1;
                else
                {
                    current.RefitFrom = over;
                    current.RefitTo = e.control || e.command ? pictures.Count - 1 : over;
                    if (!e.control && !e.command) GUIUtility.hotControl = control;
                }
                e.Use();
            }
            else if (GUIUtility.hotControl == control && e.type == EventType.MouseDrag)
            {
                current.RefitTo = Mathf.Clamp(over, 0, pictures.Count - 1);
                e.Use();
            }
            else if (GUIUtility.hotControl == control && e.rawType == EventType.MouseUp)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }
            if (e.type != EventType.Repaint) return;

            GUI.BeginGroup(area);
            var livery = LiveryOf(train.Owner, train.Kind);
            for (int i = 0; i < pictures.Count; i++) DrawVehiclePicture(left + lefts[i], RefitStrip - 5f, pictures[i], livery, Turned(train, i));
            var frame = new Rect(left + lefts[from] - 1f, 2f, lefts[to + 1] - lefts[from] + 1f, RefitStrip - 4f);
            var was = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(frame.x, frame.y, frame.width, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(frame.x, frame.yMax - 1f, frame.width, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(frame.x, frame.y, 1f, frame.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(frame.xMax - 1f, frame.y, 1f, frame.height), Texture2D.whiteTexture);
            GUI.color = was;
            GUI.EndGroup();
        }
    }
}
