using System.Collections.Generic;
using UnityEngine;
using TMPro;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using Vector3 = UnityEngine.Vector3;

namespace SaaSGame.UI
{
    /// <summary>
    /// Host room capacity layer (0.7.3): annex racks, cooling expansion, and service assignment.
    /// </summary>
    public class Menu073 : Menu072
    {
        public GameObject HardwareRoot;
        public string HardwareSignature = "";
        public string Feedback = "";

        public override void OnReady()
        {
            base.OnReady();
        }

        public virtual bool HostExampleAllowed(string path)
        {
            return !string.IsNullOrEmpty(path)
                && (path.Contains("/kapasiteornekprofili/") || path.Contains("/inceleme/surum-073/"));
        }

        public override void OpsPage()
        {
            base.OpsPage();
            var b = Btn("Hosts", Tx("Sunucu kapasitesi", "Host capacity"), OpenRoom, 739, 82, 500, 46, true);
            var closed = Sim.Management.GetBool("closed", false);
            b.interactable = closed;
            if (!closed)
            {
                var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null)
                    tmp.text = Tx("Kapasite: önce yönetici vardiyasını kapat", "Capacity: finish the management shift first");
            }
        }

        public void OpenRoom()
        {
            if (!Sim.OpenHosts()) return;
            Nav("hosts");
            PositionOps();
        }

        public override void OnInput()
        {
            if (Stage == "hosts" && Input.GetKeyDown(KeyCode.Escape))
            {
                OpenManagement();
                InputHandled = true;
                return;
            }
            base.OnInput();
        }

        public virtual void Ha(string a)
        {
            var why = HostRoom.Reason(Sim.Hosts, a, Sim.Cash);
            if (why == "") Sim.HostAction(a);
            Feedback = Word(why);
            Refresh();
        }

        public virtual string Word(string k)
        {
            switch (k)
            {
                case "": return Tx("Uygulandı", "Applied");
                case "limit": return Tx("Kapasite gözlem sınırı", "Capacity observation limit");
                case "repair_first": return Tx("Önce fanı onar", "Repair the fan first");
                case "external": return Tx("Mevcut hizmette", "Existing service");
                case "offline": return Tx("Çevrimdışı", "Offline");
                case "ok": return Tx("Sağlıklı", "Healthy");
                case "warning": return Tx("! Isı uyarısı", "! Heat warning");
                case "slow": return Tx("! Isı: yavaş", "! Heat: degraded");
                case "demand_gate": return Tx("2 sözleşme veya 8 işletim saati", "2 contracts or 8 operating hours");
                case "owned": return Tx("Zaten etkin", "Already active");
                case "rack_first": return Tx("Önce ikinci sunucuyu kur", "Install the second host first");
                case "space": return Tx("Ek soğutma yeri dolu", "Expansion cooling bay occupied");
                case "cash": return Tx("Nakit yetersiz", "Insufficient funds");
                case "cpu": return Tx("CPU kapasitesi yetersiz", "Insufficient CPU capacity");
                case "ram": return Tx("RAM yetersiz", "Insufficient RAM");
                case "disk": return Tx("Disk yetersiz", "Insufficient disk");
                default: return k;
            }
        }

