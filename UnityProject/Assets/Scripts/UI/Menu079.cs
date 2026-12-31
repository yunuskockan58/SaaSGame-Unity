using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Adapters;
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
        public bool ConsultCrewOpen = false;

        public override void OnReady()
        {
            base.OnReady();
        }

        public override void Nav(string s)
        {
            ConsultCrewOpen = false;
            base.Nav(s);
        }

        public override void OnInput()
        {
            if (Stage == "open_company" && ConsultCrewOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                ConsultCrewOpen = false;
                Refresh();
                InputHandled = true;
                return;
            }
            base.OnInput();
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

        public override void Confirmation()
        {
            if (ConfirmAction == "cancel_project")
            {
                var proj = Sim.Continued.GetDict("project");
                var charge = Mathf.CeilToInt(proj.GetInt("fee", 0) / 5f);
                var shield = UiHelpers.CreatePanel("ConfirmShield", Paper, new Color(0.03f, 0.07f, 0.08f, 0.93f));
                MenuStyle071.Place(shield, 0, 0, 1280, 720);
                var card = MenuStyle071.Surface(Paper, 357, 208, 566, 278);
                Put(Tx("İşi iptal et", "Cancel project"), 30, 27, 514, 49, 29, MenuStyle071.Ink, card);
                var msg = string.Format(Tx("İptal bedeli %20 (${0}). Kasadan ${1} düşülecek.", "Cancellation fee 20% (${0}). You will pay ${1}."), charge, Mathf.Min(charge, Sim.Cash));
                if (Sim.Cash < charge)
                    msg += Tx("\nYetersiz nakit nedeniyle güven 5 azalacak.", "\nInsufficient cash will cost 5 trust.");
                var wl = Put(msg, 30, 90, 506, 62, 17, MenuStyle071.Muted, card);
                wl.textWrappingMode = TextWrappingModes.Normal;
                Btn("Cancel", Tx("Vazgeç", "Keep project"), () => ConfirmAsk(""), 30, 185, 232, 46, true, card);
                Btn("Confirm", Tx("İptali onayla", "Confirm cancellation"), ConfirmYes, 273, 185, 255, 46, false, card);
                return;
            }
            base.Confirmation();
        }

        public override void ConfirmYes()
        {
            if (ConfirmAction == "cancel_project")
            {
                ConfirmAction = "";
                Ca("cancel");
                return;
            }
            base.ConfirmYes();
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
                    Cb(cid + "Support", $"{CustomerCaption(cid)} · {label}{(c.GetBool("covered", false) ? " √" : "")}", "support|" + cid, 17, y, 379, p);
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
            if (Sim.Roster.Count > 0)
                Btn("ConsultCrew", Tx("Personel görevleri", "Staff assignments"), ConsultCrew, 542, 550, 270, 39, false, p);
            Put(ContinuationNote, 17, 547, 510, 32, 18, MenuStyle071.Gold, p);
            Btn("ContinueSave", Tx("Kaydet", "Save"), SaveGame, 17, 604, 372, 43, false, p);
            Btn("BackCompany", Tx("Şirket masası", "Company desk"), () => Section(0), 405, 604, 407, 43, false, p);
            if (ConsultCrewOpen) DrawConsultCrewModal();
        }

        public void ConsultCrew()
        {
            ConsultCrewOpen = true;
            Refresh();
        }

        public void DrawConsultCrewModal()
        {
            var shield = UiHelpers.CreatePanel("ConsultCrewShield", Paper, new Color(0.03f, 0.07f, 0.08f, 0.88f));
            MenuStyle071.Place(shield, 0, 0, 1280, 720);

            var dialog = MenuStyle071.Surface(Paper, 360, 165, 560, 390, new Color(0.07f, 0.16f, 0.20f, 0.98f));
            dialog.name = "ConsultCrewDialog";
            Put(Tx("Personel görevleri", "Staff assignments"), 20, 14, 460, 34, 22, MenuStyle071.Ink, dialog);

            var sr = UiHelpers.CreateScrollRect(dialog, "ConsultCrewScroll", 8f, new RectOffset(4, 4, 4, 4));
            MenuStyle071.Place(sr.GetComponent<RectTransform>(), 20, 56, 520, 268);
            var vlg = sr.content.GetComponent<VerticalLayoutGroup>();
            vlg.childControlHeight = true;

            var items = Sim.Studio.GetDict("items");
            var duties = Sim.Continued.GetDict("duties");
            var choices = new[] { "support", "project", "standby" };
            var choiceLabels = new[] { Tx("Destek", "Support"), Tx("Proje", "Project"), Tx("Bekle", "Standby") };

            foreach (var p in Sim.Employees())
            {
                if (p == null || p.Count == 0) continue;
                var empId = p.GetString("id", "");
                var empRole = p.GetString("role", "");
                var hasStation = false;
                foreach (var raw in items.Values)
                {
                    if (raw is Dictionary<string, object> item && item.GetString("worker", "") == empId)
                    {
                        hasStation = true;
                        break;
                    }
                }

                var row = new GameObject($"CrewRow_{empId}", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                row.transform.SetParent(sr.content, false);
                var hlg = row.GetComponent<HorizontalLayoutGroup>();
                hlg.spacing = 10f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
                var rowLe = row.AddComponent<LayoutElement>();
                rowLe.minHeight = 40f;
                rowLe.preferredHeight = 40f;

                var text = $"{p.GetString("name", "")} · ${p.GetInt("wage", 0)}{(hasStation ? "" : Tx(" · masa yok", " · no desk"))}";
                var label = UiHelpers.CreateLabel("CrewInfo", row.transform, text, 15);
                label.color = MenuStyle071.Ink;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                var lblLe = label.gameObject.AddComponent<LayoutElement>();
                lblLe.flexibleWidth = 1f;
                lblLe.minHeight = 36f;

                if (empRole == "sales")
                {
                    var salesDd = UiHelpers.CreateDropdown(
                        row.transform,
                        $"Duty_{empId}",
                        new[] { Tx("Satış · teknik görev almaz", "Sales · no technical duties") },
                        MenuStyle071.GlassSoft,
                        MenuStyle071.Border,
                        MenuStyle071.Ink,
                        13);
                    salesDd.interactable = false;
                    var ddLe = salesDd.gameObject.AddComponent<LayoutElement>();
                    ddLe.minWidth = 220f;
                    ddLe.preferredWidth = 220f;
                    ddLe.minHeight = 36f;
                    continue;
                }

                var pick = UiHelpers.CreateDropdown(
                    row.transform,
                    $"Duty_{empId}",
                    choiceLabels,
                    MenuStyle071.GlassSoft,
                    MenuStyle071.Border,
                    MenuStyle071.Ink,
                    14);
                var pickLe = pick.gameObject.AddComponent<LayoutElement>();
                pickLe.minWidth = 220f;
                pickLe.preferredWidth = 220f;
                pickLe.minHeight = 36f;

                var currentDuty = duties.GetString(empId, empRole == "dev" ? "project" : "support");
                var selectedIdx = System.Array.IndexOf(choices, currentDuty);
                if (selectedIdx < 0) selectedIdx = 0;
                pick.SetValueWithoutNotify(selectedIdx);
                pick.RefreshShownValue();
                pick.onValueChanged.AddListener(i =>
                {
                    if (i >= 0 && i < choices.Length)
                        Sim.CompanyAction($"duty|{empId}|{choices[i]}");
                });
            }

            Btn("ConsultCrewClose", Tx("Tamam", "OK"), () =>
            {
                ConsultCrewOpen = false;
                Refresh();
            }, 390, 336, 150, 40, true, dialog);
        }
    }
}
