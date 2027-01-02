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
        /// <summary>What the fast forward button goes to: the last fast speed chosen.</summary>
        private float fastSpeed = 4f;
        /// <summary>What the game ran at before it was paused.</summary>
        private float pausedSpeed = 1f;
        /// <summary>The speed last drawn, and since when.</summary>
        private float shownSpeed;
        private float shownSpeedSince;

        private const float SpeedButton = 36f;

        private void SetSpeed(float chosen)
        {
            if (Joined) return;
            if (chosen > 1f) fastSpeed = chosen;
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

        /// <summary>For the keys, which say what they did and how to undo it.</summary>
        private void KeySpeed(float chosen)
        {
            if (Joined) return;
            SetSpeed(chosen);
            message = $"{T("Game speed")} {chosen:0}x. {T("Tab: faster. Shift+Tab: slower.")}";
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
                var style = barButtons[(int)(speed == one ? Tint.Green : Tint.Grey)];
                if (GUI.Button(area, new GUIContent($"{one}x", T("Tab: faster. Shift+Tab: slower.")), style)) SetSpeed(one);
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
