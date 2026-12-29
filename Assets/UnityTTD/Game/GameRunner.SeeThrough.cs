using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Seeing through each sort of thing, or hiding it, as OpenTTD's transparency toolbar does.</summary>
    public partial class GameRunner
    {
        private static readonly string[] SeeModeNames = { "Solid", "See-through", "Hidden" };

        private readonly SeeOptions see = new SeeOptions();

        private void LoadSee() => see.Read(playerOptions.see);

        private void SeeChanged()
        {
            playerOptions.see = see.Write();
            SavePlayerOptions();
            world.Show(see);
        }

        private void ToggleSeeThroughAll()
        {
            see.ToggleAll();
            SeeChanged();
        }

        /// <summary>Into the mode, or back to solid from it.</summary>
        private void CycleSee(SeeKind kind, SeeMode mode)
        {
            see.Set(kind, see[kind] == mode ? SeeMode.Solid : mode);
            SeeChanged();
        }

        private void DrawSeeOptions()
        {
            for (int i = 0; i < SeeOptions.Count; i++)
            {
                var kind = (SeeKind)i;
                GUILayout.BeginHorizontal();
                GUILayout.Label(T(SeeOptions.Names[i]), GUILayout.Width(140f));
                for (int m = 0; m < SeeModeNames.Length; m++)
                {
                    var mode = (SeeMode)m;
                    GUI.enabled = mode != SeeMode.Hidden || SeeOptions.CanHide(kind);
                    bool on = see[kind] == mode;
                    if (GUILayout.Toggle(on, T(SeeModeNames[m]), GUI.skin.button) && !on)
                    {
                        see.Set(kind, mode);
                        SeeChanged();
                    }
                }
                GUI.enabled = true;
                bool locked = GUILayout.Toggle(see.Locked(kind), T("Lock"), GUILayout.ExpandWidth(false));
                if (locked != see.Locked(kind))
                {
                    see.Lock(kind, locked);
                    SeeChanged();
                }
                GUILayout.EndHorizontal();
            }
            if (Small("All, or none")) ToggleSeeThroughAll();
            GUILayout.Label(T("Locked rows are left as they are by the key for all of them."));
        }
    }
}
