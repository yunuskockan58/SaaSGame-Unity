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
    /// Company automation policies, team lead selection, and decision journal panel.
    /// </summary>
    public static class PoliciesPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Sea = Hex("#36537E");
        public static readonly Color Card = MenuStyle071.WorkCard;
        public static readonly string[] Keys = { "auto_night_cover", "auto_burst", "auto_accept_leads", "auto_support_routing", "auto_maintenance" };
        public static readonly string[] Ids = { "PolicyNight", "PolicyBurst", "PolicyAccept", "PolicySupportRoute", "PolicyMaintenance" };

        public static TextMeshProUGUI Line(Transform p, string id, string value, float x, float y, float w, float h, int px, Color? col = null, bool wrap = false)
        {
            var n = MenuStyle071.Label(p, value, px, col ?? MenuStyle071.Ink);
            n.name = id;
            n.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            if (!wrap) n.overflowMode = TextOverflowModes.Ellipsis;
            MenuStyle071.Place(n.rectTransform, x, y, w, h);
            return n;
        }

        public static bool IsLeader(Menu080 sc, string id) => !string.IsNullOrEmpty(id) && CeoPolicies.Leader(sc.Sim.State) == id;

        public static void Badge(Menu080 _sc, Transform p, string id, float x, float y, float w)
        {
            var plate = MenuStyle071.Surface(p, x, y, w, 22, Hex("#234e47"));
            var lbl = Line(plate, id, DisplayText.L("Takım Lideri"), 2, 0, w - 4, 22, 13, MenuStyle071.Lime);
            lbl.alignment = TextAlignmentOptions.Center;
        }

        public static void SetPicker(Menu080 sc, bool on)
        {
            sc.ManagementMenu.PolicyPicker = on;
            sc.Refresh();
        }

        public static void SetFlag(Menu080 sc, string key, bool on)
        {
            CeoPolicies.SetPolicy(sc.Sim.State, key, on);
            sc.Refresh();
        }

        public static void Choose(Menu080 sc, string id)
        {
            CeoPolicies.AssignLead(sc.Sim.State, id);
            SetPicker(sc, false);
        }

        public static void Draw(Menu080 sc, Transform p, bool picking)
        {
            if (sc == null || p == null) return;
            var state = CeoPolicies.Snapshot(sc.Sim.State);
            Line(p, "PolicyKicker", sc.Tx("YÖNETİM  /  YETKİ DEVRİ", "MANAGEMENT  /  DELEGATION"), 24, 13, 865, 20, 13, Sea);
            Line(p, "PolicyTitle", picking ? sc.Tx("Takım lideri seçimi", "Choose a team lead") : DisplayText.L("Şirket politikaları"), 24, 33, 860, 40, 29);

            if (picking)
            {
                Candidates(sc, p, state);
                return;
            }

            bool live = sc.Sim.Phase == 8;
            string intro = live
                ? sc.Tx("Kuralı sen seç. Koşullar sağlandığında ekip uygulasın.", "Choose the rule. Your team acts when its conditions are met.")
                : sc.Tx("Geçmiş kararlar · Bu bölümde canlı ofis otomasyonu çalışmaz.", "Decision history · Live office automation does not run in this chapter.");
            Line(p, "PolicyIntro", intro, 25, 74, 890, 24, 16, MenuStyle071.Muted);

            var names = new[]
            {
                sc.Tx("Uzman gece nöbeti", "Specialist night cover"),
                sc.Tx("Bulut burst koruması", "Cloud burst protection"),
                sc.Tx("Abone kabul filtresi", "Subscriber admissions"),
                sc.Tx("Otomatik destek yönlendirme", "Auto support routing"),
                sc.Tx("Otomatik ekipman bakımı", "Auto equipment maintenance"),
            };
            var rules = new[]
            {
                sc.Tx("Kapanışta uzman + $500 kasa varsa $90 nöbet.", "At close: $90 cover with specialist & $500+ cash."),
                sc.Tx("≥34 °C veya ≥%90 dolulukta $45 geçici kapasite.", "At ≥34 °C or ≥90% load, rent $45 burst daily."),
                sc.Tx("Güven ≥80 ise uygun başvuruları boş slota alır.", "At trust ≥80, accept leads into free capacity."),
                sc.Tx("Kıdemli/destek ekibi 4+ bileti otomatik eritir.", "Senior/support staff auto-route to 4+ tickets."),
                sc.Tx("$500 rezerv üstünde bozulan cihazları onarır.", "Services/repairs worn gear above $500 reserve."),
            };

            for (int i = 0; i < Keys.Length; i++)
            {
                var plate = MenuStyle071.Surface(p, 24, 104 + 72 * i, 524, 68, Card);
                string id = Ids[i];
                string key = Keys[i];
                bool on = state.GetBool(key, false);
                Line(plate, id + "Title", names[i], 14, 4, 375, 24, 16);
                Line(plate, id + "Rule", rules[i], 14, 32, 386, 34, 12, MenuStyle071.Muted, true);
                var b = sc.Btn(id, on ? sc.Tx("Açık", "On") : sc.Tx("Kapalı", "Off"), () => SetFlag(sc, key, !on), 405, 4, 104, 30, on, plate);
                MenuStyle071.Nav(b, 104, 28, on, 14);
                b.interactable = live;
            }

            var lead = MenuStyle071.Surface(p, 24, 466, 524, 90, MenuStyle071.WorkCard);
            Line(lead, "PolicyLeadTitle", DisplayText.L("Takım Lideri"), 14, 4, 180, 24, 17);
            string selected = state.GetString("team_lead_id", "");
            string personName = sc.Tx("Atanmadı", "Unassigned");
            foreach (var person in sc.Sim.Employees())
            {
                if (person != null && person.Count > 0 && person.GetString("id", "") == selected)
                    personName = person.GetString("name", "");
            }
            Line(lead, "PolicyLeaderName", personName, 198, 5, 134, 22, 15, Sea);
            Line(lead, "PolicyLeaderRule",
                sc.Tx("$20/gün liderlik primi · Verim +%5. 4+ destek talebinde desteğe, kuyruk boşalınca projeye geçer.",
                      "$20/day premium · +5% output. Auto staff handle 4+ tickets, then return to projects."),
                14, 36, 492, 50, 13, MenuStyle071.Muted, true);
            var change = sc.Btn("PolicyLeaderPicker", sc.Tx("Lideri seç", "Choose lead"), () => SetPicker(sc, true), 338, 4, 169, 32, false, lead);
            var chTmp = change.GetComponentInChildren<TextMeshProUGUI>();
            if (chTmp != null) chTmp.alignment = TextAlignmentOptions.Center;
            change.interactable = live;

            Journal(sc, p, state.GetList("journal"));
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

        public static void Candidates(Menu080 sc, Transform p, Dictionary<string, object> state)
        {
            Line(p, "PolicyCandidateRule",
                sc.Tx("En az 6 yıl deneyimli veya terfi etmiş bir çalışan seç. Atama, günlük bordroya $20 ekler.",
                      "Choose a promoted employee or one with 6+ years of experience. Appointment adds $20 to daily payroll."),
                25, 74, 888, 43, 16, Sea, true);

            var list = MakeScrollList(p, "PolicyCandidates", 24, 128, 890, 347, 6f);
            string leadId = state.GetString("team_lead_id", "");
            int added = 0;

            foreach (var person in sc.Sim.Employees())
            {
                if (person == null || person.Count == 0) continue;
                added++;
                string pid = person.GetString("id", "");
                bool eligible = CeoPolicies.Eligible(person);
                bool current = leadId == pid;

                var card = UiHelpers.CreatePanel($"LeadCard_{pid}", list, Card);
                MenuStyle071.ApplyBoxBorder(card.gameObject, Hex("#ffffff22"), false);
                var le = card.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 70f;
                le.minHeight = 70f;

                Line(card, "LeadName", person.GetString("name", ""), 14, 5, 382, 28, 19);
                string qual = person.GetInt("promotion", 0) > 0
                    ? sc.Tx("Terfi etmiş", "Promoted")
                    : string.Format(sc.Tx("{0} yıl deneyim", "{0} years of experience"), person.GetInt("years", 0));
                Line(card, "LeadQualification", qual + "  ·  " + (eligible ? sc.Tx("Atanabilir", "Eligible") : sc.Tx("Henüz uygun değil", "Not yet eligible")), 14, 36, 599, 24, 15, eligible ? Sea : MenuStyle071.Muted);

                string text = current
                    ? sc.Tx("Mevcut lider", "Current lead")
                    : (eligible ? sc.Tx("Ata · $20/gün", "Assign · $20/day") : sc.Tx("Kıdem gerekli", "Seniority required"));
                var b = sc.Btn("PolicyLead_" + pid, text, () => Choose(sc, pid), 632, 12, 216, 44, current, card);
                var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null) tmp.alignment = TextAlignmentOptions.Center;
                b.interactable = eligible && !current;
            }

            if (added == 0)
            {
                var empty = MenuStyle071.Label(list, sc.Tx("Henüz çalışan yok. İşe aldığın ekip burada görünür.", "No employees yet. New hires will appear here."), 17, MenuStyle071.Muted);
                empty.rectTransform.sizeDelta = new Vector2(860f, 36f);
            }

            sc.Btn("PolicyLeadBack", sc.Tx("Geri", "Back"), () => SetPicker(sc, false), 24, 497, 202, 48, false, p);
            var remove = sc.Btn("PolicyLeadNone", sc.Tx("Liderliği kaldır", "Remove team lead"), () => Choose(sc, ""), 650, 497, 264, 48, false, p);
            remove.interactable = !string.IsNullOrEmpty(leadId);
        }

        public static void Journal(Menu080 sc, Transform p, List<object> entries)
        {
            var panel = MenuStyle071.Surface(p, 561, 106, 355, 450, Hex("#D8E0EAF5"));
            Line(panel, "JournalTitle", DisplayText.L("Otomasyon günlüğü"), 14, 9, 328, 33, 20);
            Line(panel, "JournalSub", sc.Tx("Son kararlar · En yeni önce", "Recent decisions · Newest first"), 14, 42, 330, 24, 14, MenuStyle071.Muted);

            var rows = MakeScrollList(panel, "PolicyJournal", 11, 78, 334, 359, 6f);
            if (entries.Count == 0)
            {
                var hint = MenuStyle071.Label(rows, sc.Tx(
                    "Henüz otomatik karar yok. Bir politika çalıştığında saatini, sonucunu ve tutarını burada görürsün.",
                    "No automated decisions yet. When a policy acts, its time, outcome and amount appear here."), 16, MenuStyle071.Muted);
                hint.textWrappingMode = TextWrappingModes.Normal;
                hint.rectTransform.sizeDelta = new Vector2(316f, 120f);
                return;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[entries.Count - 1 - i] as Dictionary<string, object> ?? new Dictionary<string, object>();
                var card = UiHelpers.CreatePanel($"PolicyEntry{i}", rows, Hex("#E5EBF2"));
                MenuStyle071.ApplyBoxBorder(card.gameObject, Hex("#B6C4D4"), false);
                var le = card.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 75f;
                le.minHeight = 75f;

                int minute = e.GetInt("minute", 0) % 1440;
                if (minute < 0) minute += 1440;
                Line(card, $"PolicyTime{i}", $"{string.Format(sc.Tx("Gün {0}", "Day {0}"), e.GetInt("day", 0))} · {minute / 60:D2}:{minute % 60:D2}", 9, 4, 181, 20, 13, Sea);
                int amount = e.GetInt("amount", 0);
                string valTxt = amount < 0 ? $"−${-amount}" : (amount > 0 ? $"+${amount}" : "$0");
                var cost = Line(card, $"PolicyValue{i}", valTxt, 208, 3, 92, 24, 15, amount < 0 ? MenuStyle071.Gold : MenuStyle071.Muted);
                cost.alignment = TextAlignmentOptions.Right;
                Line(card, $"PolicyAction{i}", Description(sc, e), 9, 28, 295, 41, 15, MenuStyle071.Ink, true);
            }
        }

        public static string Description(Menu080 sc, Dictionary<string, object> e)
        {
            string detail = e.GetString("detail", "");
            return e.GetString("code", "") switch
            {
                "night_cover" => sc.Tx("Uzman gece nöbeti seçildi", "Specialist on-call cover booked"),
                "night_no_expert" => sc.Tx("Nöbet seçilmedi: uygun uzman yok", "On-call skipped: no eligible specialist"),
                "night_reserve" => sc.Tx("Nöbet seçilmedi: $500 rezerv yok", "On-call skipped: below $500 reserve"),
                "night_blocked" => sc.Tx("Nöbet seçilmedi: gece koşulları uygun değil", "On-call skipped: night cover unavailable"),
                "burst" => sc.Tx("Geçici bulut kapasitesi açıldı", "Temporary cloud burst activated"),
                "burst_cash" => sc.Tx("Burst açılmadı: kasa yetersiz", "Burst skipped: insufficient cash"),
                "lead_pay" => sc.Tx("Bordroya liderlik primi: ", "Leadership premium accrued: ") + detail,
                "accept_booking" or "accept_logpulse" or "accept_payshield" => sc.Tx("Abone kabulü: ", "Subscriber accepted: ") + detail,
                "support_route" => sc.Tx("Destek yönlendirme: kuyruk ", "Support routing: queue ") + detail,
                "maintenance" => string.Format(sc.Tx("Otomatik bakım ({0} cihaz)", "Auto maintenance ({0} devices)"), detail),
                "maintenance_cash" => sc.Tx("Bakım atlandı: $500 rezerv yetersiz", "Maintenance skipped: below $500 reserve"),
                _ => sc.Tx("Politika kararı", "Policy decision"),
            };
        }
    }
}
