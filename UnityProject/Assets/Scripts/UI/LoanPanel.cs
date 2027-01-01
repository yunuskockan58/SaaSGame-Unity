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
    /// Commercial installment loans panel shown inside the Finance tab scroll ledger.
    /// </summary>
    public static class LoanPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Card = MenuStyle071.WorkCard;
        public static readonly Color CardAlt = MenuStyle071.WorkInset;
        public static readonly Color Teal = Hex("#1B6E62");
        public static readonly Color Red = Hex("#A8322D");

        public static TextMeshProUGUI Line(
            Menu080 sc,
            Transform p,
            string id,
            string caption,
            float x,
            float y,
            float w,
            float h,
            int px,
            Color color,
            bool right = false)
        {
            var label = sc.ManagementMenu.BoardLine(sc, p, id, caption, x, y, w, h, px, color);
            if (label != null && right) label.alignment = TextAlignmentOptions.Right;
            return label;
        }

        public static string ReasonText(Menu080 sc, string key, int minTrust = 0) => key switch
        {
            "active_loan" => sc.Tx("Aynı anda yalnızca 1 aktif kredi alınabilir.", "Only 1 active loan is allowed at a time."),
            "banned" => sc.Tx("Temerrüt nedeniyle yeni kredi yasaklı.", "New loans are blocked due to default."),
            "trust" => string.Format(sc.Tx("En az {0} güven puanı gerekir.", "Requires at least {0} trust."), minTrust),
            "unavailable" => sc.Tx("Yalnızca canlı ofis mesaisinde kullanılabilir.", "Available only during live office hours."),
            "cash" => sc.Tx("Kasa erken kapama tutarını karşılamıyor.", "Insufficient cash for early payoff."),
            "loan_overdue" => sc.Tx("Gecikmiş kredi borcu varken kilitli.", "Locked while loan debt is overdue."),
            "loan_default" => sc.Tx("Kredi temerrüdü nedeniyle kilitli.", "Locked due to loan default."),
            _ => "",
        };

        public static void TakeLoan(Menu080 sc, string id)
        {
            if (BankLoans.Take(sc.Sim.State, id)) sc.Refresh();
        }

        public static void PayoffLoan(Menu080 sc)
        {
            if (BankLoans.EarlyPayoff(sc.Sim.State)) sc.Refresh();
        }

        public static void Draw(Menu080 sc, Transform rows)
        {
            if (sc == null || rows == null) return;
            var snap = BankLoans.Snapshot(sc.Sim.State);
            var active = snap.GetDict("active");
            bool hasActive = active.Count > 0;
            float cardH = hasActive ? 388f : 260f;

            var card = UiHelpers.CreatePanel("LoanPanel", rows, Card);
            MenuStyle071.ApplyBoxBorder(card.gameObject, MenuStyle071.Border, false);
            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = cardH;
            le.minHeight = cardH;
            card.sizeDelta = new Vector2(866f, cardH);

            Line(sc, card, "LoanPanelTitle", sc.Tx("Ticari Krediler", "Commercial Loans"), 16, 10, 320, 30, 20, MenuStyle071.Ink);

            string status = sc.Tx("Aktif kredi yok", "No active loan");
            Color statusColor = Teal;
            if (snap.GetBool("defaulted", false) || snap.GetBool("banned", false))
            {
                status = string.Format(sc.Tx("Temerrüt · Yasak: Gün {0}", "Default · Banned until Day {0}"), snap.GetInt("ban_until_day", 0));
                statusColor = Red;
            }
            else if (hasActive && snap.GetInt("overdue", 0) > 0)
            {
                status = string.Format(sc.Tx("Gecikme: ${0} ({1}/3)", "Overdue: ${0} ({1}/3)"), snap.GetInt("overdue", 0), active.GetInt("missed_streak", 0));
                statusColor = Red;
            }
            else if (hasActive)
            {
                status = string.Format(sc.Tx("Aktif kredi: {0}/{1} taksit kaldı", "Active loan: {0}/{1} left"), active.GetInt("remaining_installments", 0), active.GetInt("total_installments", 0));
                statusColor = MenuStyle071.Gold;
            }
            Line(sc, card, "LoanPanelStatus", status, 350, 13, 500, 26, 15, statusColor, true);

            Line(sc, card, "LoanPanelRule",
                sc.Tx("İş günü kapanışında otomatik çekilir · Gecikme +%15 / −4 güven · 3 gecikme: temerrüt (−8 güven, 10 iş günü yasak).",
                      "Auto-debited on workdays · Late +15% / −4 trust · 3 misses: default (−8 trust, 10-workday ban)."),
                16, 40, 834, 22, 13, MenuStyle071.Muted);

            bool en = sc.Locale == "en";
            var offers = snap.GetList("offers");
            for (int i = 0; i < offers.Count; i++)
            {
                if (!(offers[i] is Dictionary<string, object> o)) continue;
                string id = o.GetString("id", "");
                var tile = MenuStyle071.Surface(card, 16 + i * 423, 66, 411, 180, CardAlt);
                tile.name = "LoanCard_" + id;

                Line(sc, tile, "LoanTitle_" + id, o.GetString(en ? "name_en" : "name_tr", id), 14, 8, 260, 26, 17, MenuStyle071.Ink);
                int minTrust = o.GetInt("min_trust", 0);
                string req = minTrust > 0 ? string.Format(sc.Tx("Güven {0}+", "Trust {0}+"), minTrust) : sc.Tx("Şartsız", "No min trust");
                Line(sc, tile, "LoanReq_" + id, req, 276, 10, 121, 22, 13, sc.Sim.Trust < minTrust ? MenuStyle071.Gold : Teal, true);

                Line(sc, tile, "LoanPayout_" + id,
                    string.Format(sc.Tx("Brüt ${0} · Kesinti %{1} (${2}) · Net ${3}", "Gross ${0} · Fee {1}% (${2}) · Net ${3}"),
                        o.GetInt("gross", 0), o.GetInt("fee_pct", 0), o.GetInt("fee", 0), o.GetInt("net", 0)),
                    14, 38, 383, 22, 14, MenuStyle071.Lime);
                Line(sc, tile, "LoanRepay_" + id,
                    string.Format(sc.Tx("Faiz %{0} · Toplam geri ödeme ${1}", "Interest {0}% · Total repay ${1}"),
                        o.GetInt("interest_pct", 0), o.GetInt("total_repay", 0)),
                    14, 62, 383, 22, 14, MenuStyle071.Ink);

                int inst = o.GetInt("installments", 0);
                int daily = o.GetInt("daily", 0);
                int lastInst = o.GetInt("last_installment", daily);
                string schedule = lastInst != daily
                    ? string.Format(sc.Tx("{0} iş günü × ${1}/gün (son taksit ${2})", "{0} workdays × ${1}/day (final ${2})"), inst, daily, lastInst)
                    : string.Format(sc.Tx("{0} iş günü × ${1}/gün", "{0} workdays × ${1}/day"), inst, daily);
                Line(sc, tile, "LoanSchedule_" + id, schedule, 14, 86, 383, 22, 14, Teal);

                string why = o.GetString("reason", "");
                string note = string.IsNullOrEmpty(why)
                    ? sc.Tx("Erken kapama: kalan anapara + gecikme + %4 ücret", "Early payoff: remaining principal + overdue + 4% fee")
                    : ReasonText(sc, why, minTrust);
                Line(sc, tile, "LoanHint_" + id, note, 14, 111, 383, 20, 13, string.IsNullOrEmpty(why) ? MenuStyle071.Muted : Red);

                string capId = id;
                bool enabled = o.GetBool("enabled", false);
                var b = sc.Btn("LoanTake_" + id, string.Format(sc.Tx("Kredi çek  ·  +${0}", "Take loan  ·  +${0}"), o.GetInt("net", 0)), () => TakeLoan(sc, capId), 14, 133, 383, 38, enabled, tile);
                var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null) tmp.alignment = TextAlignmentOptions.Center;
                b.interactable = enabled;
            }

            if (hasActive)
            {
                var box = MenuStyle071.Surface(card, 16, 256, 834, 116, active.GetInt("overdue", 0) == 0 ? Hex("#FFFFFF") : Hex("#EBD2D2"));
                box.name = "LoanActiveCard";
                string aname = active.GetString(en ? "name_en" : "name_tr", "");
                Line(sc, box, "LoanActiveTitle", string.Format(sc.Tx("Aktif: {0}", "Active: {0}"), aname), 14, 8, 430, 26, 17, MenuStyle071.Ink);
                Line(sc, box, "LoanActiveRemaining",
                    string.Format(sc.Tx("Kalan: {0}/{1} taksit · ${2} · Günlük ${3}", "Left: {0}/{1} · ${2} · Daily ${3}"),
                        active.GetInt("remaining_installments", 0), active.GetInt("total_installments", 0),
                        snap.GetInt("remaining_total", 0), active.GetInt("next_due", 0)),
                    446, 10, 374, 24, 15, Teal, true);

                string warn = string.Format(sc.Tx("Ödenen toplam: ${0} · Gecikme yok", "Total paid: ${0} · Current"), active.GetInt("paid_total", 0));
                Color warnColor = MenuStyle071.Muted;
                if (active.GetBool("defaulted", false))
                {
                    warn = string.Format(sc.Tx("TEMERRÜT · Gecikmiş borç ${0} · Ceza ${1} · Yasak: Gün {2} · Genişletme ve Kurumsal kampanya kilitli",
                                               "DEFAULT · Overdue ${0} · Fees ${1} · Ban until Day {2} · Expansion & Enterprise locked"),
                        active.GetInt("overdue", 0), active.GetInt("penalties", 0), snap.GetInt("ban_until_day", 0));
                    warnColor = Red;
                }
                else if (active.GetInt("overdue", 0) > 0)
                {
                    warn = string.Format(sc.Tx("Gecikme: ${0} (ceza ${1}) · Ardışık gecikme {2}/3 · Genişletme ve Kurumsal kampanya kilitli",
                                               "Overdue: ${0} (fees ${1}) · Missed streak {2}/3 · Expansion & Enterprise locked"),
                        active.GetInt("overdue", 0), active.GetInt("penalties", 0), active.GetInt("missed_streak", 0));
                    warnColor = Red;
                }
                Line(sc, box, "LoanActiveStatus", warn, 14, 38, 806, 22, 13, warnColor);

                var q = snap.GetDict("payoff");
                int qTotal = q.GetInt("total", 0);
                string preview = string.Format(
                    sc.Tx("Erken kapama: anapara ${0} + gecikme ${1} + %4 ücret ${2} = ${3}",
                          "Early payoff: principal ${0} + overdue ${1} + 4% fee ${2} = ${3}"),
                    q.GetInt("remaining_principal", 0), q.GetInt("overdue", 0), q.GetInt("fee", 0), qTotal);
                Line(sc, box, "LoanPayoffPreview", preview, 14, 69, 558, 28, 14, qTotal > sc.Sim.Cash ? MenuStyle071.Gold : MenuStyle071.Lime);

                bool qAvail = q.GetBool("available", false);
                var payBtn = sc.Btn("LoanPayoffBtn", string.Format(sc.Tx("Erken Kapat · ${0}", "Early Payoff · ${0}"), qTotal), () => PayoffLoan(sc), 582, 65, 238, 40, qAvail, box);
                var payTmp = payBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (payTmp != null) payTmp.alignment = TextAlignmentOptions.Center;
                payBtn.interactable = qAvail;
            }
        }
    }
}
