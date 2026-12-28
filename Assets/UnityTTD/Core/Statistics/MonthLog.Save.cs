using System;

namespace UnityTTD.Core
{
    public sealed partial class MonthLog
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.SetList("running", running, v => (object)(double)v);
            node.SetList("months", months, m =>
            {
                var month = new SaveNode();
                month.SetList("figures", m, v => (object)(long)v);
                return month;
            });
            return node;
        }

        /// <summary>Takes back what was saved. A save from before the figures were kept has none.</summary>
        internal void Restore(SaveNode node)
        {
            if (node == null) return;
            var now = node.GetList("running");
            for (int i = 0; i < running.Length && i < now.Count; i++) running[i] = Convert.ToSingle(now[i]);
            months.Clear();
            foreach (var saved in node.GetNodes("months"))
            {
                var figures = saved.GetList("figures");
                var month = new int[running.Length];
                for (int i = 0; i < month.Length && i < figures.Count; i++) month[i] = Convert.ToInt32(figures[i]);
                months.Add(month);
            }
        }
    }
}
