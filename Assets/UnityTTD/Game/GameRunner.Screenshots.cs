using System;
using System.IO;
using UnityEngine;

namespace UnityTTD.Game
{
    /// <summary>Saving a picture of the screen.</summary>
    public partial class GameRunner
    {
        private enum Shot { None, Asked, Taken }

        private Shot shot;
        /// <summary>Set for the one frame a picture of the map alone is taken in.</summary>
        private bool hidePanels;

        private static string ScreenshotFolder => Path.Combine(Application.persistentDataPath, "screenshots");

        private void TakeScreenshot(bool withPanels)
        {
            shot = Shot.Asked;
            hidePanels = !withPanels;
        }

        /// <summary>The picture is taken at the end of the frame it is asked for in, so this comes first in one.</summary>
        private void TickScreenshot()
        {
            if (shot == Shot.Taken)
            {
                shot = Shot.None;
                hidePanels = false;
            }
            if (shot != Shot.Asked) return;
            shot = Shot.Taken;
            try
            {
                Directory.CreateDirectory(ScreenshotFolder);
                var file = Path.Combine(ScreenshotFolder, $"{simulation.Calendar.Date:yyyy-MM-dd} {DateTime.Now:HHmmss-fff}.png");
                ScreenCapture.CaptureScreenshot(file);
                message = $"{T("Picture saved in")} {ScreenshotFolder}";
            }
            catch (Exception error)
            {
                message = error.Message;
            }
        }
    }
}
