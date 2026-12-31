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
    /// Compact Macro Climate, 3-Day Forecast & Multi-Day Domino Crisis Banner/Drawer (Dengeli Arduvaz).
    /// </summary>
    public static class CrisisBanner
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Glass = Hex("#E0E7F0EB");
        public static readonly Color GlassSheet = Hex("#D8E0EAF5");
        public static readonly Color GlassSoft = Hex("#E5EBF2");
        public static readonly Color Border = Hex("#B6C4D4");
        public static readonly Color Hairline = Hex("#9EB0C4");
        public static readonly Color Lip = Hex("#8D9FB3");
        public static readonly Color Head = Hex("#36537E");
        public static readonly Color HeadLip = Hex("#273E61");
        public static readonly Color OnPrimary = Hex("#F1F5F9");
        public static readonly Color TextPri = Hex("#1E293B");
        public static readonly Color TextSec = Hex("#475569");
        public static readonly Color Emerald = Hex("#14532D");
        public static readonly Color Amber = Hex("#78350F");
        public static readonly Color Coral = Hex("#881337");
        public static readonly Color Ice = Hex("#36537E");
        public static readonly Color ErrBg = Hex("#EBD2D2");
        public static readonly Color ErrEdge = Hex("#D1A1A1");

        public static readonly Color Bg = Glass;
        public static readonly Color Card = GlassSoft;
        public static readonly Color Red = Coral;
        public static readonly Color Sea = Ice;

        public static void StyleEmergencyPill(Button b, Color accent, float h = 30f, float w = 0f)
        {
            if (b == null) return;
            var rt = b.GetComponent<RectTransform>();
            float targetW = w > 0f ? w : rt.sizeDelta.x;
            bool isCoral = accent == Coral;
            MenuStyle071.ApplyButtonColors(
                b,
                isCoral ? ErrBg : Hex("#E8DEC1"),
                isCoral ? Hex("#F3DFDF") : Hex("#EFE6CB"),
                isCoral ? Hex("#E3C2C2") : Hex("#DDD0AA"),
                Hex("#CBD5E199"),
                isCoral ? ErrEdge : Hex("#CBB985"),
                TextPri,
                TextSec,
                12,
                true);

            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.alignment = TextAlignmentOptions.Left;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
                var lrt = tmp.rectTransform;
                lrt.offsetMin = new Vector2(11f, 0f);
                lrt.offsetMax = new Vector2(-11f, 0f);
            }

            rt.sizeDelta = new Vector2(targetW, h);

            var old = b.transform.Find("LeftAccent");
            if (old != null) NodeHelpers.SafeDestroy(old.gameObject);
            var bar = UiHelpers.CreatePanel("LeftAccent", b.transform, accent);
            bar.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(bar, 0f, 0f, 3f, h);
        }

        private static Color ClimateAccent(string cid) => cid switch
        {
            "boom" => Emerald,
            "recession" => Amber,
            "energy_shock" => Coral,
            _ => Ice,
        };

        private static string MultSummary(Menu080 sc, Dictionary<string, object> macro)
        {
            var parts = new List<string>();
            double dM = macro.GetDouble("demand_multiplier", 1.0);
            double sM = macro.GetDouble("support_multiplier", 1.0);
            double eM = macro.GetDouble("energy_multiplier", 1.0);
            int churn = macro.GetInt("recession_churn_penalty", 0);
            if (dM != 1.0) parts.Add(string.Format(sc.Tx("Talep ×{0:F2}", "Demand ×{0:F2}"), dM));
            if (sM != 1.0) parts.Add(string.Format(sc.Tx("Destek ×{0:F2}", "Support ×{0:F2}"), sM));
            if (eM != 1.0) parts.Add(string.Format(sc.Tx("Enerji/Bulut ×{0:F2}", "Energy/Cloud ×{0:F2}"), eM));
            if (churn > 0) parts.Add(sc.Tx("Üst paket iptal baskısı", "Higher-tier churn pressure"));
            if (parts.Count == 0) return sc.Tx("Tüm çarpanlar 1.00× (Stabil)", "All multipliers 1.00× (Stable)");
            return string.Join(" · ", parts);
        }

        public static void DrawHud(Menu080 sc, Transform strip, float width, Dictionary<string, object> act)
        {
            if (sc == null || strip == null || act == null) return;
            bool en = sc.Locale == "en";
            string cname = act.GetString(en ? "label_en" : "label_tr", "");
            bool mitigated = act.GetBool("mitigated", false);
            string status = mitigated ? sc.Tx("Önlem alındı", "Mitigated") : sc.Tx("Müdahale et", "Respond");
            string text = $"{cname} · {sc.Tx("Gün", "Day")} {act.GetInt("day_index", 1)}/{act.GetInt("duration", 1)} · {status}";
            Color accent = mitigated ? Emerald : Coral;
            var b = sc.Btn("CrisisHUDBanner", text, () => sc.ToggleCrisisDrawer(), 0, 0, Mathf.RoundToInt(width), 30, false, strip);
            StyleEmergencyPill(b, accent, 30f, width);
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.color = mitigated ? Emerald : TextPri;
        }

        public static RectTransform DrawInlineCard(Menu080 sc, Transform parent, float x, float y, float w)
        {
            var macro = MacroEconomy.Snapshot(sc.Sim.State);
            var crisis = CrisisDirector.Snapshot(sc.Sim.State);
            bool en = sc.Locale == "en";
            bool hasActive = crisis.GetBool("has_active", false);
            float h = hasActive ? 92f : 66f;

            var card = UiHelpers.CreatePanel("MacroCrisisSummaryCard", parent, GlassSoft);
            MenuStyle071.ApplyBoxBorder(card.gameObject, Hairline, true);
            MenuStyle071.Place(card, x, y, w, h);

            string cid = macro.GetString("climate", "normal");
            string label = macro.GetString(en ? "label_en" : "label_tr", "");
            Color accent = ClimateAccent(cid);
            string title = string.Format(sc.Tx("Makro İklim: {0}", "Macro Climate: {0}"), label);
            if (macro.GetBool("forecast_active", false))
            {
                string nextLbl = macro.GetString(en ? "next_label_en" : "next_label_tr", "");
                title += string.Format(sc.Tx("  ·  {0} gün sonra: {1}", "  ·  In {0}d: {1}"), macro.GetInt("days_until_shift", 0), nextLbl);
            }
            var t1 = sc.Put(title, 14, 7, Mathf.RoundToInt(w - 180), 24, 15, accent, card);
            if (t1 != null) t1.overflowMode = TextOverflowModes.Ellipsis;
            var t2 = sc.Put(MultSummary(sc, macro), 14, 33, Mathf.RoundToInt(w - 180), 22, 13, TextSec, card);
            if (t2 != null) t2.overflowMode = TextOverflowModes.Ellipsis;

            if (hasActive)
            {
                var act = crisis.GetDict("active");
                string cname = act.GetString(en ? "label_en" : "label_tr", "");
                bool mitigated = act.GetBool("mitigated", false);
                string cstatus = mitigated ? sc.Tx("Önlem alındı", "Mitigated") : sc.Tx("Aktif Domino Kriz", "Active Domino Crisis");
                var t3 = sc.Put($"{cname} ({sc.Tx("Gün", "Day")} {act.GetInt("day_index", 1)}/{act.GetInt("duration", 1)}) · {cstatus}", 14, 59, Mathf.RoundToInt(w - 180), 24, 14, mitigated ? Emerald : Coral, card);
                if (t3 != null) t3.overflowMode = TextOverflowModes.Ellipsis;
            }

            var b = sc.Btn("OpenCrisisDrawerInline", sc.Tx("Kriz / Makro", "Crisis / Macro"), () => sc.OpenCrisisFromPanel(), Mathf.RoundToInt(w - 156), 14, 142, 36, hasActive, card);
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) { tmp.alignment = TextAlignmentOptions.Center; tmp.fontSize = 13; }
            MenuStyle071.ApplyButtonColors(
                b,
                hasActive ? Head : GlassSoft,
                hasActive ? Hex("#416292") : Hex("#EEF3F8"),
                hasActive ? Hex("#2C466C") : Hex("#C9D4E2"),
                Hex("#CBD5E199"),
                hasActive ? HeadLip : Border,
                hasActive ? OnPrimary : TextPri,
                TextSec,
                13,
                true);

            return card;
        }

        public static void DrawOverlay(Menu080 sc)
        {
            if (sc == null || sc.Paper == null || !sc.CrisisDrawerOpen || sc.Stage != "play") return;

            var macro = MacroEconomy.Snapshot(sc.Sim.State);
            var crisis = CrisisDirector.Snapshot(sc.Sim.State);
            bool en = sc.Locale == "en";

            var guard = UiHelpers.CreatePanel("CrisisOverlay", sc.Paper, Hex("#1E293B66"));
            guard.GetComponent<Image>().raycastTarget = true;
            MenuStyle071.Place(guard, 0, 0, 1280, 720);

            var card = UiHelpers.CreatePanel("CrisisDrawerCard", guard, GlassSheet);
            MenuStyle071.ApplyBoxBorder(card.gameObject, Hairline, true);
            var shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Hex("#1E293B38");
            shadow.effectDistance = new Vector2(0f, -5f);
            MenuStyle071.Place(card, 195, 86, 890, 548);

            sc.Put(sc.Tx("MAKRO EKONOMİ & KRİZ YÖNETİMİ", "MACRO ECONOMY & CRISIS DIRECTOR"), 26, 18, 620, 26, 15, Head, card);
            var closeBtn = sc.Btn("CrisisDrawerClose", sc.Tx("Kapat", "Close"), () => sc.ToggleCrisisDrawer(), 724, 14, 140, 36, false, card);
            var closeTmp = closeBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (closeTmp != null) closeTmp.alignment = TextAlignmentOptions.Center;
            MenuStyle071.ApplyButtonColors(closeBtn, GlassSoft, Hex("#EEF3F8"), Hex("#C9D4E2"), Hex("#CBD5E199"), Border, TextPri, TextSec, 13, true);

            // Macro Climate Section
            var mBox = UiHelpers.CreatePanel("MacroBox", card, GlassSoft);
            MenuStyle071.ApplyBoxBorder(mBox.gameObject, Hairline, true);
            MenuStyle071.Place(mBox, 26, 56, 838, 108);

            string mLabel = macro.GetString(en ? "label_en" : "label_tr", "");
            string mDesc = macro.GetString(en ? "desc_en" : "desc_tr", "");
            sc.Put(
                string.Format(sc.Tx("Aktif İklim: {0}  (Döngü Günü {1}/{2})", "Active Climate: {0}  (Cycle Day {1}/{2})"),
                    mLabel, macro.GetInt("cycle_day", 1), macro.GetInt("cycle_length", 1)),
                16, 10, 806, 26, 17, ClimateAccent(macro.GetString("climate", "normal")), mBox);
            sc.Put(mDesc, 16, 38, 806, 24, 14, TextPri, mBox);

            string forecastLine = MultSummary(sc, macro);
            bool forecastActive = macro.GetBool("forecast_active", false);
            if (forecastActive)
            {
                string nextLbl = macro.GetString(en ? "next_label_en" : "next_label_tr", "");
                forecastLine += string.Format(sc.Tx("   ·   Erken Sinyal ({0} gün): {1}", "   ·   Early Signal ({0} days): {1}"), macro.GetInt("days_until_shift", 0), nextLbl);
            }
            sc.Put(forecastLine, 16, 68, 806, 26, 14, forecastActive ? Amber : Ice, mBox);

            // Active Domino Crisis Section
            if (crisis.GetBool("has_active", false))
            {
                var act = crisis.GetDict("active");
                string cname = act.GetString(en ? "label_en" : "label_tr", "");
                string cdesc = act.GetString(en ? "desc_en" : "desc_tr", "");
                string header = $"{cname}   ·   {sc.Tx("Gün", "Day")} {act.GetInt("day_index", 1)}/{act.GetInt("duration", 1)}";
                string targetName = act.GetString("target_name", "");
                if (!string.IsNullOrEmpty(targetName)) header += "   ·   " + targetName;
                bool mitigated = act.GetBool("mitigated", false);
                sc.Put(header, 26, 178, 838, 30, 20, mitigated ? Emerald : Coral, card);
                var cd = sc.Put(cdesc, 26, 212, 838, 38, 14, TextSec, card);
                if (cd != null) { cd.textWrappingMode = TextWrappingModes.Normal; cd.overflowMode = TextOverflowModes.Ellipsis; }

                var options = crisis.GetList("options");
                for (int i = 0; i < options.Count; i++)
                {
                    var opt = options[i] as Dictionary<string, object> ?? new Dictionary<string, object>();
                    string olbl = opt.GetString(en ? "label_en" : "label_tr", "");
                    string odesc = opt.GetString(en ? "desc_en" : "desc_tr", "");
                    int cost = opt.GetInt("cost", 0);
                    string costTxt = cost == 0 ? "$0" : $"−${cost}";
                    string reasonTxt = opt.GetString("reason", "") switch
                    {
                        "cash" => sc.Tx("Yetersiz nakit", "Insufficient cash"),
                        "requires_shield" => sc.Tx("Ağ kalkanı veya sistem/ağ uzmanı gerekli", "Requires traffic shield or network/systems specialist"),
                        "requires_ups" => sc.Tx("UPS veya kondisyonu ≥75 ekipman gerekli", "Requires UPS or gear condition ≥75"),
                        "already_mitigated" => sc.Tx("Önlem zaten aktif", "Mitigation already active"),
                        "chosen" => sc.Tx("Seçildi", "Selected"),
                        _ => "",
                    };
                    string btxt = $"{olbl}  ({costTxt})";
                    if (!string.IsNullOrEmpty(reasonTxt)) btxt += "  ·  " + reasonTxt;
                    bool chosen = opt.GetBool("chosen", false);
                    bool enabled = opt.GetBool("enabled", false);
                    string optId = opt.GetString("id", "");

                    var b = sc.Btn($"CrisisOption{i}", btxt, () => sc.ApplyCrisisMitigation(optId), 26, 262 + i * 82, 838, 40, chosen, card);
                    b.interactable = enabled;
                    if (chosen)
                    {
                        MenuStyle071.ApplyButtonColors(b, Head, Head, Head, Hex("#36537ECC"), HeadLip, OnPrimary, OnPrimary, 14, true);
                    }
                    else
                    {
                        MenuStyle071.ApplyButtonColors(b, GlassSoft, Hex("#EEF3F8"), Hex("#C9D4E2"), Hex("#CBD5E199"), Border, TextPri, TextSec, 14, true);
                    }
                    sc.Put(odesc, 38, 305 + i * 82, 814, 28, 13, TextSec, card);
                }

                sc.Put(sc.Tx("Çok günlü krizler tek tıkla kapatılamaz; önlemler günlük domino hasarını azaltır.", "Multi-day crises cannot be dismissed early; mitigations reduce daily domino damage."), 26, 514, 838, 24, 13, TextSec, card);
            }
            else
            {
                sc.Put(sc.Tx("Aktif Domino Kriz Yok", "No Active Domino Crisis"), 26, 194, 838, 30, 21, Emerald, card);
                sc.Put(sc.Tx("Krizler 12. günden itibaren belirgin operasyonel baskılarla tetiklenir. Şu an operasyon stabil.", "Crises only trigger from day 12 onward under operational pressure. Operations are currently stable."), 26, 234, 838, 42, 15, TextSec, card);
            }
        }
    }
}
