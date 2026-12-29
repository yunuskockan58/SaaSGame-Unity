using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;

namespace SaaSGame.UI
{
    /// <summary>
    /// Infrastructure resilience panel (multi-zone failover & managed traffic shield).
    /// </summary>
    public static class ResiliencePanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Teal = Hex("#36537E");
        public static readonly Color Amber = Hex("#78350F");

        public static string Reason(Menu080 sc, string key) => key switch
        {
            "phase" => sc.Tx("Canlı hizmet vardiyası gerekli.", "Requires a live service shift."),
            "night" => sc.Tx("Gece kilitli. Sabah 09:00–09:30’da değiştir.", "Locked overnight. Change at 09:00–09:30."),
            "weekend" => sc.Tx("Karar penceresi bir sonraki iş günü.", "Next change: the next workday."),
            "time" => sc.Tx("Yalnızca 09:00–09:30 arasında değişir.", "Changes are available only at 09:00–09:30."),
            "used" => sc.Tx("Bugünkü seçim yapıldı. Sonraki iş gününü bekle.", "Choice made today. Change next workday."),
            "cash" => sc.Tx("Kurulum veya günlük ücret için kasa yetersiz.", "Insufficient cash for setup or daily fees."),
            _ => "",
        };

        public static void Toggle(Menu080 sc, string kind, bool on)
        {
            bool ok = ResilienceOps.Toggle(sc.Sim.State, kind, on);
            sc.ManagementMenu.SubscriberNote = ok
                ? sc.Tx("Altyapı seçimi kaydedildi.", "Infrastructure choice saved.")
                : sc.Tx("İşlem uygulanmadı. Güncel maliyet ve koşulları kontrol et.", "No change. Check the current price and conditions.");
            sc.Refresh();
        }

