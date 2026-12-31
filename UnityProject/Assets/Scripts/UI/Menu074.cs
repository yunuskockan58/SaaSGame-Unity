using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;

namespace SaaSGame.UI
{
    /// <summary>
    /// Team roster layer (0.7.4): shift staffing, task assignment, hire/clear, and pagination.
    /// </summary>
    public class Menu074 : Menu073
    {
        public string TeamNote = "";
        public int CrewPage = 0;

        public void NextCrewPage()
        {
            CrewPage += 1;
            Refresh();
        }

        public Dictionary<string, object> PreviewTeam()
        {
            return Sim.Roster.Count == 0
                ? Sim.Team
                : TeamShift.Projected(Sim.Team, Sim.Employees(), Sim.Studio);
        }

        public override void OnReady()
        {
            base.OnReady();
        }

        public override bool HostExampleAllowed(string path)
        {
            return !string.IsNullOrEmpty(path)
                && (path.Contains("/ekipornekprofili/") || path.Contains("/inceleme/surum-074/"));
        }

        public override void RoomPage()
        {
            base.RoomPage();
            var hasRack = Sim.Hosts.GetBool("rack", false);
            var b = Btn("TeamShift",
                hasRack ? Tx("Ekip vardiyası", "Team roster") : Tx("Ekip için ikinci sunucuyu kur", "Install the second host to open the roster"),
                OpenTeamPage, 730, 27, 519, 48, true);
            b.interactable = hasRack;
        }

        public void OpenTeamPage()
        {
            if (!Sim.OpenTeam()) return;
            Nav("team_shift");
            PositionOps();
        }

        public override void Ha(string a)
        {
            if (Sim.Team.Count == 0) { base.Ha(a); return; }
            if (a == "hour" || a == "repair") { OpenTeamPage(); return; }
            var why = TeamShift.Reason(Sim.Team, Sim.Hosts, "room|" + a, Sim.Cash);
            if (why == "") Sim.HostAction(a);
            TeamNote = Word(why);
            Refresh();
        }

        public override void OnInput()
        {
            if (Stage == "team_shift" && Input.GetKeyDown(KeyCode.Escape))
            {
                OpenRoom();
                InputHandled = true;
                return;
            }
            base.OnInput();
        }

        public virtual void Ta(string a)
        {
            var why = TeamShift.Reason(PreviewTeam(), Sim.Hosts, a, Sim.Cash);
            if (why == "") Sim.TeamAction(a);
            TeamNote = Word(why);
            Refresh();
        }

        public override string Word(string k)
        {
            switch (k)
            {
                case "expert": return Tx("Bu görev uzman ister", "Requires a specialist");
                case "busy": return Tx("Bu saat dolu; önce atamayı kaldır", "Hour booked; clear the assignment first");
                case "no_fault": return Tx("Rack zaten çalışıyor", "Rack is already online");
                case "offline": return Tx("Önce rack'ı onar", "Repair the rack first");
                case "workload": return Tx("Rack üzerinde uygulama gerekli", "A workload on the rack is required");
                case "done": return Tx("Zaten tamamlandı", "Already completed");
                case "limit": return Tx("Bu vardiya penceresi kapandı", "Roster window ended");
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
                    if (label.text != null && label.text.EndsWith("0.7.3"))
                        label.text = label.text.Substring(0, label.text.Length - 5) + "0.7.4";
                }
            }
            if (Stage == "team_shift" && Sim.Team.Count > 0) TeamPage();
        }

