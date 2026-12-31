using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Big events, as small cards of newsprint stacked at the right edge above the status bar: the
    /// date and the headline, with a picture of a new model. A click goes to where it happened.
    /// Advice about the player's own vehicles stays in the status bar.
    /// </summary>
    public partial class GameRunner
    {
        private const float PaperSeconds = 14f, PaperSlide = 0.3f;
        private const float PaperWidth = 240f, PaperModel = 48f;
        private const int MostPapers = 4;

        private readonly List<NewsItem> papers = new List<NewsItem>();
        /// <summary>When each card came up.</summary>
        private readonly Dictionary<NewsItem, float> paperSince = new Dictionary<NewsItem, float>();
        private int papersSeen;
        private Rect paperArea;
        private GUIStyle cardText;

        /// <summary>News from before this game was on screen is old news.</summary>
        private void ResetPapers()
        {
            papers.Clear();
            paperSince.Clear();
            papersSeen = simulation.NewsPosted;
        }

        private bool OverPaper(Vector2 point) => papers.Count > 0 && paperArea.Contains(point);

        private bool MakesThePaper(NewsItem item) => !playerOptions.TickerOnly(item.Kind);

        /// <summary>Takes in what is new and puts away what has been up long enough.</summary>
        private void CollectPapers()
        {
            int fresh = Mathf.Min(simulation.NewsPosted - papersSeen, simulation.News.Count);
            papersSeen = simulation.NewsPosted;
            for (int i = simulation.News.Count - fresh; i < simulation.News.Count; i++)
            {
                var item = simulation.News[i];
                if (!playerOptions.newspapers || simulation.Editing || !MakesThePaper(item) || !Shows(item)) continue;
                papers.Add(item);
                paperSince[item] = Time.unscaledTime;
            }
            while (papers.Count > MostPapers) PutAway(0);
            for (int i = papers.Count - 1; i >= 0; i--)
            {
                // One brought back from the news list has no time yet.
                if (!paperSince.TryGetValue(papers[i], out float since)) paperSince[papers[i]] = Time.unscaledTime;
                else if (Time.unscaledTime - since > PaperSeconds) PutAway(i);
            }
        }

        private void PutAway(int index)
        {
            paperSince.Remove(papers[index]);
            papers.RemoveAt(index);
        }

        /// <summary>Puts away the card that has been up longest.</summary>
        private void NextPaper() => PutAway(0);

        /// <summary>The picture of the model that a headline names, or null.</summary>
        private int? PictureInText(string text, out VehicleKind kind)
        {
            var settings = simulation.Settings;
            kind = VehicleKind.Train;
            foreach (var engine in settings.engines)
            {
                if (text.Contains(engine.name)) return WorldView.EngineModel(engine.name);
            }
            foreach (var type in settings.roadVehicles)
            {
                if (!text.Contains(type.name)) continue;
                kind = type.IsBus ? VehicleKind.Bus : VehicleKind.Truck;
                return type.IsBus ? WorldView.BusNumber(type.shape) : WorldView.TruckNumber(type.cargo, type.shape);
            }
            foreach (var type in settings.ships)
            {
                if (!text.Contains(type.name)) continue;
                kind = VehicleKind.Ship;
                return type.model;
            }
            foreach (var type in settings.planes)
            {
                if (!text.Contains(type.name)) continue;
                kind = VehicleKind.Aircraft;
                return type.model;
            }
            return null;
        }

        private float CardHeight(NewsItem item, out int? model, out VehicleKind kind)
        {
            kind = VehicleKind.Train;
            model = item.Tile.HasValue ? null : PictureInText(item.Text, out kind);
            float text = cardText.CalcHeight(new GUIContent(Units.Sums(item.Text, currency)), PaperWidth - 16f);
            return 24f + text + (model.HasValue ? PaperModel : 0f) + 4f;
        }

        private void DrawPaper()
        {
            if (papers.Count == 0) return;
            if (cardText == null) cardText = new GUIStyle(headline) { fontSize = 0, alignment = TextAnchor.UpperLeft };
            const float Gap = 3f;
            float height = 0f;
            foreach (var item in papers) height += CardHeight(item, out _, out _) + Gap;
            paperArea = new Rect(ScreenW - PaperWidth - 4f, ScreenH - StatusHeight - height, PaperWidth, height);

            GUI.Window(PaperWindowId, paperArea, _ =>
            {
                float y = height;
                // The newest lies at the bottom.
                for (int i = papers.Count - 1; i >= 0; i--)
                {
                    var item = papers[i];
                    float tall = CardHeight(item, out var model, out var kind);
                    y -= tall + Gap;
                    float since = paperSince.TryGetValue(item, out float came) ? Time.unscaledTime - came : PaperSlide;
                    // A new card slides in from the right.
                    var card = new Rect(PaperWidth * (1f - Mathf.Clamp01(since / PaperSlide)), y, PaperWidth, tall);
                    GUI.Box(card, GUIContent.none, paper);
                    bool put = Event.current.type == EventType.MouseDown && Event.current.button == 1 && card.Contains(Event.current.mousePosition);
                    if (put) Event.current.Use();
                    if (GUI.Button(new Rect(card.xMax - 21f, card.y + 3f, 18f, 18f), "x", closeBox) || put)
                    {
                        PutAway(i);
                        sounds.Play(SoundId.Click);
                        return;
                    }
                    GUI.Label(new Rect(card.x + 8f, card.y + 3f, card.width - 34f, 20f), $"{item.Date:d MMM yyyy}", paperDate);
                    float text = tall - 28f - (model.HasValue ? PaperModel : 0f);
                    GUI.Label(new Rect(card.x + 8f, card.y + 22f, card.width - 16f, text), Units.Sums(item.Text, currency), cardText);
                    if (item.Tile.HasValue)
                    {
                        if (!GUI.Button(card, new GUIContent("", T("Show")), GUIStyle.none)) continue;
                        Look(item.Tile.Value);
                        sounds.Play(SoundId.Click);
                    }
                    else if (model.HasValue && Event.current.type == EventType.Repaint)
                    {
                        // Twice its size, where the card has room.
                        var size = PictureSize(model.Value);
                        if (size.x * 2f <= card.width - 16f && size.y * 2f <= PaperModel) size *= 2f;
                        DrawVehicleEnlarged(new Rect(Mathf.Round(card.center.x - size.x / 2f), Mathf.Round(card.yMax - PaperModel / 2f - 2f - size.y / 2f),
                            size.x, size.y), model.Value, LiveryOf(localCompany, kind));
                    }
                }
                NoteTooltip();
            }, GUIContent.none, GUIStyle.none);
            GUI.BringWindowToFront(PaperWindowId);
        }
    }
}
