using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SaaSGame.Core;
using SaaSGame.Adapters;

namespace SaaSGame.UI
{
    /// <summary>
    /// Guided period crew task assignment UI.
    /// </summary>
    public static class GuidedCrewUi
    {
        public static void Draw(Menu080 view, Transform outRoot)
        {
            if (view == null || outRoot == null) return;
            var s = view.Sim;
            var record = s.GuidedBook();
            if (!record.ContainsKey("crew_v1")) return;

            view.Body(outRoot, view.Tx("Dönem görevleri · ekip", "Period assignments · team"), 20);
            view.Body(outRoot, view.Tx(
                "Kadro ve masalar dönem açılırken belirlenir. Her çalışan bir görev dilimi kullanır; masası olmayanın da maaşı işler.",
                "Staff and desks are booked when the period opens. Each person has one task slot. Unseated staff still earn wages."));

            var labels = new[]
            {
                view.Tx("Destek", "Support"),
                view.Tx("Müşteri işi", "Client job"),
                view.Tx("Ürün", "Product"),
                view.Tx("Bakım", "Maintenance"),
            };

            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var e in s.Employees())
            {
                if (e != null && e.Count > 0)
                    names[e.GetString("id", "")] = e.GetString("name", "");
            }

            var crew = record.GetList("crew_v1");
            var used = record.GetDict("crew_used");
            int taskCount = (s.Phase == 21 || s.Phase == 23) ? 4 : 1;

            for (int i = 0; i < crew.Count; i++)
            {
                if (!(crew[i] is Dictionary<string, object> p)) continue;
                string pid = p.GetString("id", "");
                string role = p.GetString("role", "");
                bool hasStation = p.GetBool("station", false);
                bool isUsed = used.ContainsKey(pid);

                string state = !hasStation
                    ? view.Tx("Masası yok", "No desk")
                    : (isUsed ? view.Tx("Görevde", "Assigned") : view.Tx("Uygun", "Available"));
                if (role == "sales")
                    state = view.Tx("Satış · teknik görev almaz", "Sales · no technical duties");

                string displayName = names.TryGetValue(pid, out var nm) ? nm : pid;
                view.Row(outRoot, $"{displayName}   ·   {state}", $"${p.GetInt("wage", 0)}  ·  ×{p.GetDouble("rate", 1.0):F2}");

                if (role == "sales" || !hasStation || isUsed) continue;

                var rowGo = new GameObject($"GuidedCrewRow_{i}", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                rowGo.transform.SetParent(outRoot, false);
                var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
                hlg.spacing = 6f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = true;
                hlg.childForceExpandHeight = false;

                int capIndex = i;
                for (int task = 0; task < taskCount; task++)
                {
                    int capTask = task;
                    var btn = MenuStyle071.CreateButton(rowGo.transform, labels[task], () => Assign(view, capIndex, capTask));
                    btn.interactable = s.GuidedAssignment(i, task, true);
                }
            }
        }

        private static void Assign(Menu080 view, int i, int task)
        {
            if (view.Sim.GuidedAssignment(i, task))
                view.Refresh();
        }
    }
}
