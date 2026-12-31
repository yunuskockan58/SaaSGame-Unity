using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;

namespace SaaSGame.UI
{
    /// <summary>
    /// R&amp;D virtualization lab layer (0.7.5): VM quota testing, pilot approval, and readiness.
    /// </summary>
    public class Menu075 : Menu074
    {
        public override void OnReady()
        {
            base.OnReady();
        }

        public override bool HostExampleAllowed(string path)
        {
            return !string.IsNullOrEmpty(path)
                && (path.Contains("/argeornekprofili/") || path.Contains("/inceleme/surum-075/"));
        }

        public void OpenLab()
        {
            if (Sim.Team.Count == 0) return;
            Nav("lab");
            PositionOps();
        }

        public override void RoomPage()
        {
            base.RoomPage();
            var mode = Sim.Team.GetDict("lab").GetString("mode", "");
            if (mode == "pilot" || mode == "ready")
                Put(Tx("Rack: sanal hizmetler + ayrılmış kapasite", "Rack: virtual services + reserved capacity"), 640, 105, 610, 40, 21, MenuStyle071.Gold);
        }

        public override void TeamPage()
        {
            base.TeamPage();
            Btn("Lab", Tx("Ar-Ge laboratuvarı", "R&D lab"), OpenLab, 840, 29, 340, 44, true);
        }

        public override void Render()
        {
            base.Render();
            if (Paper != null)
            {
                foreach (var label in Paper.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (label.text != null && label.text.EndsWith("0.7.4"))
                        label.text = label.text.Substring(0, label.text.Length - 5) + "0.7.5";
                }
            }
            if (Stage == "lab" && Sim.Team.Count > 0) LabPage();
        }

        public override void OnInput()
        {
            if (Stage == "lab" && Input.GetKeyDown(KeyCode.Escape))
            {
                OpenTeamPage();
                InputHandled = true;
                return;
            }
            base.OnInput();
        }

        public override string Word(string k)
        {
            switch (k)
            {
                case "vm_affinity": return Tx("Önce VM pilotunu geri al", "Roll back the VM pilot first");
                case "two_clients": return Tx("2 imzalı mevcut müşteri + kurulu rack gerekli", "Requires 2 signed existing customers and installed rack");
                case "vm_staff": return Tx("Sanallaştırma uzmanı gerekli", "Virtualization specialist required");
                case "lab_locked": return Tx("Ar-Ge bütçesi ve açık araştırma gerekli", "Fund an open research project first");
                case "lab_build": return Tx("İki Ar-Ge saati, iki VM kotası ve çalışan rack gerekli", "Needs two research hours, two VM quotas and an online rack");
                case "lab_window": return Tx("Önce art arda üç sağlıklı lab saati", "Needs three consecutive healthy lab hours");
                case "pilot_window": return Tx("Önce art arda üç sağlıklı pilot saati", "Needs three consecutive healthy pilot hours");
                case "vm_ram": return Tx("VM RAM kotası yetersiz", "VM RAM quota too small");
                case "vm_cpu": return Tx("VM CPU kotası yetersiz", "VM CPU quota too small");
                case "vm_disk": return Tx("VM disk kotası yetersiz", "VM disk quota too small");
                case "host_ram": return Tx("Rack RAM kapasitesi yetersiz", "Rack RAM capacity exceeded");
                case "host_cpu": return Tx("Rack CPU kapasitesi yetersiz", "Rack CPU capacity exceeded");
                case "host_disk": return Tx("Rack disk kapasitesi yetersiz", "Rack disk capacity exceeded");
                case "unsafe_room": return Tx("Yayın için rack çevrimiçi, oda 28°C altı ve klima açık olmalı", "Readiness needs online rack, room below 28°C and active cooling");
                case "lab_load": return Tx("Lab: kapasite / sıcaklık / rack durumu", "Lab: capacity / heat / host unavailable");
                case "lab_ok": return Tx("Lab testi sağlıklı", "Lab test healthy");
                case "pilot_failed": return Tx("Pilot kesildi; sayaç sıfırlandı", "Pilot interrupted; streak reset");
                case "pilot_ok": return Tx("Pilot müşterileri sağlıklı", "Pilot customers healthy");
                default: return base.Word(k);
            }
        }

        public Button ActionButton(string id, string label, string a, int x, int y, int w, Transform p, bool hot = false)
        {
            return Btn(id, label, () => Ta(a), x, y, w, 43, hot, p);
        }

