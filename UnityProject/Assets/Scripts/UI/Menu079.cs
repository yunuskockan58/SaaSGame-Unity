using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Sim;

namespace SaaSGame.UI
{
    /// <summary>
    /// Open company continuation layer (0.7.9): consulting projects, small jobs,
    /// incumbent support, annex/handoff setup, and staff duty assignments.
    /// </summary>
    public class Menu079 : Menu078
    {
        public string ContinuationNote = "";

        public override void OnReady()
        {
            base.OnReady();
        }

        public override bool HostExampleAllowed(string path)
        {
            return !string.IsNullOrEmpty(path)
                && (path.Contains("/serbestornekprofili/") || path.Contains("/inceleme/surum-079/"));
        }

        public override void CompanyPage()
        {
            base.CompanyPage();
            if (OpenCompany.Eligible(Sim.Phase, Sim.Goal))
                Btn("FreeCompany", Tx("Şirketi sürdür", "Continue company"), OpenContinuation, 967, 104, 240, 48, true);
        }

        public override void Hud()
        {
            base.Hud();
            if (OpenCompany.Eligible(Sim.Phase, Sim.Goal))
                Btn("FreeCompanyHUD", Tx("Şirketi sürdür", "Continue company"), OpenContinuation, 966, 131, 286, 38);
        }

        public void OpenContinuation()
        {
            if (!Sim.OpenCompanyContinuation()) return;
            Nav("open_company");
        }

        public void Ca(string a)
        {
            var why = Sim.CompanyReason(a);
            if (why == "") Sim.CompanyAction(a);
            ContinuationNote = Word(why);
            Refresh();
        }

        public override string Word(string k)
        {
            switch (k)
            {
                case "prospect_needed": return Tx("Yeni aday iki teslimattan sonra açılır", "A fresh prospect unlocks after two deliveries");
                case "proof": return Tx("Önce bir ücretli danışmanlık teslimatı", "Complete one paid consulting delivery first");
                case "boundary": return Tx("Dönem başında veya boş saat gerekir", "Requires a period boundary or an available hour");
                case "room_needed": return Tx("Teknik oda gerekli", "Server room required");
                case "customer_needed": return Tx("Aktif ana müşteri gerekli; kaybedilmiş müşteri geri gelmez", "Requires an active incumbent; lost customers are not restored");
                case "arrears": return Tx("Borç var; küçük iş ile toparlanabilirsin", "Arrears: recover with a small job");
                case "project_needed": return Tx("Çalışılacak açık proje yok", "No outstanding project work");
                case "idle": return Tx("Önce dört çalışma saatini tamamla", "Advance all four hours before closing");
                case "support_closed": return Tx("Bu destek artık burada verilmiyor", "This account is not available for support here");
                case "management_open": return Tx("Önce yönetici vardiyasını tamamla", "Finish the management shift first");
                default: return base.Word(k);
            }
        }

        public override void Render()
        {
            base.Render();
            if (Paper != null)
            {
                foreach (var label in Paper.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (label.text != null && label.text.EndsWith("0.7.8"))
                        label.text = label.text.Substring(0, label.text.Length - 5) + "0.7.9";
                }
            }
            if (Stage == "open_company" && Sim.Continued.Count > 0) ContinuedPage();
        }

        public Button Cb(string id, string t, string a, int x, int y, int w, Transform p, bool hot = false)
        {
            return Btn(id, t, () => Ca(a), x, y, w, 43, hot, p);
        }

        public string CustomerCaption(string id)
        {
            if (id == "booking_clinic_01") return Tx("Klinik Randevu", "Clinic Bookings");
            if (id == "booking_rota_01") return Tx("Rota Randevu", "Rota Bookings");
            if (id == OpenCompany.Prospect) return Tx("Yeni Hizmet Müşterisi", "New service customer");
            return Tx("Mevcut müşteri", "Existing customer");
        }

