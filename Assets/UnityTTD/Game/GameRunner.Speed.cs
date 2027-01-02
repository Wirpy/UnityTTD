using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The speed of the game: what sets it, and the row of buttons by the status bar that always
    /// shows which one is on. OpenTTD has one fast forward button; we show every speed.
    /// </summary>
    public partial class GameRunner
    {
        /// <summary>The fast forward speed: what Tab and the fast forward button turn on.</summary>
        private int fastSpeed = 4;
        /// <summary>What the game ran at before it was paused.</summary>
        private float pausedSpeed = 1f;
        /// <summary>The speed last drawn, and since when.</summary>
        private float shownSpeed;
        private float shownSpeedSince;

        private const float SpeedButton = 36f;

        private void SetSpeed(float chosen)
        {
            if (Joined) return;
            if (chosen > 1f) fastSpeed = (int)chosen;
            speed = chosen;
        }

        private void TogglePause()
        {
            if (Joined) return;
            if (speed > 0f)
            {
                pausedSpeed = speed;
                speed = 0f;
            }
            else speed = pausedSpeed;
        }

        private void ToggleFastForward() => SetSpeed(speed > 1f ? 1f : fastSpeed);

        private void KeyFastForward()
        {
            if (Joined) return;
            ToggleFastForward();
            message = speed > 1f ? $"{T("Fast forward")} {speed:0}x" : T("Normal speed");
        }

        /// <summary>Changes the fast forward speed, at once if fast forward is on, and else for the next time.</summary>
        private void KeyFastSpeed(int chosen)
        {
            if (Joined) return;
            fastSpeed = chosen;
            if (speed > 1f) speed = chosen;
            message = $"{T("Fast forward")} {chosen}x" + (speed > 1f ? "" : ". " + T("Tab turns it on."));
        }

        /// <summary>Draws the speeds beside the status bar, or over it on a narrow screen. Gives the top of what lies there.</summary>
        private float DrawSpeedBar(Rect status)
        {
            // A player who has joined a game has no say in its speed, and the editor has no fast forward.
            if (Joined || simulation.Editing) return status.y;
            if (speed != shownSpeed)
            {
                shownSpeed = speed;
                shownSpeedSince = Time.unscaledTime;
            }

            float wide = (GameSpeed.Choices.Length + 1) * SpeedButton + 2f;
            bool beside = status.xMax + 4f + wide <= ScreenW;
            var bar = new Rect(beside ? status.xMax + 4f : status.xMax - wide, beside ? status.y : status.y - status.height - 2f, wide, status.height);
            GUI.Box(bar, GUIContent.none, panels[(int)Tint.Grey]);
            bars.Add(bar);

            var area = new Rect(bar.x + 1f, bar.y + 1f, SpeedButton, bar.height - 2f);
            if (GUI.Button(area, new GUIContent("II", T("Pause")), barButtons[(int)(speed == 0f ? Tint.Green : Tint.Grey)])) TogglePause();
            foreach (int one in GameSpeed.Choices)
            {
                area.x += SpeedButton;
                // The fast forward speed is marked while it is not the one running, to show what Tab will do.
                var tint = speed == one ? Tint.Green : one == fastSpeed ? Tint.Cream : Tint.Grey;
                var help = new GUIContent($"{one}x", T("Tab: fast forward on or off. Shift+Tab: faster. Ctrl+Tab: slower."));
                if (GUI.Button(area, help, barButtons[(int)tint])) SetSpeed(one);
            }

            float top = Mathf.Min(bar.y, status.y);
            // Said where a speed is asked for that this computer cannot keep up with in this game.
            if (GameSpeed.FallsShort(speed, timings.SpeedFactor, Time.unscaledTime - shownSpeedSince))
            {
                var note = new Rect(bar.x, bar.y - 22f, bar.width, 20f);
                GUI.Box(note, $"{T("Only running at")} {timings.SpeedFactor:0.#}x", barButtons[(int)Tint.Cream]);
                bars.Add(note);
                if (!beside) top = note.y;
            }
            return top;
        }
    }
}
