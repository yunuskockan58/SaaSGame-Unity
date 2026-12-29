using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;

namespace SaaSGame.UI
{
    /// <summary>
    /// Full-screen Bankruptcy / Company Closed modal overlay.
    /// </summary>
    public static class BankruptcyOverlay
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Backdrop = Hex("#1E293B80");
        public static readonly Color PanelBg = Hex("#D8E0EAF5");
        public static readonly Color CardBg = Hex("#1b333d");
        public static readonly Color Red = Hex("#ff9f87");
        public static readonly Color Amber = Hex("#f4c46b");
        public static readonly Color Sea = Hex("#74daca");

        public static string CauseLabel(Menu080 sc, string code) => code switch
        {
            "unpaid_wages" => sc.Tx("Ödenmemiş maaş borçları", "Unpaid wage arrears"),
            "overdue_loan" => sc.Tx("Gecikmiş ticari kredi borcu", "Overdue commercial loan"),
            "calendar_debt" => sc.Tx("Ödenmemiş kira ve sabit ofis giderleri", "Unpaid rent & fixed office bills"),
            "tax_arrears" => sc.Tx("Ödenmemiş kurumlar vergisi borcu", "Unpaid corporate tax arrears"),
            "sla_arrears" => sc.Tx("Bekleyen SLA telafi borçları", "Outstanding SLA credit arrears"),
            "power_arrears" => sc.Tx("Ödenmemiş sistem odası enerji borcu", "Unpaid server room power arrears"),
            "prepaid_arrears" => sc.Tx("Ödenmemiş peşin sözleşme iadesi", "Unpaid prepaid contract refunds"),
            "staff_resignations" => sc.Tx("Kriz sürecinde istifa eden çalışanlar", "Staff resignations during distress"),
            _ => code,
        };

        public static string CauseText(string code, bool en) => code switch
        {
            "unpaid_wages" => en ? "Unpaid wage arrears" : "Ödenmemiş maaş borçları",
            "overdue_loan" => en ? "Overdue commercial loan" : "Gecikmiş ticari kredi borcu",
            "calendar_debt" => en ? "Unpaid rent & fixed office bills" : "Ödenmemiş kira ve sabit ofis giderleri",
            "tax_arrears" => en ? "Unpaid corporate tax arrears" : "Ödenmemiş kurumlar vergisi borcu",
            "sla_arrears" => en ? "Outstanding SLA credit arrears" : "Bekleyen SLA telafi borçları",
            "power_arrears" => en ? "Unpaid server room power arrears" : "Ödenmemiş sistem odası enerji borcu",
            "prepaid_arrears" => en ? "Unpaid prepaid contract refunds" : "Ödenmemiş peşin sözleşme iadesi",
            "staff_resignations" => en ? "Staff resignations during distress" : "Kriz sürecinde istifa eden çalışanlar",
            _ => code,
        };