        public virtual void LabPage()
        {
            var s = Sim.Team.GetDict("lab");
            var p = MenuStyle071.Surface(Paper, 16, 16, 735, 676, new Color(0.06f, 0.15f, 0.19f, 0.96f));
            Put(Tx("ÜRÜN  /  SANALLAŞTIRMA V1", "PRODUCT  /  VIRTUALIZATION V1"), 17, 10, 698, 29, 15, MenuStyle071.Gold, p);
            Put($"{Tx("İki iş yükü, tek rack", "Two workloads, one host")}    ${Sim.Cash}", 17, 40, 698, 48, 30, MenuStyle071.Ink, p);
            Put(Tx("Test kopyaları gelir üretmez. Pilot mevcut sözleşmeleri taşır.", "Lab copies earn nothing. Pilot moves existing signed workloads."), 17, 92, 699, 25, 16, MenuStyle071.Muted, p);

            if (s.Count == 0)
            {
                ActionButton("HireVM", Tx("VM uzmanı işe al · $480", "Hire VM specialist · $480"), "hire|virtual", 17, 143, 335, p);
                ActionButton("Fund", Tx("Ar-Ge bütçesi · $420", "Fund R&D · $420"), "lab_start", 369, 143, 346, p, true);
                Put(Tx("Gerekli: 2 müşteri, kurulu rack, VM uzmanı ve bütçe.", "Requires 2 signed customers, a rack, a VM engineer, and funding."), 17, 208, 695, 40, 20, MenuStyle071.Ink, p);
            }
            else
            {
                var mode = s.GetString("mode", "research");
                var modeLabel = mode switch
                {
                    "lab" => Tx("İç test", "Lab"),
                    "pilot" => Tx("Müşteri pilotu", "Signed pilot"),
                    "ready" => Tx("Ürün hazır", "Product ready"),
                    _ => Tx("Ar-Ge", "Research"),
                };
                Put($"{modeLabel}   ·   {Tx("Ar-Ge", "R&D")} {s.GetInt("research", 0)}/2   ·   {Tx("test", "test")} {s.GetInt("test", 0)}/3   ·   {Tx("pilot", "pilot")} {s.GetInt("pilot", 0)}/3", 17, 125, 698, 35, 21, MenuStyle071.Gold, p);
                ActionButton("Research", Tx("Uzman: Ar-Ge ayır", "Engineer: assign R&D"), "assign|virtual|virt_rd", 17, 169, 272, p);
                ActionButton("Support", Tx("Uzman: VM desteği", "Engineer: VM support"), "assign|virtual|vm_support", 303, 169, 252, p);
                ActionButton("ClearVM", Tx("Görevi kaldır", "Clear"), "clear|virtual", 568, 169, 145, p);

                var vmDict = s.GetDict("vm");
                var served = s.GetDict("served");
                var y = 226;
                string[] kinds = { "small", "fit", "large" };
                string[] kindLabels = { Tx("Düşük", "Small"), Tx("Dengeli", "Balanced"), Tx("Yüksek", "Large") };
                foreach (var kv in Sim.Hosts.GetDict("assign"))
                {
                    var id = kv.Key;
                    var choice = vmDict.GetString(id, "");
                    var cap = VirtualLab.Vector(id, choice != "" ? choice : "fit");
                    Put($"{id}  ·  {(choice != "" ? choice : "—")}  ·  {cap[0]} CPU / {cap[1]} GB RAM / {cap[2]} GB SSD  ·  {served.GetInt(id, 0)} pts", 17, y, 698, 31, 18, MenuStyle071.Ink, p);
                    for (var i = 0; i < 3; i++)
                        ActionButton(id + kinds[i], kindLabels[i], $"lab_vm|{id}|{kinds[i]}", 17 + i * 235, y + 35, 223, p, choice == kinds[i]);
                    y += 88;
                }
                ActionButton("LabStart", Tx("Lab testi", "Lab test"), "lab_test", 17, 405, 167, p);
                ActionButton("Pilot", Tx("Pilot onayı", "Approve pilot"), "lab_pilot", 192, 405, 167, p);
                ActionButton("Publish", Tx("Ürün hazır", "Mark ready"), "lab_publish", 367, 405, 167, p);
                ActionButton("Rollback", Tx("Pilot geri al", "Roll back"), "lab_rollback", 542, 405, 171, p);
                var reserved = new List<int>(VirtualLab.Overhead);
                foreach (var kv in vmDict)
                {
                    var r = VirtualLab.Vector(kv.Key, kv.Value?.ToString() ?? "fit");
                    for (var i = 0; i < 3; i++) reserved[i] += r[i];
                }
                var total = HostRoom.HOSTS.GetList("rack");
                var t0 = total.Count > 0 ? total[0] : 0;
                var t1 = total.Count > 1 ? total[1] : 0;
                var t2 = total.Count > 2 ? total[2] : 0;
                Put($"{Tx("Ayrılan / rack", "Reserved / rack")}   CPU {reserved[0]}/{t0}   RAM {reserved[1]}/{t1} GB   SSD {reserved[2]}/{t2} GB", 17, 460, 698, 27, 17, MenuStyle071.Muted, p);
                var last = s.GetString("last", "");
                Put(last != "" ? Word(last) : "", 17, 493, 698, 27, 16, MenuStyle071.Muted, p);
            }
            Put(TeamNote, 17, 526, 698, 34, 19, MenuStyle071.Gold, p);
            ActionButton("HourLab", Tx("1 saat ilerlet", "Advance one hour"), "tick", 17, 591, 225, p, true);
            Btn("SaveLab", Tx("Kaydet", "Save"), SaveGame, 253, 591, 225, 43, false, p);
            Btn("Crew", Tx("Ekip vardiyası", "Team roster"), OpenTeamPage, 488, 591, 225, 43, false, p);
        }
    }
}
