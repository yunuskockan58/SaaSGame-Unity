using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;
using Vector2 = UnityEngine.Vector2;

namespace SaaSGame.UI
{
    /// <summary>
    /// Read-only master/detail company milestones view: selecting a tier never awards it.
    /// </summary>
    public static class MilestonesPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Sea = Hex("#36537E");
        public static readonly Color Inactive = Hex("#BDCAD8");
        public static readonly Color PanelBg = MenuStyle071.WorkCard;

        private static TextMeshProUGUI Line(Menu080 sc, Transform p, string id, string t, float x, float y, float w, float h, int sz, Color c)
            => sc.ManagementMenu.BoardLine(sc, p, id, t, x, y, w, h, sz, c);

        private static string DateStr(int day)
        {
            var d = CalendarLedger.Date(day);
            int dd = d["day"], mm = d["month"], yy = d["year"];
            return DisplayText.Locale == "tr" ? $"{dd:D2}.{mm:D2}.{yy:D4}" : $"{yy:D4}-{mm:D2}-{dd:D2}";
        }

        private static string StatusText(Dictionary<string, object> level, string nextId)
        {
            if (level.GetBool("earned", false))
            {
                int day = level.GetInt("day", 1);
                return string.Format(DisplayText.L("Kazanıldı · Gün {0} · {1}"), day, DateStr(day));
            }
            return level.GetString("id", "") == nextId ? DisplayText.L("Sıradaki hedef") : DisplayText.L("Kilitli · Önizleme");
        }

        private static RectTransform MakeScrollList(Transform parent, string name, float x, float y, float w, float h, float spacing)
        {
            var scrollGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(parent, false);
            scrollGo.GetComponent<Image>().color = Color.clear;
            MenuStyle071.Place(scrollGo.GetComponent<RectTransform>(), x, y, w, h);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = Vector2.zero;
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            return contentRt;
        }

