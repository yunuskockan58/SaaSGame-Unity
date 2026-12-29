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
    /// Semi-transparent Prepaid Multi-Day Contracts panel.
    /// Pure read model until an explicit Quarter/Annual sign click commits state.
    /// </summary>
    public static class PrepaidPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Sea = Hex("#83dbc7");
        public static readonly Color Card = MenuStyle071.WorkCard;
        public static readonly Color CardInner = MenuStyle071.WorkInset;
        public static readonly Color Danger = Hex("#ffab96");

        private static TextMeshProUGUI Line(Menu080 sc, Transform p, string id, string value, float x, float y, float w, float h, int sz, Color tint, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var lbl = sc.ManagementMenu.BoardLine(sc, p, id, value, x, y, w, h, sz, tint);
            if (lbl != null) lbl.alignment = align;
            return lbl;
        }

        private static Button Btn(Menu080 sc, Transform p, string id, string value, Action cb, float x, float y, float w, float h = 34f, bool hot = false)
        {
            var b = sc.Btn(id, value, cb, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), Mathf.RoundToInt(h), hot, p);
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) { tmp.alignment = TextAlignmentOptions.Center; tmp.fontSize = 13; }
            return b;
        }

        private static RectTransform MakeList(Transform p, string id, float x, float y, float w, float h)
        {
            var scrollGo = new GameObject(id, typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(p, false);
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
            vlg.spacing = 6f;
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

        private static RectTransform MakeRow(Transform rows, string id, float h)
        {
            var r = UiHelpers.CreatePanel(id, rows, CardInner);
            MenuStyle071.ApplyBoxBorder(r.gameObject, Hex("#ffffff22"), false);
            var le = r.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            le.minHeight = h;
            return r;
        }

        private static string PlanLabel(Menu080 sc, string key) => key switch
        {
            "pro" => sc.Tx("Kurumsal", "Pro"),
            "business" => sc.Tx("İşletme", "Business"),
            _ => sc.Tx("Başlangıç", "Starter"),
        };

        private static string StatusLabel(Menu080 sc, string status) => status switch
        {
            "completed" => sc.Tx("Tamamlandı", "Completed"),
            "churn" => sc.Tx("Erken ayrılış", "Early churn"),
            "sla_breach" => sc.Tx("SLA ihlali", "SLA breach"),
            _ => status,
        };

        private static string ReasonText(Menu080 sc, string key) => key switch
        {
            "satisfaction" => sc.Tx("Memnuniyet en az 60/100 olmalı.", "Satisfaction must be at least 60/100."),
            "active" => sc.Tx("Bu abonenin zaten aktif peşin sözleşmesi var.", "This subscriber already has an active prepaid contract."),
            "phase" => sc.Tx("Yalnızca açık canlı SaaS iş gününde imzalanabilir.", "Available only during an open live SaaS workday."),
            _ => sc.Tx("Sözleşme imzalanamadı.", "Contract could not be signed."),
        };

        private static void Sign(Menu080 sc, string subId, string term)
        {
            var res = PrepaidContracts.Sign(sc.Sim.State, subId, term);
            if (res.GetBool("ok", false))
            {
                var d = res.GetDict("data");
                string label = term == "quarter" ? sc.Tx("Dönemlik Peşin", "Quarterly Prepaid") : sc.Tx("Yıllık Peşin", "Annual Prepaid");
                sc.ManagementMenu.SubscriberNote = string.Format(
                    sc.Tx("{0} · {1} imzalandı (+${2}, {3} iş günü).", "{0} · {1} signed (+${2}, {3} workdays)."),
                    d.GetString("name", ""), label, d.GetInt("paid_total", 0), d.GetInt("total_days", 0));
            }
            else
            {
                sc.ManagementMenu.SubscriberNote = ReasonText(sc, res.GetString("reason", ""));
            }
            sc.Refresh();
        }

        public static void Draw(Menu080 sc, Transform parent)
        {
            if (sc == null || parent == null) return;
            var d = PrepaidContracts.Snapshot(sc.Sim.State);
            bool en = sc.Locale == "en";

            var p = new GameObject("PrepaidPanel", typeof(RectTransform)).GetComponent<RectTransform>();
            p.SetParent(parent, false);
            MenuStyle071.Place(p, 0, 0, 941, 576);

            Line(sc, p, "PrepaidTitle", sc.Tx("Peşin Sözleşmeler", "Prepaid Contracts"), 26, 10, 620, 40, 28, MenuStyle071.Ink);
            Line(sc, p, "PrepaidIntro",
                sc.Tx("Uygun abonelere (memnuniyet ≥ 60) peşin indirimli paket sun. Erken ayrılış veya SLA ihlalinde orantılı iade + −6 güven uygulanır.",
                      "Offer discounted prepaid terms (satisfaction ≥ 60). Early churn or SLA breach triggers prorated refund + −6 trust."),
                26, 52, 888, 22, 14, MenuStyle071.Muted);

            var active = d.GetList("active");
            var eligible = d.GetList("eligible");
            var ineligible = d.GetList("ineligible");
            var history = d.GetList("history");
            int liability = d.GetInt("liability", 0);
            int refundDue = d.GetInt("refund_due", 0);

            var kpis = new (string Id, string Title, string Value, string Hint, Color Col)[]
            {
                ("PrepaidActiveCount", sc.Tx("Aktif Peşin Sözleşmeler", "Active Prepaid Contracts"),
                    string.Format(sc.Tx("{0} sözleşme", active.Count == 1 ? "{0} contract" : "{0} contracts"), active.Count),
                    string.Format(sc.Tx("Uygun abone: {0}", "Eligible subscribers: {0}"), eligible.Count), Sea),
                ("PrepaidLiability", sc.Tx("Olası İade Yükümlülüğü", "Potential Refund Liability"), $"${liability}",
                    string.Format(sc.Tx("Tahsilat ${0} · İade ${1}", "Collected ${0} · Refunded ${1}"), d.GetInt("total_income", 0), d.GetInt("total_refunded", 0)),
                    liability > 0 ? MenuStyle071.Gold : MenuStyle071.Ink),
                ("PrepaidRefundDue", sc.Tx("Bekleyen İade Borcu", "Unpaid Refund Debt"), $"${refundDue}",
                    string.Format(sc.Tx("İhlal riski: −{0} güven", "Breach penalty: −{0} trust"), d.GetInt("trust_penalty", 6)),
                    refundDue > 0 ? Danger : MenuStyle071.Lime),
            };
            for (int i = 0; i < kpis.Length; i++)
            {
                var k = kpis[i];
                var tile = MenuStyle071.Surface(p, 26 + i * 300, 82, 288, 84, Card);
                Line(sc, tile, k.Id + "Title", k.Title, 14, 6, 260, 22, 14, Sea);
                Line(sc, tile, k.Id, k.Value, 14, 28, 260, 31, 23, k.Col);
                Line(sc, tile, k.Id + "Hint", k.Hint, 14, 58, 260, 20, 13, MenuStyle071.Muted);
            }

            // Left: Eligible subscribers
            var eligBox = MenuStyle071.Surface(p, 26, 178, 452, 338, Card);
            eligBox.name = "PrepaidEligibleCard";
            Line(sc, eligBox, "PrepaidEligibleHeader", string.Format(sc.Tx("Uygun Aboneler · {0}", "Eligible Subscribers · {0}"), eligible.Count), 14, 8, 424, 25, 18, MenuStyle071.Ink);
            var eligRows = MakeList(eligBox, "PrepaidEligibleList", 12, 38, 428, 290);
            if (eligible.Count == 0 && ineligible.Count == 0)
            {
                var empty = MakeRow(eligRows, "PrepaidEmptyEligible", 64);
                Line(sc, empty, "PrepaidNoSubsText", sc.Tx("Ön ödemeye uygun abone yok.", "No subscribers available for prepayment."), 12, 18, 404, 28, 14, MenuStyle071.Muted);
            }
            for (int i = 0; i < eligible.Count; i++)
            {
                if (!(eligible[i] is Dictionary<string, object> e)) continue;
                var q = e.GetDict("quarter");
                var a = e.GetDict("annual");
                var row = MakeRow(eligRows, $"PrepaidEligible{i}", 146);
                Line(sc, row, $"PrepaidEligName{i}", e.GetString("name", ""), 12, 5, 255, 23, 16, MenuStyle071.Ink);
                Line(sc, row, $"PrepaidEligSat{i}", $"{PlanLabel(sc, e.GetString("plan", ""))} · {e.GetInt("satisfaction", 0)}/100", 268, 6, 146, 21, 13, Sea, TextAlignmentOptions.Right);
                Line(sc, row, $"PrepaidEligFee{i}", string.Format(sc.Tx("Normal ücret: ${0}/gün · Erken iade riski: −6 güven", "Daily rate: ${0}/day · Early refund risk: −6 trust"), e.GetInt("daily_fee", 0)), 12, 28, 404, 20, 13, MenuStyle071.Muted);
                Line(sc, row, $"PrepaidQPrev{i}",
                    string.Format(sc.Tx("Dönemlik ({0} iş günü · −%12): +${1} (−${2} ind.) · Risk ${3}", "Quarter ({0} wd · −12%): +${1} (−${2} off) · Risk ${3}"),
                        q.GetInt("total_days", 10), q.GetInt("paid_total", 0), q.GetInt("discount_amount", 0), q.GetInt("refund_max", 0)),
                    12, 51, 404, 20, 13, MenuStyle071.Lime);
                Line(sc, row, $"PrepaidAPrev{i}",
                    string.Format(sc.Tx("Yıllık ({0} iş günü · −%22): +${1} (−${2} ind.) · Risk ${3}", "Annual ({0} wd · −22%): +${1} (−${2} off) · Risk ${3}"),
                        a.GetInt("total_days", 20), a.GetInt("paid_total", 0), a.GetInt("discount_amount", 0), a.GetInt("refund_max", 0)),
                    12, 72, 404, 20, 13, Sea);

                string capId = e.GetString("id", "");
                var bq = Btn(sc, row, $"PrepaidSignQuarter{i}", string.Format(sc.Tx("10 Gün Peşin · ${0}", "10d Prepaid · ${0}"), q.GetInt("paid_total", 0)), () => Sign(sc, capId, "quarter"), 12, 99, 198, 36, true);
                var ba = Btn(sc, row, $"PrepaidSignAnnual{i}", string.Format(sc.Tx("20 Gün Peşin · ${0}", "20d Prepaid · ${0}"), a.GetInt("paid_total", 0)), () => Sign(sc, capId, "annual"), 218, 99, 198, 36, false);
                bq.interactable = q.GetBool("eligible", false);
                ba.interactable = a.GetBool("eligible", false);
            }
            for (int i = 0; i < ineligible.Count; i++)
            {
                if (!(ineligible[i] is Dictionary<string, object> u)) continue;
                var row = MakeRow(eligRows, $"PrepaidIneligible{i}", 56);
                Line(sc, row, $"PrepaidIneligName{i}", u.GetString("name", ""), 12, 6, 260, 22, 15, MenuStyle071.Muted);
                Line(sc, row, $"PrepaidIneligSat{i}", $"{u.GetInt("satisfaction", 0)}/100", 280, 6, 134, 22, 14, Danger, TextAlignmentOptions.Right);
                Line(sc, row, $"PrepaidIneligWhy{i}", sc.Tx("Uygun değil: memnuniyet en az 60 olmalı.", "Ineligible: satisfaction must be at least 60."), 12, 29, 404, 20, 13, MenuStyle071.Gold);
            }

            // Right: Active contracts & history
            var actBox = MenuStyle071.Surface(p, 492, 178, 422, 338, Card);
            actBox.name = "PrepaidActiveCard";
            Line(sc, actBox, "PrepaidActiveHeader", sc.Tx("Aktif Sözleşmeler ve Geçmiş", "Active Contracts & History"), 14, 8, 394, 25, 18, MenuStyle071.Ink);
            var actRows = MakeList(actBox, "PrepaidActiveList", 12, 38, 398, 290);
            if (active.Count == 0 && history.Count == 0)
            {
                var empty = MakeRow(actRows, "PrepaidEmptyActive", 64);
                Line(sc, empty, "PrepaidNoActiveText", sc.Tx("Henüz aktif peşin sözleşme yok.", "No active prepaid contracts yet."), 12, 18, 374, 28, 14, MenuStyle071.Muted);
            }
            for (int i = 0; i < active.Count; i++)
            {
                if (!(active[i] is Dictionary<string, object> c)) continue;
                var row = MakeRow(actRows, $"PrepaidActive{i}", 96);
                Line(sc, row, $"PrepaidActName{i}", c.GetString("name", ""), 12, 5, 240, 22, 15, MenuStyle071.Ink);
                Line(sc, row, $"PrepaidActTerm{i}", c.GetString(en ? "label_en" : "label_tr", ""), 256, 6, 128, 21, 13, Sea, TextAlignmentOptions.Right);
                string dateSpan = $"{c.GetString(en ? "start_date_en" : "start_date_tr", "")} → {c.GetString(en ? "end_date_en" : "end_date_tr", "")}";
                Line(sc, row, $"PrepaidActDates{i}", string.Format(sc.Tx("Kilit: {0}", "Lock: {0}"), dateSpan), 12, 29, 374, 20, 13, MenuStyle071.Muted);
                Line(sc, row, $"PrepaidActRem{i}", string.Format(sc.Tx("Kalan: {0}/{1} iş günü · Peşin: ${2}", "Left: {0}/{1} wd · Paid: ${2}"), c.GetInt("remaining_days", 0), c.GetInt("total_days", 0), c.GetInt("paid_total", 0)), 12, 50, 374, 20, 13, MenuStyle071.Lime);
                Line(sc, row, $"PrepaidActRisk{i}", string.Format(sc.Tx("Olası iade riski: ${0} · İhlalde −6 güven", "Refund risk: ${0} · Breach −6 trust"), c.GetInt("refund_risk", 0)), 12, 70, 374, 20, 13, MenuStyle071.Gold);
            }
            int histCount = Mathf.Min(history.Count, 8);
            for (int i = 0; i < histCount; i++)
            {
                if (!(history[i] is Dictionary<string, object> h)) continue;
                var row = MakeRow(actRows, $"PrepaidHist{i}", 64);
                string st = h.GetString("status", "");
                Line(sc, row, $"PrepaidHistName{i}", h.GetString("name", ""), 12, 6, 232, 22, 14, MenuStyle071.Ink);
                Line(sc, row, $"PrepaidHistStatus{i}", StatusLabel(sc, st), 246, 6, 138, 21, 13, st == "completed" ? Sea : Danger, TextAlignmentOptions.Right);
                Line(sc, row, $"PrepaidHistMeta{i}", string.Format(sc.Tx("Gün {0} · İade: ${1} (ödenen ${2})", "Day {0} · Refund: ${1} (paid ${2})"), h.GetInt("closed_day", 0), h.GetInt("refund_total", 0), h.GetInt("refund_paid", 0)), 12, 32, 374, 22, 13, MenuStyle071.Muted);
            }

            string note = sc.ManagementMenu.SubscriberNote;
            if (string.IsNullOrEmpty(note))
                note = sc.Tx("Peşin sözleşme süresince günlük abonelik ücreti kesilmez. Dönem bitince normal günlük tahsilata dönülür.", "Daily subscription fees are waived during prepaid terms. Normal daily billing resumes automatically afterward.");
            Line(sc, p, "PrepaidFeedback", note, 26, 526, 888, 30, 15, !string.IsNullOrEmpty(sc.ManagementMenu.SubscriberNote) ? MenuStyle071.Lime : Sea);
        }
    }
}
