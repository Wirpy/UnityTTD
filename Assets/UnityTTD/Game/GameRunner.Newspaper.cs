using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Big events, shown as a newspaper that slides up from the bottom, as in OpenTTD: a headline,
    /// the date, and a view of where it happened or a picture of the new model. Advice about the
    /// player's own vehicles stays in the status bar.
    /// </summary>
    public partial class GameRunner
    {
        private const float PaperSeconds = 14f, PaperSlide = 0.5f;
        private const float PaperWidth = 430f, PaperPicture = 150f;
        private const int MostPapers = 4;

        private readonly List<NewsItem> papers = new List<NewsItem>();
        private int papersSeen;
        /// <summary>When the paper on show came up.</summary>
        private float paperSince;
        private Rect paperArea;
        private VehicleView paperView;

        /// <summary>News from before this game was on screen is old news.</summary>
        private void ResetPapers()
        {
            papers.Clear();
            papersSeen = simulation.NewsPosted;
            paperSince = Time.unscaledTime;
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
                if (papers.Count == 0) paperSince = Time.unscaledTime;
                papers.Add(item);
            }
            // After a rush only the latest are worth reading. The one on show stays.
            while (papers.Count > MostPapers) papers.RemoveAt(1);
            if (papers.Count > 0 && Time.unscaledTime - paperSince > PaperSeconds) NextPaper();
        }

        private void NextPaper()
        {
            papers.RemoveAt(0);
            paperSince = Time.unscaledTime;
        }

        private void UpdatePaperView()
        {
            CollectPapers();
            var place = papers.Count > 0 ? papers[0].Tile : null;
            if (!place.HasValue)
            {
                paperView?.Dispose();
                paperView = null;
                return;
            }
            if (paperView == null) paperView = new VehicleView(transform);
            paperView.Fit((int)((PaperWidth - 24f) * uiScale), (int)(PaperPicture * uiScale));
            var centre = new Vector3(place.Value.X + 0.5f, 0f, place.Value.Y + 0.5f);
            centre.y = world.GroundHeight(centre);
            paperView.Watch(centre);
        }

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

        private void DrawPaper()
        {
            if (papers.Count == 0) return;
            var item = papers[0];
            var kind = VehicleKind.Train;
            int? model = item.Tile.HasValue ? null : PictureInText(item.Text, out kind);
            float width = Mathf.Min(PaperWidth, ScreenW - 8f);
            var words = new GUIContent(Units.Sums(item.Text, currency));
            float text = headline.CalcHeight(words, width - 24f);
            float picture = item.Tile.HasValue ? PaperPicture : model.HasValue ? 84f : 0f;
            float height = 34f + text + picture + (picture > 0f ? 20f : 12f);
            float up = Mathf.Clamp01((Time.unscaledTime - paperSince) / PaperSlide);
            paperArea = new Rect(Mathf.Round((ScreenW - width) / 2f), Mathf.Round(ScreenH - StatusHeight - height * up), width, height);

            GUI.Window(PaperWindowId, paperArea, _ =>
            {
                bool put = Event.current.type == EventType.MouseDown && Event.current.button == 1;
                if (put) Event.current.Use();
                if (GUI.Button(new Rect(5f, 5f, 18f, 18f), "x", closeBox) || put)
                {
                    NextPaper();
                    sounds.Play(SoundId.Click);
                    return;
                }
                GUI.Label(new Rect(30f, 5f, width - 60f, 20f), T("The Transport Times"), paperDate);
                GUI.Label(new Rect(width - 116f, 5f, 108f, 20f), $"{item.Date:d MMM yyyy}", paperDate);
                GUI.Box(new Rect(8f, 26f, width - 16f, 2f), GUIContent.none);
                GUI.Label(new Rect(12f, 30f, width - 24f, text), words, headline);
                var place = new Rect(12f, 36f + text, width - 24f, picture);
                if (item.Tile.HasValue)
                {
                    if (paperView != null) GUI.DrawTexture(place, paperView.Picture);
                    if (!GUI.Button(new Rect(0f, 28f, width, height - 28f), new GUIContent("", T("Show")), GUIStyle.none)) return;
                    Look(item.Tile.Value);
                    sounds.Play(SoundId.Click);
                }
                else if (model.HasValue && Event.current.type == EventType.Repaint)
                {
                    // Three times its size, as a photograph.
                    var size = PictureSize(model.Value);
                    float scale = Mathf.Max(1f, Mathf.Floor(Mathf.Min(3f, picture / size.y)));
                    DrawVehicleEnlarged(new Rect(Mathf.Round(place.center.x - size.x * scale / 2f), Mathf.Round(place.center.y - size.y * scale / 2f),
                        size.x * scale, size.y * scale), model.Value, LiveryOf(localCompany, kind));
                }
                NoteTooltip();
            }, GUIContent.none, paper);
            GUI.BringWindowToFront(PaperWindowId);
        }
    }
}
