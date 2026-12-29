using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Sim;

namespace SaaSGame.UI
{
    /// <summary>
    /// Infrastructure and recovery layer (0.7.6): block/archive pools, standby hosts,
    /// planned moves, and data-loss drills.
    /// </summary>
    public class Menu076 : Menu075
    {
        public string ActiveCustomer = "";
        public string TechFeedback = "";

        public override void OnReady()
        {
            base.OnReady();
        }

        public override bool HostExampleAllowed(string path)
        {
            return !string.IsNullOrEmpty(path)
                && (path.Contains("/kurtarmaornekprofili/") || path.Contains("/inceleme/surum-076/"));
        }

        public override void TeamPage()
        {
            base.TeamPage();
            if (Sim.Team.GetDict("lab").GetString("mode", "") == "ready")
                Btn("RecoveryTeam", Tx("Altyapı ve kurtarma", "Infrastructure & recovery"), OpenRecovery, 840, 82, 340, 44, true);
        }

        public override void LabPage()
        {
            base.LabPage();
            if (Sim.Team.GetDict("lab").GetString("mode", "") == "ready")
                Btn("Recovery", Tx("Altyapı ve kurtarma", "Infrastructure & recovery"), OpenRecovery, 840, 27, 365, 44, true);
        }

        public void OpenRecovery()
        {
            if (!Sim.Team.ContainsKey("recovery") && !Sim.TeamAction("ops_open")) return;
            var data = Sim.Team.GetDict("recovery").GetDict("data");
            if (!data.ContainsKey(ActiveCustomer))
                ActiveCustomer = data.Count > 0 ? data.Keys.First() : "";
            Nav("recovery");
            PositionOps();
        }

        public void ChooseCustomer(string id)
        {
            ActiveCustomer = id;
            TechFeedback = "";
            Refresh();
        }

        public override void Ta(string a)
        {
            if (Stage == "recovery")
            {
                var why = TeamShift.Reason(Sim.Team, Sim.Hosts, a, Sim.Cash);
                if (why == "") Sim.TeamAction(a);
                TechFeedback = Word(why);
                Refresh();
            }
            else base.Ta(a);
        }

        public override string Word(string k)
        {
            switch (k)
            {
                case "ops_active": return Tx("Altyapı aktif: önce bu paketi tamamla", "Infrastructure active; finish this stage first");
                case "target": return Tx("Hedef farklı ve uygun olmalı", "Select a different compatible host");
                case "no_backup": return Tx("Arşiv kopyası yok", "No archive copy");
                case "no_loss": return Tx("Geri yüklenecek arıza yok", "No data recovery required");
                case "data_missing": return Tx("Sağlıklı kaynak veri gerekli", "Needs healthy source records");
                case "block_full": return Tx("Blok havuzu dolu", "Block pool full");
                case "archive_full": return Tx("Arşiv kapasitesi yetersiz", "Archive pool full");
                case "already": return Tx("Zaten kurulu", "Already installed");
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
                    if (label.text != null && label.text.EndsWith("0.7.5"))
                        label.text = label.text.Substring(0, label.text.Length - 5) + "0.7.6";
                }
            }
            if (Stage == "recovery" && Sim.Team.ContainsKey("recovery")) RecoveryPage();
        }