        public static RectTransform Draw(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return null;
            var info = InsolvencyTracker.Summary(sc.Sim.State);

            var guard = UiHelpers.CreatePanel("BankruptcyOverlay", sc.Paper, Backdrop);
            guard.GetComponent<Image>().raycastTarget = true;
            MenuStyle071.Place(guard, 0, 0, 1280, 720);

            var card = MenuStyle071.Surface(guard, 190, 76, 900, 568, PanelBg);
            card.name = "BankruptcyCard";

            sc.Put(sc.Tx("İFLAS  ·  ŞİRKET KAPANDI", "BANKRUPT  ·  COMPANY CLOSED"), 32, 22, 836, 38, 28, Red, card);
            sc.Put(
                sc.Tx(
                    "25 iş günlük konkordato süreci sonunda likidite toparlanamadı ve şirket faaliyetleri durduruldu.",
                    "After 25 business days in insolvency watch, liquidity could not be restored and operations closed."),
                32, 66, 836, 44, 16, MenuStyle071.Ink, card);

            string companyName = sc.Sim != null ? sc.Sim.State.GetDict("founder").GetString("company", "") : "";
            if (!string.IsNullOrEmpty(companyName))
                sc.Put(companyName, 32, 112, 836, 26, 17, Amber, card);

            int bDay = info.GetInt("bankrupt_day", 0);
            int daysSurvived = Mathf.Max(1, bDay > 0 ? bDay : info.GetInt("day", 1));
            int peakCash = info.GetInt("peak_cash", 0);
            int peakSubs = info.GetInt("peak_subscribers", 0);
            var resigned = info.GetList("resigned_names");

            var metrics = new (string Id, string Label, string Value, Color Col)[]
            {
                ("BankruptDays", sc.Tx("Hayatta kalınan gün", "Days survived"), string.Format(sc.Tx("{0} gün", "{0} days"), daysSurvived), Sea),
                ("BankruptPeakCash", sc.Tx("Zirve nakit", "Peak cash"), $"${peakCash}", MenuStyle071.Gold),
                ("BankruptPeakSubs", sc.Tx("Zirve abone", "Peak subscribers"), peakSubs.ToString(), MenuStyle071.Lime),
                ("BankruptResigned", sc.Tx("İstifa eden personel", "Resigned staff"), resigned.Count.ToString(), resigned.Count > 0 ? Red : MenuStyle071.Muted),
            };
            for (int i = 0; i < metrics.Length; i++)
            {
                var m = metrics[i];
                var tile = MenuStyle071.Surface(card, 32 + i * 212, 148, 200, 92, CardBg);
                tile.name = m.Id + "Tile";
                sc.Put(m.Label, 14, 10, 172, 24, 14, MenuStyle071.Muted, tile);
                sc.Put(m.Value, 14, 38, 172, 40, 24, m.Col, tile);
            }

            var causeBox = MenuStyle071.Surface(card, 32, 256, 836, 212, CardBg);
            causeBox.name = "BankruptcyCausesBox";
            sc.Put(sc.Tx("İflas Nedenleri", "Bankruptcy Causes"), 18, 12, 800, 28, 18, Amber, causeBox);

            var causes = info.GetList("causes");
            if (causes.Count == 0)
            {
                sc.Put(sc.Tx("• Süreğen negatif likidite ve ödenemeyen borç birikimi", "• Persistent negative liquidity and unpaid debt accumulation"), 18, 48, 800, 28, 16, MenuStyle071.Ink, causeBox);
            }
            else
            {
                int maxRows = Mathf.Min(5, causes.Count);
                for (int idx = 0; idx < maxRows; idx++)
                {
                    string lbl = "•  " + CauseLabel(sc, causes[idx]?.ToString() ?? "");
                    sc.Put(lbl, 18, 46 + idx * 28, 800, 26, 15, MenuStyle071.Ink, causeBox);
                }
            }

            if (resigned.Count > 0)
            {
                int count = Mathf.Min(4, resigned.Count);
                var names = new string[count];
                for (int i = 0; i < count; i++) names[i] = resigned[i]?.ToString() ?? "";
                sc.Put(string.Format(sc.Tx("Ayrılan çalışanlar: {0}", "Departed staff: {0}"), string.Join(", ", names)), 18, 182, 800, 24, 14, Red, causeBox);
            }

            bool canLoad = sc.HasValidSave();
            var loadBtn = sc.Btn("BankruptcyLoadSave", sc.Tx("Son Kaydı Yükle", "Load Last Save"), () => sc.LoadLastValidSave(), 32, 490, 404, 52, canLoad, card);
            var loadTmp = loadBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (loadTmp != null) loadTmp.alignment = TextAlignmentOptions.Center;
            loadBtn.interactable = canLoad;

            var newBtn = sc.Btn("BankruptcyNewCompany", sc.Tx("Yeni Şirket Kur", "Start New Company"), () => sc.NewShift(), 464, 490, 404, 52, !canLoad, card);
            var newTmp = newBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (newTmp != null) newTmp.alignment = TextAlignmentOptions.Center;

            return guard;
        }
    }
}