        public void SetupButton(string id, string title, string a, int x, Transform p)
        {
            var why = Sim.CompanyReason(a);
            string display = title;
            if (why == "owned") display = a == "annex" ? Tx("Oda kurulu", "Room installed") : Tx("Hizmet devredildi", "Service transferred");
            else if (why == "proof") display = Tx("Önce bir iş teslim et", "Deliver a project first");
            else if (why == "room_needed") display = Tx("Önce odayı kur", "Install room first");
            else if (why == "boundary") display = Tx("Dönem başını bekle", "Wait for new period");
            else if (why == "cash") display = Tx("Nakit yetersiz", "Insufficient cash");
            else if (why == "customer_needed") display = Tx("Aktif müşteri gerekli", "Active client required");
            var b = Btn(id, display, () => Ca(a), x, 452, 252, 43, false, p);
            b.interactable = why == "";
        }

        public void RequestProjectCancel()
        {
            if (Sim.CompanyReason("cancel") != "") return;
            ConfirmAsk("cancel_project");
        }

        public void ContinuedPage()
        {
            var s = Sim.Continued;
            var cfg = OpenCompany.Cfg;
            var p = MenuStyle071.Surface(Paper, 21, 16, 829, 680, new Color(0.07f, 0.16f, 0.20f, 0.96f));
            Put(Tx("ŞİRKET / SERBEST DÖNEM", "COMPANY / OPEN OPERATIONS"), 17, 8, 790, 28, 15, MenuStyle071.Gold, p);
            Put($"{Tx("Açık şirket", "Open company")}   ${Sim.Cash}", 17, 37, 792, 45, 30, MenuStyle071.Ink, p);
            Put($"{Tx("Dönem", "Period")} {s.GetInt("period", 0) + 1}   ·   {Tx("İş saati", "Work hours")} {s.GetInt("elapsed", 0)}/{cfg.GetInt("hours", 4)}   ·   {Tx("Borç", "Arrears")} ${s.GetInt("debt", 0)}", 17, 87, 790, 30, 18, MenuStyle071.Ink, p);

            var o = OpenCompany.Offer(s);
            var oid = o.GetString("id", "web");
            var offerName = oid == "workflow" ? Tx("İş akışı", "Workflow app") : oid == "small" ? Tx("Küçük bakım işi", "Small maintenance job") : Tx("Web uygulaması", "Web app");
            Put($"{Tx("Teklif", "Offer")}: {offerName}  ·  {string.Format(Tx("{0} saat", "{0} hours"), o.GetInt("hours", 0))}  ·  ${o.GetInt("cost", 0)} → ${o.GetInt("fee", 0)}{Tx("   ·   İptal bedeli %20", "   ·   20% cancellation fee")}", 17, 121, 792, 30, 18, MenuStyle071.Muted, p);

            Cb("AcceptProject", Tx("Teklifi kabul et", "Accept project"), "accept", 17, 154, 250, p, true);
            Cb("AcceptSmall", Tx("Küçük iş · $0 ön ödeme", "Small job · no upfront cost"), "accept_small", 279, 154, 251, p);
            Cb("WorkHour", Tx("Kurucu: 1 saat geliştir", "Founder: work one hour"), "work", 542, 154, 270, p);

            var proj = s.GetDict("project");
            if (proj.Count > 0)
            {
                var pid = proj.GetString("id", "web");
                var pname = pid == "workflow" ? Tx("İş akışı", "Workflow app") : pid == "small" ? Tx("Küçük bakım işi", "Small maintenance job") : Tx("Web uygulaması", "Web app");
                Put($"{pname} · {string.Format(Tx("Kalan: {0} saat", "Remaining: {0} hours"), proj.GetInt("left", 0))}", 17, 202, 510, 31, 19, MenuStyle071.Gold, p);
                var cancelFee = Mathf.CeilToInt(proj.GetInt("fee", 0) / 5f);
                Btn("CancelProject", $"{Tx("İşi iptal et", "Cancel project")}  −${cancelFee}", RequestProjectCancel, 542, 201, 270, 34, false, p);
            }

            var transferred = s.GetBool("transferred", false);
            var clients = s.GetDict("clients");
            if (!transferred)
            {
                var y = 240;
                foreach (var kv in clients)
                {
                    var cid = kv.Key;
                    var c = kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>();
                    var label = c.GetBool("active", false) ? Tx("Aktif", "Active") : Tx("Ayrıldı", "Churned");
                    Cb(cid + "Support", $"{CustomerCaption(cid)} · {label}{(c.GetBool("covered", false) ? " ✓" : "")}", "support|" + cid, 17, y, 379, p);
                    y += 46;
                }
            }
            else
            {
                var handoff = Put(Tx("Müşteri hizmeti teknik işletimde.\nAbonelik ikinci kez faturalandırılmaz.", "Customer service moved to operations.\nSubscriptions are not billed twice."), 17, 237, 380, 78, 18, MenuStyle071.Muted, p);
                handoff.name = "ContinuationHandoffNote";
                handoff.textWrappingMode = TextWrappingModes.Normal;
            }
            Cb("IdleHour", Tx("1 saat bekle", "Advance one hour"), "idle", 421, 241, 391, p);
            Cb("ClosePeriod", Tx("Dönem hesabını kapat", "Settle the period"), "close", 421, 289, 391, p);

            var last = s.GetDict("last");
            if (last.Count > 0)
                Put($"{Tx("İş teslimatı", "Project")} ${last.GetInt("project", 0)}   ·   {Tx("Hizmet", "Service")} ${last.GetInt("service", 0)}   ·   {Tx("Ödenen gider", "Paid costs")} ${last.GetInt("outflow", 0)}", 17, 378, 792, 33, 19, MenuStyle071.Gold, p);
            Put($"{Tx("Teknik oda", "Server room")}: {(s.GetBool("annex", false) ? Tx("kurulu", "installed") : Tx("yok", "not installed"))}  ·  {Tx("Toplam proje geliri", "Project receipts")} ${s.GetInt("received", 0)}", 17, 415, 790, 34, 18, MenuStyle071.Ink, p);
            SetupButton("BuyAnnex", string.Format(Tx("Odayı kur · ${0}", "Install room · ${0}"), cfg.GetInt("annex", 0)), "annex", 17, p);
            SetupButton("Handoff", string.Format(Tx("Hizmeti devret · ${0}", "Transfer service · ${0}"), cfg.GetInt("handoff", 0)), "handoff", 282, p);

            var canStart = CanManage();
            var opsBtn = Btn("ContinuationOps", canStart ? Tx("Yönetici vardiyası", "Management shift") : Tx("Önce hizmeti devret", "Transfer service first"), OpenManagement, 546, 452, 266, 43, false, p);
            opsBtn.interactable = canStart;

            if (Sim.Team.ContainsKey("market")) Btn("ContinuationMarket", Tx("Pazar", "Market"), OpenMarket, 17, 503, 252, 43, true, p);
            if (Sim.Team.ContainsKey("recovery")) Btn("ContinuationRecovery", Tx("Altyapı", "Infrastructure"), OpenRecovery, 282, 503, 252, 43, false, p);
            if (Sim.Team.ContainsKey("expo")) Btn("ContinuationExpo", Tx("Fuar", "Expo"), OpenExpo, 546, 503, 266, 43, false, p);
            if (!transferred && !clients.ContainsKey(OpenCompany.Prospect) && !clients.GetDict(s.GetString("incumbent", "")).GetBool("active", false))
                Cb("NewProspect", string.Format(Tx("Yeni müşteri · ${0}", "New customer · ${0}"), cfg.GetInt("prospect_cost", 0)), "onboard", 17, 503, 251, p);
            Put(ContinuationNote, 17, 547, 510, 32, 18, MenuStyle071.Gold, p);
            Btn("ContinueSave", Tx("Kaydet", "Save"), SaveGame, 17, 604, 372, 43, false, p);
            Btn("BackCompany", Tx("Şirket masası", "Company desk"), () => Section(0), 405, 604, 407, 43, false, p);
        }
    }
}