        public static void Draw(Menu080 sc, Transform parent)
        {
            if (sc == null || parent == null) return;
            var d = ResilienceOps.Snapshot(sc.Sim.State);

            var panel = new GameObject("ResiliencePanel", typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(parent, false);
            MenuStyle071.Place(panel, 0, 0, 941, 576);

            SubscriberPanel.Line(sc, panel, "ResilienceTitle", sc.Tx("Altyapı Dayanıklılığı", "Infrastructure resilience"), 26, 10, 658, 45, 31, MenuStyle071.Ink);
            string window = sc.Sim.Phase > 8
                ? sc.Tx("Son canlı vardiyanın kaydı  ·  Bu dönemde sabit günlük ücret işlemez.", "Last live-shift settings  ·  Daily operating fees do not accrue in this chapter.")
                : sc.Tx("İş günleri 09:00–09:30  ·  Bölge ve ağ koruması ayrı kararlardır.", "Workdays 09:00–09:30  ·  Region and traffic protection are independent.");
            SubscriberPanel.Line(sc, panel, "ResilienceWindow", window, 27, 56, 881, 24, 16, MenuStyle071.Muted);

            bool warning = d.GetBool("warning", false);
            bool enrolled = d.GetBool("enrolled", false);
            var band = MenuStyle071.Surface(panel, 26, 91, 887, 69, warning ? Hex("#E8DEC1") : Hex("#E5EBF2"));
            string whenText = string.Format(sc.Tx("Gün {0}", "Day {0}"), d.GetInt("warning_day", 1));
            string forecast = enrolled ? sc.Tx("Ağ Yoğunluğu Uyarısı", "Traffic surge warning") : sc.Tx("Planı etkinleştirirsen: ağ yoğunluğu", "If you opt in: traffic surge");
            SubscriberPanel.Line(sc, band, "ResilienceWarning", warning ? $"{forecast}  ·  {whenText}" : sc.Tx("Ağ görünümü  ·  Olağan", "Traffic outlook  ·  Normal"), 14, 5, 855, 28, 19, warning ? Amber : Teal);

            string warnText = warning
                ? (enrolled ? sc.Tx("Kalkan veya uygun ağ uzmanı yoğunluğu karşılar.", "Shield or eligible network specialist absorbs the surge.")
                            : sc.Tx("Etkinleştirmezsen mevcut trafik kararları geçerli; yeni yoğunluk cezası yok.", "If you do not opt in, existing traffic decisions apply; no new surge penalty."))
                : sc.Tx("Yakın vadede bildirilmiş bir yoğunluk dalgası yok.", "No imminent traffic surge has been reported.");
            SubscriberPanel.Line(sc, band, "ResilienceWarningDetail", warnText, 14, 36, 855, 23, 16, MenuStyle071.Muted);

            DrawLayer(sc, panel, d, true, 26);
            DrawLayer(sc, panel, d, false, 477);

            var strip = MenuStyle071.Surface(panel, 26, 445, 887, 77, MenuStyle071.WorkCard);
            bool network = d.GetBool("network", false);
            SubscriberPanel.Line(sc, strip, "ResilienceNetwork", network ? sc.Tx("Ağ uzmanı görevde", "Network specialist available") : sc.Tx("Aktif ağ uzmanı yok", "No active network specialist"), 14, 6, 858, 26, 18, network ? Teal : MenuStyle071.Ink);
            SubscriberPanel.Line(sc, strip, "ResilienceNetworkEffect",
                sc.Tx("Uzman: kalkan $40 → $25/gün. Çoklu bölgeyle kurumsal SLA memnuniyeti +1/gün.",
                      "Specialist: shield $40 → $25/day. With failover: enterprise SLA satisfaction +1/day."),
                14, 39, 855, 25, 16, MenuStyle071.Muted);

            string note = sc.ManagementMenu.SubscriberNote;
            if (string.IsNullOrEmpty(note))
                note = enrolled
                    ? sc.Tx("Yedekleme veriyi kurtarır. Trafik dağıtımı hizmeti ayakta tutar.", "Backups recover data. Failover keeps service available.")
                    : sc.Tx("İlk etkinleştirme yoğunluk planını başlatır. O zamana kadar mevcut trafik kararları korunur.", "First activation opts into surge operations. Until then, existing traffic decisions stay unchanged.");
            SubscriberPanel.Line(sc, panel, "ResilienceFeedback", note, 27, 536, 883, 28, 16, Teal);
        }

        private static void DrawLayer(Menu080 sc, Transform p, Dictionary<string, object> d, bool region, float x)
        {
            string id = region ? "ResilienceFailover" : "ResilienceShield";
            string kind = region ? "failover" : "shield";
            bool on = d.GetBool(region ? "failover" : "shield", false);
            string why = d.GetString(region ? "failover_reason" : "shield_reason", "");
            int price = d.GetInt(region ? "failover_quote" : "shield_quote", 0);

            var card = MenuStyle071.Surface(p, x, 175, 436, 256, SubscriberPanel.Card);
            string title = region ? sc.Tx("Çoklu Bölge Trafik Dağıtımı", "Multi-zone failover") : sc.Tx("Yönetilen Ağ Kalkanı", "Managed traffic shield");
            SubscriberPanel.Line(sc, card, id + "Title", title, 14, 8, 409, 32, 22, MenuStyle071.Ink);
            string status = region
                ? (on ? sc.Tx("Çoklu Bölge Aktif", "Multi-zone active") : sc.Tx("Tek Bölge", "Single zone"))
                : (on ? sc.Tx("Kalkan Aktif", "Shield active") : sc.Tx("Kalkan Kapalı", "Shield off"));
            SubscriberPanel.Line(sc, card, id + "Status", status, 14, 43, 409, 27, 18, on ? Teal : MenuStyle071.Muted);

            string cost, impact, detail;
            if (region)
            {
                string setup = d.GetBool("installed", false) ? sc.Tx("Kurulum ödendi", "Setup paid") : string.Format(sc.Tx("Kurulum ${0}", "Setup ${0}"), d.GetInt("setup", ResilienceOps.Setup));
                cost = setup + string.Format(sc.Tx("  ·  ${0} / iş günü", "  ·  ${0} / workday"), d.GetInt("region_cost", ResilienceOps.Region));
                impact = sc.Tx("Kesinti SLA’sını korur; arıza kuyruğu yarıya iner.", "Protects outage SLA; halves incident backlog.");
                detail = sc.Tx("Veri kaybını önlemez; yedek denetimi sürer.", "Does not prevent data loss or waive backup audits.");
            }
            else
            {
                cost = string.Format(sc.Tx("Kurulum $0  ·  ${0} / iş günü", "Setup $0  ·  ${0} / workday"), d.GetInt("shield_cost", ResilienceOps.Shield));
                impact = sc.Tx("Yoğunluk dalgasının ek kuyruğunu engeller.", "Absorbs excess demand from a traffic surge.");
                detail = sc.Tx("Korumasız etki: +5 destek, −3 güven.", "Uncovered surge: +5 backlog, −3 trust.");
            }
            SubscriberPanel.Line(sc, card, id + "Quote", cost, 14, 76, 408, 27, 17, Teal);
            SubscriberPanel.Line(sc, card, id + "Impact", impact, 14, 110, 408, 22, 15, MenuStyle071.Ink);
            SubscriberPanel.Line(sc, card, id + "Detail", detail, 14, 137, 409, 22, 15, MenuStyle071.Muted);

            string action = on ? sc.Tx("Devre dışı bırak", "Disable") : string.Format(sc.Tx("Etkinleştir  ·  ${0}", "Enable  ·  ${0}"), price);
            bool canToggle = d.GetBool(region ? "can_failover" : "can_shield", false);
            var b = SubscriberPanel.Btn(sc, card, id + "Toggle", action, () => Toggle(sc, kind, !on), 14, 171, 408, !on);
            b.interactable = canToggle;

            string explanation = Reason(sc, why);
            if (d.GetBool(kind + "_lapsed", false))
                explanation = sc.Tx("Günlük ücret karşılanamadı; koruma durdu.", "Protection stopped: insufficient cash for renewal.");
            if (string.IsNullOrEmpty(explanation))
                explanation = on
                    ? sc.Tx("Kapatma ücretsiz; ödenen tutarlar iade edilmez.", "No cancellation fee; paid fees are not refunded.")
                    : string.Format(sc.Tx("Onayla: bugün kasadan ${0} düşer.", "Confirm: pay ${0} from cash today."), price);
            SubscriberPanel.Line(sc, card, id + "Rule", explanation, 14, 220, 409, 26, 14, !b.interactable ? Amber : MenuStyle071.Muted);
        }
    }
}