        public override void Render()
        {
            base.Render();
            if (Paper != null)
            {
                foreach (var label in Paper.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (label.text != null && label.text.EndsWith("0.7.2"))
                        label.text = label.text.Substring(0, label.text.Length - 5) + "0.7.3";
                }
            }
            if (Stage == "hosts" && Sim.Hosts.Count > 0)
            {
                RoomPage();
                if (Airflow != null) Airflow.SetActive(Sim.Hosts.GetBool("base_on", false));
            }
            if (Annex == null) return;
            var s = Sim.Hosts;
            var key = $"{s.GetBool("rack", false)}{s.GetString("extra", "")}{s.GetString("fault", "")}{s.GetInt("hot", 0) > 0}{PhysicalPlant.Bound(s, "rack")}";
            if (AnnexChassis != null && PhysicalPlant.Bound(s, "annex") != "-") AnnexChassis.SetActive(false);
            if (HardwareSignature == key) return;
            HardwareSignature = key;
            if (HardwareRoot != null) NodeHelpers.SafeDestroy(HardwareRoot);
            HardwareRoot = NodeHelpers.CreateNode3D("HostHardware", Annex.transform);
            if (s.GetBool("rack", false) && PhysicalPlant.Bound(s, "rack") == "-")
            {
                AddAsset("rack_compact", new Vector3(4.32f, 0f, -1.6f), 0.88f, 0f, HardwareRoot.transform);
                AddAsset("server_2u", new Vector3(4.32f, 0.47f, -1.31f), 0.088f, 0f, HardwareRoot.transform);
                var statusColor = (s.GetString("fault", "") == "rack" || s.GetInt("hot", 0) > 0) ? new Color(1f, 0.27f, 0f) : new Color(0.5f, 1f, 0.83f);
                var lens = NodeHelpers.CreateBox("RackStatusLens", new Vector3(0.23f, 0.055f, 0.04f), statusColor, HardwareRoot.transform);
                var lensCol = lens.GetComponent<Collider>();
                if (lensCol != null) NodeHelpers.SafeDestroy(lensCol);
                var lensRend = lens.GetComponent<MeshRenderer>();
                if (lensRend != null && lensRend.sharedMaterial != null)
                    lensRend.sharedMaterial.hideFlags = HideFlags.HideAndDontSave;
                lens.transform.localPosition = new Vector3(4.32f, 0.80f, -1.23f);
            }
            if (s.GetString("extra", "") == "wall")
                AddAsset("cooler_wall", new Vector3(4.2f, 1.66f, -2.43f), 0.33f, 0f, HardwareRoot.transform);
            if (s.GetString("extra", "") == "tower")
                AddAsset("cooler_floor", new Vector3(6.16f, 0f, 0.30f), 1.0f, 0f, HardwareRoot.transform);
        }

        public override void UpdateSignals()
        {
            base.UpdateSignals();
            if (Sim.Hosts.Count == 0 || Stage == "management") return;
            var s = Sim.Hosts;
            if (Airflow != null) Airflow.SetActive(s.GetBool("base_on", false) && !s.GetBool("base_fault", false));
            if (SignalLamp != null)
            {
                var bad = s.GetBool("base_fault", false) || s.GetInt("hot", 0) > 0;
                var c = bad ? new Color(1f, 0.27f, 0f) : s.GetBool("base_on", false) ? new Color(0.5f, 1f, 0.83f) : Color.gray;
                var r = SignalLamp.GetComponent<MeshRenderer>();
                if (r != null && r.sharedMaterial != null)
                {
                    r.sharedMaterial.color = c;
                    r.sharedMaterial.EnableKeyword("_EMISSION");
                    if (r.sharedMaterial.HasProperty("_EmissionColor")) r.sharedMaterial.SetColor("_EmissionColor", c);
                }
                SignalLamp.transform.localEulerAngles = new Vector3(0f, 0f, bad ? 0.78f * Mathf.Rad2Deg : 0f);
            }
        }

