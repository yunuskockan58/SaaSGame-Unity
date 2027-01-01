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
    /// Managed Database & Backup service panel; every mutation goes through ManagedServices.
    /// </summary>
    public static class ManagedServicesPanel
    {
        private static void ShowTab(Menu080 sc, bool customers)
        {
            sc.ManagementMenu.ManagedCustomers = customers;
            sc.ManagementMenu.SubscriberNote = "";
            sc.Refresh();
        }

        private static void ChooseMode(Menu080 sc, string mode)
        {
            if (ManagedServices.Snapshot(sc.Sim.State).GetString("mode", "") == mode) return;
            bool ok = ManagedServices.SetMode(sc.Sim.State, mode);
            sc.ManagementMenu.SubscriberNote = ok
                ? sc.Tx("İşletme modeli güncellendi.", "Operating model updated.")
                : sc.Tx("Model değişmedi. Yalnızca gün başında değiştirilebilir.", "Mode unchanged. Switch only at the start of the day.");
            sc.Refresh();
        }

        private static void LeadAction(Menu080 sc, string id, bool approve)
        {
            bool ok = approve ? ManagedServices.Accept(sc.Sim.State, id) : ManagedServices.Decline(sc.Sim.State, id);
            if (!ok)
                sc.ManagementMenu.SubscriberNote = sc.Tx("İşlem yapılmadı. Başvuruyu ve kapasiteyi yeniden kontrol et.", "No change. Check the lead and capacity.");
            else if (approve)
                sc.ManagementMenu.SubscriberNote = sc.Tx("DB müşterisi kabul edildi. Hizmet ve faturalama yarın başlar.", "DB client accepted. Service and billing start tomorrow.");
            else
                sc.ManagementMenu.SubscriberNote = sc.Tx("DB başvurusu reddedildi; ücret alınmadı.", "DB lead declined; no fee was charged.");
            sc.Refresh();
        }

        private static void SetSla(Menu080 sc, string id, bool enabled)
        {
            bool ok = ManagedServices.SetSla(sc.Sim.State, id, enabled);
            sc.ManagementMenu.SubscriberNote = ok
                ? sc.Tx("Müşterinin hizmet düzeyi güncellendi.", "Customer service level updated.")
                : sc.Tx("Sözleşme değişmedi. Müşteri uygunluğunu ve günü kontrol et.", "Contract unchanged. Check customer eligibility and day.");
            sc.Refresh();
        }

        public static void Draw(Menu080 sc, Transform parent)
        {
            if (sc == null || parent == null) return;
            var d = ManagedServices.Snapshot(sc.Sim.State);
            bool available = d.GetBool("available", false);
            bool canChangeMode = d.GetBool("can_change_mode", false);
            var leads = d.GetList("leads");
            var customersList = d.GetList("customers");

            var panel = new GameObject("ManagedPanel", typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(parent, false);
            MenuStyle071.Place(panel, 0, 0, 941, 576);

            SubscriberPanel.Line(sc, panel, "ManagedTitle", sc.Tx("Yönetilen Veritabanı & Yedekleme", "Managed Database & Backup"), 26, 10, 580, 48, 28, MenuStyle071.Ink);
            SubscriberPanel.Line(sc, panel, "ManagedCapacity", string.Format(sc.Tx("DB müşterisi: {0} / {1}", "DB clients: {0} / {1}"), d.GetInt("used", 0), d.GetInt("capacity", 0)), 615, 59, 297, 28, 17, SubscriberPanel.Sea);

            string modeTxt = sc.Tx("İşletme modeli", "Operating model") + (!available ? "  ·  " + sc.Tx("Kilitli", "Locked") : "");
            SubscriberPanel.Line(sc, panel, "ManagedModeTitle", modeTxt, 26, 59, 550, 28, 19, MenuStyle071.Ink);
            DrawMode(sc, panel, d, false, 26);
            DrawMode(sc, panel, d, true, 477);

            string hint = sc.Tx("Modeli gün başında seç. Tekliflerin etkisini kabulden önce karşılaştır.", "Choose the model at day start. Compare the impact before accepting.");
            if (!available) hint = sc.Own(sc.Tx("DB hattı için Randevu v1.5 veya yedekleme seviyesi 1 gerekir.", "Unlock DB with Booking v1.5 or backup level 1."));
            else if (!canChangeMode) hint = sc.Tx("Bugünün işletme modeli sabit. Bir sonraki gün başında değiştir.", "Today's operating model is fixed. Switch at the start of the next day.");
            SubscriberPanel.Line(sc, panel, "ManagedModeRule", hint, 28, 195, 882, 25, 16, MenuStyle071.Muted);

            bool customers = sc.ManagementMenu.ManagedCustomers;
            SubscriberPanel.Btn(sc, panel, "ManagedLeadsTab", $"{sc.Tx("DB başvuruları", "DB leads")}  ·  {leads.Count}", () => ShowTab(sc, false), 26, 229, 219, !customers);
            SubscriberPanel.Btn(sc, panel, "ManagedCustomersTab", $"{sc.Tx("Müşteriler ve SLA", "Customers & SLA")}  ·  {customersList.Count}", () => ShowTab(sc, true), 255, 229, 246, customers);
            SubscriberPanel.Line(sc, panel, "ManagedTabHint", sc.Tx("Günlük tutarlar · USD", "Daily amounts · USD"), 605, 235, 300, 28, 15, MenuStyle071.Muted);

            var list = SubscriberPanel.MakeList(panel, customers ? "ManagedAccounts" : "ManagedInbox", 26, 283, 888, 218);
            var rows = customers ? customersList : leads;
            for (int i = 0; i < rows.Count; i++)
            {
                if (!(rows[i] is Dictionary<string, object> r)) continue;
                if (customers) DrawCustomer(sc, list, r, i);
                else DrawLead(sc, list, r, i);
            }
            if (rows.Count == 0)
            {
                var empty = SubscriberPanel.MakeRow(list, "ManagedEmpty", 76);
                string label = customers ? sc.Tx("Aktif hizmet sözleşmesi yok.", "No active service contracts.") : sc.Tx("Bekleyen DB başvurusu yok.", "No pending database leads.");
                string detail = customers
                    ? sc.Own(sc.Tx("İşletme/Pro Randevu aboneleri ve DB müşterileri kurumsal SLA seçebilir.", "Business/Pro Booking and DB customers are eligible for corporate SLA."))
                    : sc.Tx("Hizmet açıldığında, ikinci ekip gününden itibaren başvuruları burada görürsün.", "After unlocking DB, check here for leads from the second team day.");
                SubscriberPanel.Line(sc, empty, "ManagedEmptyTitle", label, 15, 7, 835, 26, 18, MenuStyle071.Ink);
                SubscriberPanel.Line(sc, empty, "ManagedEmptyDetail", detail, 15, 39, 835, 26, 15, MenuStyle071.Muted);
            }

            SubscriberPanel.Line(sc, panel, "ManagedBreachRule",
                sc.Tx("SLA ihlali: kuyruk ≥6, yedeksiz arıza veya müdahalesiz gece kesintisi.",
                      "SLA breach: backlog ≥6, failure with no backup, or an unattended overnight outage."),
                28, 509, 881, 26, 16, MenuStyle071.Gold);
            string note = sc.ManagementMenu.SubscriberNote;
            if (string.IsNullOrEmpty(note))
                note = sc.Tx("İhlalde günlük ücretin %40’ı iade edilir; memnuniyet −12, güven −3.", "A breach credits 40% of the daily fee: satisfaction −12, trust −3.");
            SubscriberPanel.Line(sc, panel, "ManagedFeedback", note, 28, 541, 881, 25, 16, SubscriberPanel.Sea);
        }

        private static void DrawMode(Menu080 sc, Transform p, Dictionary<string, object> d, bool licenseMode, float x)
        {
            string key = licenseMode ? "licensed" : "team";
            bool current = d.GetString("mode", "team") == key;
            bool available = d.GetBool("available", false);
            bool canChange = d.GetBool("can_change_mode", false);

            var card = MenuStyle071.Surface(p, x, 91, 437, 99, SubscriberPanel.Card);
            string title = licenseMode ? sc.Tx("Lisanslı altyapı", "Licensed infrastructure") : sc.Tx("Kendi ekibin", "Your own team");
            var cb = SubscriberPanel.Btn(sc, card, licenseMode ? "ManagedModeLicense" : "ManagedModeTeam", (current ? "√ " : "") + title, () => ChooseMode(sc, key), 10, 8, 415, current);
            cb.interactable = (current || canChange) && available;
            string cost = licenseMode
                ? sc.Tx("$35 / müşteri · +1 destek · hızlı kurtarma", "$35 / client · +1 support · faster recovery")
                : sc.Tx("$0 lisans · +2 destek · sistem uzmanı avantajı", "$0 license · +2 support · systems specialist helps");
            SubscriberPanel.Line(sc, card, "ManagedModeEffect" + key, cost, 13, 57, 408, 30, 16, MenuStyle071.Muted);
        }

        private static string Quote(Menu080 sc, Dictionary<string, object> r, bool slaQuote)
        {
            int gross = r.GetInt(slaQuote ? "premium_gross" : "gross", 0);
            int credit = slaQuote ? r.GetInt("credit", 0) : 0;
            return string.Format(
                sc.Tx("Brüt ${0}   ·   Lisans ${1}   ·   Destek +{2}   ·   SLA telafisi ${3}",
                      "Gross ${0}   ·   License ${1}   ·   Support +{2}   ·   SLA credit ${3}"),
                gross, r.GetInt("license", 0), r.GetInt("pressure", 0), credit);
        }

        private static void DrawLead(Menu080 sc, Transform list, Dictionary<string, object> r, int i)
        {
            var row = SubscriberPanel.MakeRow(list, $"ManagedLead{i}", 100);
            bool sla = r.GetBool("sla", false);
            SubscriberPanel.Line(sc, row, $"ManagedLeadName{i}", r.GetString("name", ""), 13, 5, 530, 31, 20, MenuStyle071.Ink);
            SubscriberPanel.Line(sc, row, $"ManagedLeadQuote{i}", Quote(sc, r, sla), 13, 40, 540, 26, 16, SubscriberPanel.Sea);
            string terms = sla
                ? sc.Tx("SLA %99,9 · %25 prim · 1 DB kapasitesi · ilk tahsilat yarın", "99.9% SLA · 25% premium · 1 DB slot · first payment tomorrow")
                : sc.Tx("Standart · 1 DB kapasitesi · ilk tahsilat yarın", "Standard · uses 1 DB slot · first payment tomorrow");
            SubscriberPanel.Line(sc, row, $"ManagedLeadTerm{i}", terms, 13, 70, 540, 23, 14, MenuStyle071.Muted);

            string capId = r.GetString("id", "");
            var accept = SubscriberPanel.Btn(sc, row, $"ManagedAccept{i}", sc.Tx("Kabul et", "Accept"), () => LeadAction(sc, capId, true), 559, 26, 143, true);
            accept.interactable = r.GetBool("can_accept", false);
            SubscriberPanel.Btn(sc, row, $"ManagedDecline{i}", sc.Tx("Reddet", "Decline"), () => LeadAction(sc, capId, false), 712, 26, 133);
        }

        private static void DrawCustomer(Menu080 sc, Transform list, Dictionary<string, object> r, int i)
        {
            var row = SubscriberPanel.MakeRow(list, $"ManagedCustomer{i}", 108);
            string id = r.GetString("id", "");
            string kind = r.GetString("kind", "") == "db" ? "DB" : sc.Own(sc.Tx("Randevu", "Booking"));
            SubscriberPanel.Line(sc, row, $"ManagedName_{id}", $"{r.GetString("name", "")}  ·  {kind}", 13, 4, 493, 30, 19, MenuStyle071.Ink);

            bool sla = r.GetBool("sla", false);
            bool risk = r.GetBool("risk", false);
            string status = sla ? (sc.Tx("SLA %99,9", "99.9% SLA") + (risk ? " · " + sc.Tx("İhlal riski", "Breach risk") : "")) : sc.Tx("Standart", "Standard");
            SubscriberPanel.Line(sc, row, $"ManagedStatus_{id}", status, 514, 5, 332, 27, 18, (sla && risk) ? SubscriberPanel.Danger : SubscriberPanel.Sea);
            SubscriberPanel.Line(sc, row, $"ManagedQuote_{id}", Quote(sc, r, true), 13, 39, 628, 27, 16, MenuStyle071.Ink);
            SubscriberPanel.Line(sc, row, $"ManagedCurrent_{id}", string.Format(sc.Tx("Geçerli brüt: ${0}/gün · Teklif %25 prim içerir.", "Current gross: ${0}/day · Quote includes the 25% premium."), r.GetInt("gross", 0)), 13, 73, 628, 23, 14, MenuStyle071.Muted);

            string capId = id;
            bool nextSla = !sla;
            var btn = SubscriberPanel.Btn(sc, row, $"ManagedSLA_{id}", sla ? sc.Tx("Standarta dön", "Set standard") : sc.Tx("SLA’yı etkinleştir", "Enable SLA"), () => SetSla(sc, capId, nextSla), 664, 41, 181, nextSla);
            btn.interactable = r.GetBool("can_change_sla", false);
        }
    }
}
