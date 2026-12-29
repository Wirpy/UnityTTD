using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>What was earned or paid, rising from where it happened and fading, as in OpenTTD.</summary>
    public partial class GameRunner
    {
        private const float SumSeconds = 3f, SumRise = 44f;
        /// <summary>Sums for one place this close together in time are shown as one.</summary>
        private const float SumTogether = 0.4f;
        private const int MostSums = 60;

        private sealed class FloatingSum
        {
            public TileCoord Tile;
            public double Sum;
            public float Born;
            /// <summary>Credit for handing cargo on, which nobody has paid yet.</summary>
            public bool Transfer;
        }

        private readonly List<FloatingSum> sums = new List<FloatingSum>();
        private static readonly Color Earned = new Color(0.55f, 1f, 0.45f), Spent = new Color(1f, 0.5f, 0.4f);

        private void NoteSum(Payment payment)
        {
            if (payment.Company != localCompany || !playerOptions.floatingSums || !inGame) return;
            float now = Time.unscaledTime;
            var near = sums.Find(s => !s.Transfer && s.Tile.Equals(payment.Tile) && now - s.Born < SumTogether && s.Sum > 0 == payment.Sum > 0);
            if (near != null) near.Sum += payment.Sum;
            else sums.Add(new FloatingSum { Tile = payment.Tile, Sum = payment.Sum, Born = now });
            if (sums.Count > MostSums) sums.RemoveAt(0);
        }

        private readonly List<VehicleShown> shownVehicles = new List<VehicleShown>();
        private readonly Dictionary<IVehicle, double> handedOn = new Dictionary<IVehicle, double>();

        /// <summary>
        /// How full each loading vehicle of this company is, and a sum where one has handed cargo on.
        /// </summary>
        private void DrawLoading()
        {
            if (Event.current.type != EventType.Repaint || Camera.main == null) return;
            simulation.VehiclesShown(shownVehicles);
            foreach (var one in shownVehicles)
            {
                if (one.Vehicle.Owner != localCompany) continue;
                var tile = new TileCoord((int)one.X, (int)one.Y);
                if (handedOn.TryGetValue(one.Vehicle, out var before) && one.HandedOn - before >= 1.0 && playerOptions.floatingSums)
                    sums.Add(new FloatingSum { Tile = tile, Sum = one.HandedOn - before, Born = Time.unscaledTime, Transfer = true });
                handedOn[one.Vehicle] = one.HandedOn;
                if (one.Loading < 0 || !playerOptions.loadingPercent || !world.IsDrawn(tile)) continue;
                var place = new Vector3(one.X, 0f, one.Y);
                Label(place + Vector3.up * (world.GroundHeight(place) + 0.55f), $"{one.Loading}%", 18f);
            }
            if (sums.Count > MostSums) sums.RemoveRange(0, sums.Count - MostSums);
        }

        private void DrawSums()
        {
            float now = Time.unscaledTime;
            if (Event.current.type == EventType.Layout) sums.RemoveAll(s => now - s.Born > SumSeconds);
            if (Event.current.type != EventType.Repaint || Camera.main == null) return;
            var was = GUI.color;
            foreach (var sum in sums)
            {
                // Less than one whole unit of money is not worth showing.
                if (System.Math.Abs(sum.Sum) < 1.0) continue;
                float age = (now - sum.Born) / SumSeconds;
                var place = new Vector3(sum.Tile.X + 0.5f, 0f, sum.Tile.Y + 0.5f);
                var point = Camera.main.WorldToScreenPoint(place + Vector3.up * (world.GroundHeight(place) + 0.5f));
                if (point.z <= 0f) continue;
                var area = new Rect(point.x / uiScale - 80f, (Screen.height - point.y) / uiScale - 20f - SumRise * age, 160f, 20f);
                if (OverBars(area)) continue;
                var text = sum.Transfer ? $"{T("Transfer")}: {Money(sum.Sum)}" : sum.Sum > 0 ? $"{T("Income")}: {Money(sum.Sum)}" : $"{T("Cost")}: {Money(-sum.Sum)}";
                float solid = Mathf.Clamp01((1f - age) * 3f) * (see[SeeKind.Sums] == SeeMode.Solid ? 1f : 0.45f);
                // A dark edge keeps it readable over any ground.
                GUI.color = new Color(0f, 0f, 0f, solid);
                GUI.Label(new Rect(area.x + 1f, area.y + 1f, area.width, area.height), text, mapText);
                GUI.color = new Color(sum.Sum > 0 ? Earned.r : Spent.r, sum.Sum > 0 ? Earned.g : Spent.g, sum.Sum > 0 ? Earned.b : Spent.b, solid);
                GUI.Label(area, text, mapText);
            }
            GUI.color = was;
        }
    }
}