        public virtual void RoomPage()
        {
            var s = Sim.Hosts;
            var p = MenuStyle071.Surface(Paper, 16, 14, 497, 682, new Color(0.06f, 0.15f, 0.19f, 0.96f));
            Put(Tx("OPERASYON  /  KAPASİTE", "OPERATIONS  /  CAPACITY"), 16, 7, 462, 28, 15, MenuStyle071.Gold, p);
            Put($"{Tx("Sunucu odası", "Server room")}    ${Sim.Cash}", 16, 37, 467, 42, 29, MenuStyle071.Ink, p);
            Put($"{s.GetInt("hour", 0) % 24:D2}:00   {s.GetDouble("temp", 22.0):F1} °C   {Tx("Isı / soğutma", "Heat / cooling")} {HostRoom.Heat(s):F1} / {HostRoom.Cooling(s):F1}", 16, 80, 465, 30, 18, MenuStyle071.Lime, p);

            var y = 118;
            foreach (var kv in HostRoom.HOSTS)
            {
                var host = kv.Key;
                var cap = kv.Value as List<object> ?? new List<object>();
                var u = HostRoom.Usage(s, host, s.GetInt("hour", 0));
                var active = host == "annex" || s.GetBool("rack", false);
                var c0 = cap.Count > 0 ? cap[0] : 0;
                var c1 = cap.Count > 1 ? cap[1] : 0;
                var c2 = cap.Count > 2 ? cap[2] : 0;
                var line = active
                    ? $"CPU {u[0]}/{c0}   RAM {u[1]}/{c1} GB   SSD {u[2]}/{c2} GB"
                    : Tx("Boş alan", "Empty bay");
                Put($"{host.ToUpper()}   {line}", 16, y, 470, 32, 16, MenuStyle071.Ink, p);
                y += 32;
            }
            var assign = s.GetDict("assign");
            var service = s.GetDict("service");
            foreach (var kv in assign)
            {
                var id = kv.Key;
                var dest = kv.Value?.ToString() ?? "";
                Put($"{id}  ·  {(dest != "pending" ? dest.ToUpper() : Tx("Dış servis", "External"))}  ·  {Word(HostRoom.Health(s, id))}  {service.GetInt(id, 0)}", 16, y, 470, 32, 16, MenuStyle071.Muted, p);
                y += 31;
                string[] targets = { "annex", "rack" };
                for (var i = 0; i < 2; i++)
                {
                    var tgt = targets[i];
                    Btn(id + tgt, "→ " + tgt.ToUpper(), () => Ha($"{id}|{tgt}"), 16 + 233 * i, y, 226, 34, false, p);
                }
                y += 41;
            }

            y = 337;
            Put(Tx("Yatırım  ·  ek soğutma için tek yer", "Investment  ·  one expansion cooling slot"), 16, y, 465, 31, 17, MenuStyle071.Gold, p);
            var investments = new[]
            {
                ("rack", Tx("İkinci sunucu", "Second host")),
                ("wall", Tx("Ek duvar kliması", "Second wall AC")),
                ("tower", Tx("Zemin tipi kule", "Floor tower AC")),
            };
            foreach (var entry in investments)
            {
                y += 39;
                var key = entry.Item1;
                var price = HostRoom.PRICE.GetInt(key, 0);
                Btn(key, $"{entry.Item2}   ${price}", () => Ha(key), 16, y, 259, 34, false, p);
                var why = HostRoom.Reason(s, key, Sim.Cash);
                Put(why != "" ? Word(why) : Tx("Yer uygun", "Space available"), 282, y, 207, 34, 15, MenuStyle071.Muted, p);
            }
            Btn("Hour", Tx("1 saat ilerlet", "Advance 1 hour"), () => Ha("hour"), 16, 502, 225, 38, true, p);
            var fault = s.GetString("fault", "");
            Btn("Isolate", fault == "" ? Tx("Rack: bakıma al", "Rack: take offline") : Tx("Rack: geri al", "Rack: restore"),
                () => Ha(fault == "" ? "isolate" : "repair"), 249, 502, 232, 38, false, p);
            var baseFault = s.GetBool("base_fault", false);
            var baseOn = s.GetBool("base_on", false);
            Btn("BaseAC", baseFault ? Tx("Fanı onar (1 saat)", "Repair fan (1 hour)")
                : Tx("Duvar AC: " + (baseOn ? "AÇIK" : "KAPALI"), "Wall AC: " + (baseOn ? "ON" : "OFF")),
                () => Ha(baseFault ? "base_repair" : "wall_test"), 16, 546, 225, 34, false, p);
            Put(Feedback, 249, 546, 234, 34, 16, MenuStyle071.Gold, p);
            Put(Tx("Hizmet puanı/saat: normal 100 · yavaş 50 · kapalı 0", "Service units/hour: healthy 100 · throttled 50 · offline 0"), 16, 577, 468, 24, 14, MenuStyle071.Muted, p);
            Btn("Store", Tx("Kaydet", "Save"), SaveGame, 16, 607, 221, 42, false, p);
            Btn("Exit", Tx("Vardiyaya dön", "Back to shift"), OpenManagement, 247, 607, 234, 42, false, p);
        }
    }
}
