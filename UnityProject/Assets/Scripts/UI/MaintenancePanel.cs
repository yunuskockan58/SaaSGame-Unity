using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Adapters;
using Vector2 = UnityEngine.Vector2;

namespace SaaSGame.UI
{
    /// <summary>
    /// One-click Equipment Maintenance & Repair panel under Management -> Shop.
    /// </summary>
    public static class MaintenancePanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Card = MenuStyle071.WorkCard;
        public static readonly Color Sea = Hex("#83dbc7");
        public static readonly Color Coral = Hex("#ffad99");

        public static string StatusLabel(Menu080 sc, string status) => status switch
        {
            "fault" => sc.Tx("Arızalı", "Faulted"),
            "worn" => sc.Tx("Bakım Gerekli", "Service Needed"),
            _ => sc.Tx("İyi", "Good"),
        };

        public static Color StatusColor(string status) => status switch
        {
            "fault" => Coral,
            "worn" => MenuStyle071.Gold,
            _ => MenuStyle071.Lime,
        };

        public static string DeviceName(Menu080 sc, Dictionary<string, object> q)
        {
            string kind = q.GetString("kind", "");
            int tier = q.GetInt("tier", 0);
            string baseName = sc.ProductName(kind);
            if (kind == "rack")
                baseName = tier == 0 ? sc.Tx("Kompakt kabin", "Compact rack") : sc.Tx("Endüstriyel kabin", "Industrial rack");
            else if (kind == "ac")
                baseName = tier == 0 ? sc.Tx("Duvar kliması", "Wall AC") : sc.Tx("Kule tipi klima", "Floor AC");
            else if (tier > 0)
                baseName += " " + (tier + 1);
            return $"{baseName} · {q.GetString("id", "").ToUpperInvariant()}";
        }

        public static string EffectText(Menu080 sc, Dictionary<string, object> q)
        {
            string kind = q.GetString("kind", "");
            string state = q.GetString("status", "good");
            string desk = q.GetString("desk", "");
            string where = (kind == "pc" && !string.IsNullOrEmpty(desk)) ? string.Format(sc.Tx("Masa {0}", "Desk {0}"), desk.ToUpperInvariant()) : "";

            string impact;
            if (state == "fault")
            {
                impact = kind == "pc"
                    ? sc.Tx("Hız %75 düştü · Tamir gerekli", "Speed −75% · Repair needed")
                    : sc.Tx("Cihaz durdu · Tamir gerekli", "Device stopped · Repair needed");
            }
            else if (state == "worn")
            {
                int pct = Mathf.RoundToInt((float)(1.0 - q.GetDouble("factor", 1.0)) * 100f);
                if (kind == "pc") impact = string.Format(sc.Tx("Hız -%{0} · Bakım önerilir", "Speed -{0}% · Service due"), pct);
                else if (kind == "rack") impact = string.Format(sc.Tx("Kapasite -%{0} · Bakım önerilir", "Capacity -{0}% · Service due"), pct);
                else impact = string.Format(sc.Tx("Soğutma -%{0} · Bakım önerilir", "Cooling -{0}% · Service due"), pct);
            }
            else
            {
                impact = sc.Tx("Tam verim", "Full efficiency");
            }
            return !string.IsNullOrEmpty(where) ? $"{where} · {impact}" : impact;
        }

        private static TextMeshProUGUI Line(Menu080 sc, Transform p, string id, string text, float x, float y, float w, float h, int px, Color color)
            => sc.ManagementMenu.BoardLine(sc, p, id, text, x, y, w, h, px, color);

        private static void ActionOne(Menu080 sc, string id)
        {
            var r = EquipmentMaintenance.Perform(sc.Sim.State, id, sc.Sim);
            if (r.GetBool("ok", false))
            {
                string label = r.GetString("action", "") == "repair" ? sc.Tx("Tamir edildi", "Repaired") : sc.Tx("Bakım tamamlandı", "Serviced");
                sc.ManagementMenu.MaintenanceNote = $"{label} ({id.ToUpperInvariant()}) · −${r.GetInt("cost", 0)}";
            }
            else
            {
                string reason = r.GetString("reason", "");
                if (reason == "cash")
                    sc.ManagementMenu.MaintenanceNote = string.Format(sc.Tx("Kasa yetersiz · ${0} gerekiyor.", "Not enough cash · ${0} needed."), r.GetInt("cost", 0));
                else if (reason == "healthy")
                    sc.ManagementMenu.MaintenanceNote = sc.Tx("Bu cihaz zaten iyi durumda.", "This device is already in good shape.");
                else
                    sc.ManagementMenu.MaintenanceNote = sc.TextReason(reason);
            }
            sc.Refresh();
        }