        public static void Draw(Menu080 sc, Transform parent, int selected)
        {
            if (sc == null || parent == null) return;
            var snap = CompanyMilestones.Snapshot(sc.Sim.State, DisplayText.Locale);
            var tiers = snap.GetList("levels");
            var next = snap.GetDict("next");
            string nextId = next.GetString("id", "");

            var page = new GameObject("CompanyMilestones", typeof(RectTransform)).GetComponent<RectTransform>();
            page.SetParent(parent, false);
            MenuStyle071.Place(page, 0, 0, 941, 576);

            Line(sc, page, "GrowthTitle", DisplayText.L("Şirket gelişimi"), 26, 11, 883, 46, 30, MenuStyle071.Ink);
            string rank = snap.GetInt("tier", 0) > 0 ? snap.GetString("title", "") : DisplayText.L("Henüz rütbe yok");
            Line(sc, page, "GrowthRank", string.Format(DisplayText.L("Şu anki rütbe: {0}"), rank), 27, 60, 880, 27, 17, Sea);

            Dictionary<string, object> detail = null;
            for (int i = 0; i < tiers.Count; i++)
            {
                if (!(tiers[i] is Dictionary<string, object> tier)) continue;
                bool isDefault = selected == 0 && (tier.GetString("id", "") == nextId || (string.IsNullOrEmpty(nextId) && i == tiers.Count - 1));
                if (isDefault || tier.GetInt("tier", 0) == selected)
                    detail = tier;
            }
            if (detail == null) return;

            var choices = MakeScrollList(page, "GrowthLevels", 26, 105, 369, 446, 11f);
            for (int i = 0; i < tiers.Count; i++)
            {
                if (!(tiers[i] is Dictionary<string, object> tier)) continue;
                int number = tier.GetInt("tier", i + 1);
                bool active = tier.GetString("id", "") == detail.GetString("id", "");
                int capNum = number;
                var button = UiHelpers.CreateButton($"GrowthTier{number}", choices, "", () => sc.ManagementMenu.PreviewMilestone(sc, capNum));
                var le = button.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 78f;
                le.minHeight = 78f;
                MenuStyle071.ApplyButtonColors(
                    button,
                    active ? Hex("#CBE3D4") : PanelBg,
                    Hex("#163329eb"),
                    active ? Hex("#CBE3D4") : PanelBg,
                    PanelBg,
                    active ? Hex("#96C2A7") : Inactive,
                    active ? MenuStyle071.Lime : MenuStyle071.Ink,
                    MenuStyle071.Muted,
                    14,
                    false);

                var brt = button.GetComponent<RectTransform>();
                Color ink = active ? MenuStyle071.Lime : MenuStyle071.Ink;
                Line(sc, brt, $"GrowthNumber{number}", $"{number:D2}", 14, 15, 34, 45, 21, ink);
                Line(sc, brt, $"GrowthName{number}", tier.GetString("title", ""), 57, 7, 278, 32, 19, ink);
                Line(sc, brt, $"GrowthStatus{number}", StatusText(tier, nextId), 57, 40, 278, 26, 15, tier.GetBool("earned", false) ? Sea : MenuStyle071.Muted);
            }

            if (ScenarioPanel.Goals(sc, page, selected)) return;

            var card = MenuStyle071.Surface(page, 400, 105, 515, 434, PanelBg);
            Line(sc, card, "GrowthDetailTier", string.Format(DisplayText.L("SEVİYE {0}"), detail.GetInt("tier", 1)), 18, 9, 480, 26, 14, Sea);
            Line(sc, card, "GrowthDetailTitle", detail.GetString("title", ""), 18, 38, 479, 40, 25, MenuStyle071.Ink);
            var summary = MenuStyle071.Label(card, detail.GetString("summary", ""), 16, MenuStyle071.Muted);
            summary.name = "GrowthDetailSummary";
            summary.textWrappingMode = TextWrappingModes.Normal;
            MenuStyle071.Place(summary.rectTransform, 18, 83, 479, 58);

            bool earned = detail.GetBool("earned", false);
            float progressVal = earned ? 1f : Mathf.Clamp01((float)detail.GetDouble("progress", 0.0));
            var track = UiHelpers.CreatePanel("GrowthProgress", card, Hex("#304850"));
            track.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(track, 19, 147, 476, 9);
            var fill = UiHelpers.CreatePanel("Fill", track, MenuStyle071.Lime);
            fill.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(fill, 0, 0, 476f * progressVal, 9);

            string stateCaption = earned ? StatusText(detail, nextId) : string.Format(DisplayText.L("Canlı koşullar · {0}%"), Mathf.RoundToInt(progressVal * 100f));
            Line(sc, card, "GrowthConditionState", stateCaption, 18, 163, 480, 25, 15, Sea);

            var rows = MakeScrollList(card, "GrowthRequirements", 18, 202, 479, 160, 7f);
            var reqs = detail.GetList("requirements");
            for (int i = 0; i < reqs.Count; i++)
            {
                if (!(reqs[i] is Dictionary<string, object> req)) continue;
                bool met = req.GetBool("met", false);
                var line = MenuStyle071.Label(rows, (met ? "✓" : "○") + "   " + req.GetString("text", ""), 16, met ? Sea : MenuStyle071.Ink);
                line.name = $"GrowthRequirement{i}";
                line.textWrappingMode = TextWrappingModes.Normal;
            }

            string route = detail.GetString("route", "");
            if (route != "goals" && !earned && detail.GetString("id", "") == nextId)
            {
                string destination = sc.ManagementMenu.MilestoneDestination(sc, route);
                var action = sc.Btn("GrowthRoute", string.Format(DisplayText.L("{0} ekranını aç"), destination), () => sc.ManagementMenu.OpenMilestoneRoute(sc, route), 18, 376, 478, 42, true, card);
                var tmp = action.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null) tmp.alignment = TextAlignmentOptions.Center;
            }
            else
            {
                string note = earned ? DisplayText.L("Kazanım kalıcıdır; koşullar güncel durumu gösterir.") : DisplayText.L("Önce sıradaki hedefi tamamla.");
                Line(sc, card, "GrowthPreviewNote", note, 19, 380, 476, 38, 15, MenuStyle071.Muted);
            }
        }
    }
}