        public virtual void RecoveryPage()
        {
            var t = Sim.Team;
            var s = t.GetDict("recovery");
            var data = s.GetDict("data");
            if (data.Count == 0)
            {
                Put(Tx("İşletilen müşteri yok", "No active customer workloads"), 25, 45, 570, 56, 24, MenuStyle071.Ink);
                return;
            }
            if (!data.ContainsKey(ActiveCustomer)) ActiveCustomer = data.Keys.First();
            var e = data.GetDict(ActiveCustomer);
            var current = Sim.Hosts.GetDict("assign").GetString(ActiveCustomer, "annex");
            var target = current == "rack" ? "annex" : "rack";
            var p = MenuStyle071.Surface(Paper, 13, 16, 729, 678, new Color(0.06f, 0.15f, 0.19f, 0.96f));
            Put(Tx("OPERASYON  /  DAYANIKLILIK", "OPERATIONS  /  RESILIENCE"), 17, 7, 690, 30, 15, MenuStyle071.Gold, p);
            Put($"{Tx("Altyapı ve kurtarma", "Infrastructure & recovery")}   ${Sim.Cash}", 17, 38, 698, 43, 29, MenuStyle071.Ink, p);

            var j = 0;
            foreach (var id in data.Keys)
            {
                var cid = id;
                Btn(cid + "Recovery", cid, () => ChooseCustomer(cid), 17 + j * 345, 88, 334, 41, cid == ActiveCustomer, p);
                j++;
            }
            var standby = e.GetString("standby", "");
            Put($"{Tx("Etkin", "Live")}: {current.ToUpper()}   ·   {Tx("Hazır", "Standby")}: {(standby != "" ? standby.ToUpper() : "—")}   ·   {Tx("Kesinti saati", "Offline hours")}: {e.GetInt("downtime", 0)}", 17, 137, 690, 29, 18, MenuStyle071.Ink, p);
            var archive = e.GetInt("archive", -1);
            Put($"{Tx("Kayıt", "Records")} {e.GetInt("records", 0)}  ·  {Tx("Arşiv", "Archive")} {(archive >= 0 ? archive.ToString() : "—")}  ·  {Tx("Kayıp", "Lost")} {e.GetInt("lost", 0)}  ·  {Tx("Kurtarılamayan", "Unrecoverable")} {e.GetInt("irrecoverable", 0)}", 17, 169, 690, 30, 17, MenuStyle071.Muted, p);
            var lab = t.GetDict("lab");
            Put($"{Tx("Blok", "Block")}  {RecoveryOps.Pool(s, lab, "block")} / {RecoveryOps.C().GetInt("block_gb", 0)} GB    ·    {Tx("Arşiv", "Archive")}  {RecoveryOps.Pool(s, lab, "archive")} / {RecoveryOps.C().GetInt("archive_gb", 0)} GB", 17, 199, 690, 29, 17, MenuStyle071.Muted, p);

            var actions = new[]
            {
                ("block", Tx("Hızlı blok", "Fast block")),
                ("backup", Tx("Arşivle", "Archive copy")),
                ("restore", Tx("Geri yükle", "Restore data")),
                ("loss", Tx("Veri kaybı provası", "Data-loss drill")),
                ("standby", Tx("Hazır host: ", "Standby: ") + target.ToUpper()),
                ("move", Tx("Planlı aktar: ", "Plan move: ") + target.ToUpper()),
                ("wide", Tx("Ağı büyüt", "Upgrade link")),
                ("db", Tx("Yönetilen DB", "Managed DB")),
            };
            for (var i = 0; i < actions.Length; i++)
            {
                var k = actions[i].Item1;
                var actor = WorkerFor(RecoveryOps.Role(k));
                var a = $"ops|{actor}|{ActiveCustomer}|{k}{(k == "standby" || k == "move" ? "|" + target : "")}";
                var pr = RecoveryOps.Price(s, k);
                ActionButton(k, actions[i].Item2 + (pr > 0 ? $" · ${pr}" : ""), a, 17 + (i % 2) * 345, 238 + (i / 2) * 45, 334, p);
            }
            Put($"{Tx("Ağ sıkışması", "Link delays")} {e.GetInt("lag", 0)}  ·  {Tx("Destek yükü", "Support load")} {e.GetInt("support", 0)}  ·  {Tx("Saatlik gider", "Hourly costs")} ${RecoveryOps.Recurring(s)}", 17, 434, 688, 30, 17, MenuStyle071.Muted, p);

            var planned = Tx("Bu saate iş atanmadı.", "Nothing scheduled this hour.");
            if (t.ContainsKey("ops_plan"))
            {
                var bits = t.GetString("ops_plan", "").Split('|');
                if (bits.Length >= 4)
                {
                    var labelMatch = actions.FirstOrDefault(x => x.Item1 == bits[3]).Item2 ?? bits[3];
                    planned = $"{labelMatch}  ·  {bits[1]}";
                    Btn("ClearOps", Tx("İptal", "Clear"), () => Ta("clear|" + bits[1]), 551, 474, 143, 38, false, p);
                }
            }
            else
            {
                Btn("HireNet", Tx("Ağ uzmanı · $360", "Network hire · $360"), () => Ta("hire|network"), 17, 474, 211, 38, false, p);
                Btn("HireDev", Tx("Yazılımcı · $260", "Developer hire · $260"), () => Ta("hire|developer"), 239, 474, 218, 38, false, p);
            }
            Put(planned, 17, 515, 686, 26, 16, MenuStyle071.Ink, p);
            Put(TechFeedback, 17, 546, 686, 31, 18, MenuStyle071.Gold, p);
            ActionButton("RunOps", Tx("1 saat işlet", "Run one hour"), "tick", 17, 596, 214, p, true);
            Btn("SaveOps", Tx("Kaydet", "Save"), SaveGame, 245, 596, 211, 43, false, p);
            Btn("ToRoster", Tx("Ekibe dön", "Back to roster"), OpenTeamPage, 471, 596, 224, 43, false, p);
        }

        public string WorkerFor(string role)
        {
            var staff = Sim.Team.GetDict("staff");
            if (role == "system") return staff.ContainsKey("systems") ? "systems" : "owner";
            foreach (var id in staff.Keys)
            {
                if (TeamShift.Profile(Sim.Team, id).GetString("role", "") == role) return id;
            }
            return "";
        }
    }
}