        private static void ActionAll(Menu080 sc)
        {
            var r = EquipmentMaintenance.PerformAll(sc.Sim.State, sc.Sim);
            if (r.GetBool("ok", false))
            {
                sc.ManagementMenu.MaintenanceNote = string.Format(
                    sc.Tx("{0} cihaz bakıma alındı / tamir edildi · −${1}", "{0} device(s) serviced / repaired · −${1}"),
                    r.GetInt("count", 0), r.GetInt("cost", 0));
            }
            else
            {
                string reason = r.GetString("reason", "");
                if (reason == "cash")
                    sc.ManagementMenu.MaintenanceNote = string.Format(sc.Tx("Kasa yetersiz · Toplam ${0} gerekiyor.", "Not enough cash · ${0} total needed."), r.GetInt("cost", 0));
                else if (reason == "healthy")
                    sc.ManagementMenu.MaintenanceNote = sc.Tx("Bakım gerektiren cihaz yok.", "No devices need maintenance.");
                else
                    sc.ManagementMenu.MaintenanceNote = sc.TextReason(reason);
            }
            sc.Refresh();
        }

        public static void Draw(Menu080 sc, Transform main)
        {
            if (sc == null || main == null) return;
            var s = sc.Sim.State;
            var sum = EquipmentMaintenance.Summary(s);
            var list = EquipmentMaintenance.Devices(s);

            Line(sc, main, "MaintTitle", sc.Tx("Bakım ve Tamir", "Maintenance & Repair"), 28, 15, 520, 44, 30, MenuStyle071.Ink);

            var bar = MenuStyle071.Surface(main, 28, 69, 885, 70, Card);
            bar.name = "MaintenanceSummaryBar";
            int worn = sum.GetInt("worn", 0);
            int fault = sum.GetInt("fault", 0);
            int actionable = sum.GetInt("actionable", 0);
            int totalCost = sum.GetInt("total_cost", 0);
            bool canFixAll = sum.GetBool("can_fix_all", false);

            Line(sc, bar, "MaintCountGood", string.Format(sc.Tx("İyi: {0}", "Good: {0}"), sum.GetInt("good", 0)), 16, 9, 145, 25, 16, MenuStyle071.Lime);
            Line(sc, bar, "MaintCountWorn", string.Format(sc.Tx("Bakım Gerekli: {0}", "Service Needed: {0}"), worn), 170, 9, 200, 25, 16, worn > 0 ? MenuStyle071.Gold : MenuStyle071.Muted);
            Line(sc, bar, "MaintCountFault", string.Format(sc.Tx("Arızalı: {0}", "Faulted: {0}"), fault), 382, 9, 160, 25, 16, fault > 0 ? Coral : MenuStyle071.Muted);
            Line(sc, bar, "MaintRuleHint", sc.Tx("≥60 iyi · 25–59 verim düşer · <25 arıza", "≥60 good · 25–59 reduced · <25 fault"), 16, 37, 520, 23, 14, MenuStyle071.Muted);

            string allText = actionable > 0
                ? string.Format(sc.Tx("Tümünü Onar ({0}) · ${1}", "Fix All ({0}) · ${1}"), actionable, totalCost)
                : sc.Tx("Tümünü Bakıma Al / Tamir Et", "Service & Repair All");
            var fixAll = sc.Btn("MaintenanceFixAll", allText, () => ActionAll(sc), 564, 13, 307, 44, canFixAll, bar);
            var fixTmp = fixAll.GetComponentInChildren<TextMeshProUGUI>();
            if (fixTmp != null) { fixTmp.alignment = TextAlignmentOptions.Center; fixTmp.fontSize = 15; }
            fixAll.interactable = canFixAll;

            var scrollGo = new GameObject("MaintenanceScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(main, false);
            scrollGo.GetComponent<Image>().color = Color.clear;
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            MenuStyle071.Place(scrollRt, 28, 150, 885, 372);

            var rowsGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            rowsGo.transform.SetParent(scrollGo.transform, false);
            var rowsRt = rowsGo.GetComponent<RectTransform>();
            rowsRt.anchorMin = new Vector2(0f, 1f);
            rowsRt.anchorMax = new Vector2(1f, 1f);
            rowsRt.pivot = new Vector2(0.5f, 1f);
            rowsRt.sizeDelta = Vector2.zero;
            var vlg = rowsGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 7f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            rowsGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = rowsRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;

            if (list.Count == 0)
            {
                var empty = UiHelpers.CreatePanel("MaintEmpty", rowsRt, Card);
                var le = empty.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 120f;
                le.minHeight = 120f;
                Line(sc, empty, "MaintEmptyLabel", sc.Tx("Ofiste izlenen PC, sunucu kabini veya klima yok.", "No tracked PC, rack, or AC installed yet."), 24, 42, 820, 34, 18, MenuStyle071.Muted);
            }
            else
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var q = list[i];
                    string st = q.GetString("status", "good");
                    Color stCol = StatusColor(st);
                    var row = UiHelpers.CreatePanel($"MaintRow{i}", rowsRt, Card);
                    MenuStyle071.ApplyBoxBorder(row.gameObject, st != "good" ? stCol : Hex("#ffffff22"), false);
                    var le = row.gameObject.AddComponent<LayoutElement>();
                    le.preferredHeight = 66f;
                    le.minHeight = 66f;

                    Line(sc, row, $"MaintName{i}", DeviceName(sc, q), 14, 7, 250, 26, 17, MenuStyle071.Ink);
                    Line(sc, row, $"MaintInfo{i}", EffectText(sc, q), 14, 35, 250, 22, 14, MenuStyle071.Muted);

                    float cond = (float)q.GetDouble("condition", 100.0);
                    Line(sc, row, $"MaintCond{i}", string.Format(sc.Tx("Kondisyon: {0}%", "Condition: {0}%"), Mathf.RoundToInt(cond)), 274, 8, 165, 22, 14, MenuStyle071.Ink);

                    var track = UiHelpers.CreatePanel($"MaintTrack{i}", row, Hex("#ffffff1c"));
                    track.GetComponent<Image>().raycastTarget = false;
                    MenuStyle071.Place(track, 274, 36, 162, 10);
                    var fill = UiHelpers.CreatePanel($"MaintFill{i}", track, stCol);
                    fill.GetComponent<Image>().raycastTarget = false;
                    MenuStyle071.Place(fill, 0, 0, 162f * Mathf.Clamp01(cond / 100f), 10);

                    Line(sc, row, $"MaintState{i}", StatusLabel(sc, st), 450, 19, 152, 28, 15, stCol);

                    string action = q.GetString("action", "");
                    bool canAct = q.GetBool("can_act", false);
                    int cost = q.GetInt("cost", 0);
                    string btnText = sc.Tx("İyi", "Good");
                    bool isHot = false;
                    if (action == "repair") { btnText = string.Format(sc.Tx("Tamir Et · ${0}", "Repair · ${0}"), cost); isHot = canAct; }
                    else if (action == "service") { btnText = string.Format(sc.Tx("Bakım Yap · ${0}", "Service · ${0}"), cost); isHot = canAct; }

                    string capId = q.GetString("id", "");
                    var b = sc.Btn($"MaintBtn{i}", btnText, () => ActionOne(sc, capId), 612, 12, 240, 42, isHot, row);
                    var btmp = b.GetComponentInChildren<TextMeshProUGUI>();
                    if (btmp != null) { btmp.alignment = TextAlignmentOptions.Center; btmp.fontSize = 15; }
                    b.interactable = canAct;
                }
            }

            string note = sc.ManagementMenu.MaintenanceNote;
            if (string.IsNullOrEmpty(note))
                note = sc.Tx("Tek tıkla bakım/tamir kondisyonu anında %100'e çıkarır; yedek parça veya bekleme süresi yok.", "One-click service/repair instantly restores condition to 100%; no spare parts or wait time.");
            Line(sc, main, "MaintenanceFeedback", note, 28, 534, 885, 28, 15, !string.IsNullOrEmpty(sc.ManagementMenu.MaintenanceNote) ? Sea : MenuStyle071.Muted);
        }
    }
}