        public virtual void TeamPage()
        {
            var s = PreviewTeam();
            var p = MenuStyle071.Surface(Paper, 21, 18, 790, 676, new Color(0.06f, 0.15f, 0.19f, 0.96f));
            Put(Tx("OPERASYON  /  İŞ GÜCÜ", "OPERATIONS  /  WORKFORCE"), 18, 9, 630, 24, 15, MenuStyle071.Gold, p);
            Put($"{Tx("Ekip vardiyası", "Team roster")}   {Sim.Hosts.GetInt("hour", 0) % 24:D2}:00   ${Sim.Cash}", 18, 40, 748, 49, 30, MenuStyle071.Ink, p);
            Put(Tx("Mesai 08–18 · Görev başı ücretler ve gece nöbeti atamada görünür.", "08–18 working hours · Assignment shows labour and on-call costs."), 18, 96, 748, 28, 16, MenuStyle071.Muted, p);

            var jobs = new[]
            {
                ("monitor", Tx("Ağ izle", "Monitor")),
                ("deploy", Tx("Yayınla", "Deploy")),
                ("validate", Tx("VM doğrula", "Verify VM")),
                ("restore", Tx("Rack onar", "Repair rack")),
                ("document", Tx("Prosedür", "Runbook")),
            };
            var people = new Dictionary<string, string>
            {
                ["owner"] = Tx("Kurucu", "Founder"),
                ["systems"] = Tx("Sistemci", "Systems"),
                ["developer"] = Tx("Yazılımcı", "Developer"),
                ["network"] = Tx("Ağ uzmanı", "Network"),
                ["virtual"] = Tx("VM uzmanı", "Virtualization"),
            };
            var staff = s.GetDict("staff");
            foreach (var kv in staff)
            {
                if (kv.Value is Dictionary<string, object> row && row.ContainsKey("title"))
                    people[kv.Key] = row.GetString("title", kv.Key);
            }
            var ids = people.Keys.ToList();
            if (ids.Count > 5)
            {
                var pages = Mathf.CeilToInt(ids.Count / 5f);
                CrewPage %= pages;
                Btn("NextStaffPage", $"{CrewPage + 1}/{pages} ›", NextCrewPage, 655, 44, 107, 37, false, p);
            }
            var plan = s.GetDict("plan");
            var workersCfg = TeamShift.C.GetDict("workers");
            var y = 132;
            foreach (var id in ids.Skip(CrewPage * 5).Take(5))
            {
                if (!staff.ContainsKey(id))
                {
                    if (id != "owner")
                    {
                        var hireCost = workersCfg.GetDict(id).GetInt("hire", 0);
                        Btn("hire" + id, $"{Tx("İşe al: ", "Hire: ")}{people[id]}  ${hireCost}", () => Ta("hire|" + id), 18, y, 358, 38, false, p);
                        y += 49;
                    }
                    continue;
                }
                var sr = staff.GetDict(id);
                var fee = TeamShift.Rate(s, Sim.Hosts, id);
                Put($"{people[id]}  XP {sr.GetInt("xp", 0)}  ${fee}", 18, y, 169, 36, 16, MenuStyle071.Ink, p);
                for (var j = 0; j < jobs.Length; j++)
                {
                    var jobKey = jobs[j].Item1;
                    var a = $"assign|{id}|{jobKey}";
                    Btn(id + jobKey, $"{jobs[j].Item2} {TeamShift.Contribution(s, id, jobKey)}", () => Ta(a),
                        190 + j * 99, y, 94, 37, plan.GetString(id, "") == jobKey, p);
                }
                var clearBtn = Btn("clear" + id, "×", () => Ta("clear|" + id), 694, y, 73, 37, false, p);
                clearBtn.interactable = plan.ContainsKey(id);
                y += 49;
            }
            var progress = s.GetDict("progress");
            var done = s.GetDict("done");
            var tasksCfg = TeamShift.C.GetDict("tasks");
            var result = string.Join("   ", jobs.Select(jb =>
                $"{jb.Item2} {progress.GetInt(jb.Item1, 0)}/{tasksCfg.GetDict(jb.Item1).GetInt("target", 0)} ({done.GetInt(jb.Item1, 0)})"));
            Put(result, 18, 395, 748, 34, 14, MenuStyle071.Muted, p);
            Put($"{Tx("Rack: ", "Rack: ")}{(Sim.Hosts.GetString("fault", "") == "rack" ? Tx("arıza", "offline") : Tx("çalışıyor", "online"))}   |   {Tx("Prosedür: ", "Runbook: ")}{(s.GetBool("procedure", false) ? Tx("hazır", "ready") : "—")}", 18, 432, 748, 33, 20, MenuStyle071.Gold, p);
            var last = s.GetDict("last");
            var details = string.Join("   ", last.Select(kv => $"{(people.TryGetValue(kv.Key, out var nm) ? nm : kv.Key)} +{kv.Value}"));
            Put(details, 18, 468, 748, 31, 17, MenuStyle071.Muted, p);
            Put(TeamNote, 18, 502, 748, 31, 19, MenuStyle071.Gold, p);
            Put($"{Tx("Yayın: ", "Deploy: ")}{s.GetInt("deployed", 0)}{Tx("   Doğrulama: ", "   Verified: ")}{s.GetInt("verified", 0)}", 18, 571, 748, 22, 14, MenuStyle071.Muted, p);
            Put(Tx("Görev ataması bir saat geçerlidir. Boş bırakılan kurucu çalışmaz.", "Assignments last one hour. An unassigned founder does not work."), 18, 542, 748, 28, 16, MenuStyle071.Muted, p);
            Btn("Tick", Tx("Vardiya: 1 saat", "Run one hour"), () => Ta("tick"), 18, 594, 227, 47, true, p);
            Btn("SaveTeam", Tx("Kaydet", "Save"), SaveGame, 264, 594, 230, 47, false, p);
            Btn("BackRoom", Tx("Sunucu odası", "Server room"), OpenRoom, 515, 594, 250, 47, false, p);
        }
    }
}
