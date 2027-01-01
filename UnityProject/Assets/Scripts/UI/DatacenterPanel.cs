using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;

namespace SaaSGame.UI
{
    /// <summary>
    /// Live server room / cloud datacenter panel and equipment inspector.
    /// </summary>
    public static class DatacenterPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static string Thermal(string zone) => DisplayText.L(zone switch
        {
            "warm" => "Sıcak",
            "hot" => "Aşırı ısınma",
            _ => "Serin",
        });

        public static Color Ink(string zone) => zone == "hot" ? SubscriberPanel.Danger : (zone == "warm" ? MenuStyle071.Gold : SubscriberPanel.Sea);

        public static string Reason(Dictionary<string, object> d)
        {
            if (d.GetBool("burst", false)) return DisplayText.L("Bugünün kirası ödendi; yarın yenilenmez.");
            if (d.GetBool("can_burst", false)) return DisplayText.L("Onayladığında yalnızca bugün için kasadan düşer.");
            return d.GetString("burst_reason", "") switch
            {
                "cash" => DisplayText.L("Kasa yetersiz · bugün $%d gerekiyor.").Replace("%d", d.GetInt("burst_cost", 0).ToString()),
                "phase" or "unavailable" => DisplayText.L("Canlı ürün gerekli"),
                "weekend" => DisplayText.L("Bir sonraki iş günü yeniden kontrol et."),
                "used" or "decided" => DisplayText.L("Bugün seçim yapıldı"),
                _ => DisplayText.L("Kiralama penceresi: 09:00–09:30."),
            };
        }

        public static void Rent(Menu080 sc)
        {
            sc.ManagementMenu.SubscriberNote = CloudDatacenter.Rent(sc.Sim.State)
                ? DisplayText.L("Kapasite bugün için açıldı. Otomatik yenileme yok.")
                : DisplayText.L("Kiralama yapılmadı. Saati ve kasayı kontrol et.");
            sc.Refresh();
        }

        public static string Summary(Dictionary<string, object> air)
        {
            double climate = air.GetDouble("climate", 22.0);
            int affected = air.GetDict("affected").Count;
            return DisplayText.L("Açık ofis %.1f °C  ·  Etkilenen kişi %d")
                .Replace("%.1f", $"{climate:F1}")
                .Replace("%d", affected.ToString());
        }

        public static void Draw(Menu080 sc, Transform parent)
        {
            if (sc == null || parent == null) return;
            var d = CloudDatacenter.Snapshot(sc.Sim.State);

            var p = new GameObject("DatacenterPanel", typeof(RectTransform)).GetComponent<RectTransform>();
            p.SetParent(parent, false);
            MenuStyle071.Place(p, 0, 0, 941, 576);

            SubscriberPanel.Line(sc, p, "DatacenterTitle", DisplayText.L("Canlı sistem odası"), 26, 10, 336, 45, 30, MenuStyle071.Ink);
            SubscriberPanel.Btn(sc, p, "OpenInfrastructure", DisplayText.L("Ağ koruması"), () => sc.ManagementMenu.OpenInfrastructure(sc), 736, 13, 179);
            SubscriberPanel.Line(sc, p, "DatacenterIntro", sc.Own(DisplayText.L("Randevu ve Yönetilen DB aynı yerel kapasiteyi paylaşır.")), 27, 56, 886, 27, 17, MenuStyle071.Muted);

            string zone = d.GetString("zone", "cool");
            double temp = d.GetDouble("temperature", 22.0);
            int racks = d.GetInt("racks", 0);
            int shortage = d.GetInt("shortage", 0);
            bool thermalRisk = d.GetBool("thermal_risk", false);

            var band = MenuStyle071.Surface(p, 26, 91, 889, 84, zone == "hot" ? Hex("#EBD2D2") : (zone == "warm" ? Hex("#E8DEC1") : Hex("#CBE3D4")));
            SubscriberPanel.Line(sc, band, "DatacenterTemperature", $"{temp:F2} °C", 15, 5, 152, 45, 32, Ink(zone));
            SubscriberPanel.Line(sc, band, "DatacenterStatus", Thermal(zone), 169, 9, 350, 38, 24, Ink(zone));
            if (shortage > 0)
                SubscriberPanel.Line(sc, band, "DatacenterShortage", DisplayText.L("Eksik kapasite: %d yuva · SLA riski").Replace("%d", shortage.ToString()), 531, 9, 342, 38, 17, SubscriberPanel.Danger);

            string hint = DisplayText.L("Sıcaklık güvenli aralıkta; termal kısma yok.");
            if (racks == 0 && d.GetInt("open_racks", 0) + d.GetInt("isolated_racks", 0) > 0)
                hint = sc.Tx("Kabin var ama içinde çalışan sunucu yok. Sunucu taktıkça müşteri kapasitesi artar.", "There is a cabinet but no running server in it. Each server you add makes room for customers.");
            else if (racks == 0) hint = DisplayText.L("Aktif yerel kabin yok. Kalıcı dış kapasiteyi kullanmaya devam edebilirsin.");
            else if (zone == "warm") hint = DisplayText.L("Yüksek sıcaklık uyarısı: klima ekle veya yükü dış kapasiteye dağıt.");
            else if (zone == "hot" && thermalRisk) hint = DisplayText.L("Kapasite ısı nedeniyle kısıldı. Gün kapanışında ek destek talebi ve SLA telafisi riski var.");
            else if (zone == "hot") hint = DisplayText.L("Kapasite ısı nedeniyle kısıldı. Kabinde müşteri yükü yok.");
            SubscriberPanel.Line(sc, band, "DatacenterThermalHint", hint, 15, 52, 857, 29, 16, MenuStyle071.Ink);

            var local = MenuStyle071.Surface(p, 26, 189, 436, 231, SubscriberPanel.Card);
            SubscriberPanel.Line(sc, local, "DatacenterLocalTitle", DisplayText.L("Yerel kapasite"), 14, 6, 405, 31, 21, MenuStyle071.Ink);
            SubscriberPanel.Line(sc, local, "DatacenterRacks", string.Format(sc.Tx("Kabin: {0}  (kompakt {1}, endüstriyel {2})", "Racks: {0}  (compact {1}, industrial {2})"), racks, d.GetInt("compact", 0), d.GetInt("industrial", 0)), 14, 37, 405, 23, 16, MenuStyle071.Ink);
            SubscriberPanel.Line(sc, local, "DatacenterRackLocations", string.Format(sc.Tx("Açık ofiste {0}, ayrı odada {1}", "In open office {0}, in separate room {1}"), d.GetInt("open_racks", 0), d.GetInt("isolated_racks", 0)), 14, 61, 405, 23, 16, MenuStyle071.Muted);
            SubscriberPanel.Line(sc, local, "DatacenterCapacity", string.Format(sc.Tx("Kullanılabilir yuva: {0} / {1}", "Usable slots: {0} / {1}"), d.GetInt("local_capacity", 0), d.GetInt("nominal_capacity", 0)), 14, 86, 405, 25, 17, SubscriberPanel.Sea);
            SubscriberPanel.Line(sc, local, "DatacenterAC", string.Format(sc.Tx("Klima: {0}  (açık ofis {1}, ayrı oda {2})", "Coolers: {0}  (open office {1}, separate room {2})"), d.GetInt("ac", 0), d.GetInt("open_ac", 0), d.GetInt("isolated_ac", 0)), 14, 113, 405, 25, 16, MenuStyle071.Ink);
            SubscriberPanel.Line(sc, local, "DatacenterLoad", string.Format(sc.Own(sc.Tx("Yerelde çalışan: Randevu {0}/{1}  ·  DB {2}/{3}", "Running locally: Booking {0}/{1}  ·  DB {2}/{3}")), d.GetInt("local_booking", 0), d.GetInt("booking_load", 0), d.GetInt("local_db", 0), d.GetInt("db_load", 0)), 14, 139, 405, 25, 16, MenuStyle071.Ink);
            SubscriberPanel.Line(sc, local, "DatacenterPower", DisplayText.L("Güç ve soğutma: $%d / gün").Replace("%d", d.GetInt("power_cost", 0).ToString()), 14, 165, 405, 27, 17, MenuStyle071.Gold);
            SubscriberPanel.Line(sc, local, "DatacenterSavings", DisplayText.L("Bugünkü DB lisans tasarrufu: $%d").Replace("%d", d.GetInt("savings", 0).ToString()), 14, 193, 405, 26, 16, SubscriberPanel.Sea);

            bool burstOn = d.GetBool("burst", false);
            bool canBurst = d.GetBool("can_burst", false);
            int burstCost = d.GetInt("burst_cost", 45);
            var burst = MenuStyle071.Surface(p, 478, 189, 437, 231, SubscriberPanel.Card);
            SubscriberPanel.Line(sc, burst, "DatacenterBurstTitle", DisplayText.L("Geçici dış kapasite"), 14, 6, 406, 31, 21, MenuStyle071.Ink);
            SubscriberPanel.Line(sc, burst, "DatacenterBurstStatus", burstOn ? DisplayText.L("Bugün etkin: +%d yuva").Replace("%d", d.GetInt("burst_capacity", 0).ToString()) : DisplayText.L("Bugün kiralama yok"), 14, 44, 407, 25, 17, burstOn ? SubscriberPanel.Sea : MenuStyle071.Muted);
            SubscriberPanel.Line(sc, burst, "DatacenterBurstQuote", DisplayText.L("+3 yuva · yerel ısı üretmez · $%d / gün").Replace("%d", burstCost.ToString()), 14, 77, 407, 25, 16, MenuStyle071.Ink);
            var b = SubscriberPanel.Btn(sc, burst, "DatacenterBurstButton", burstOn ? DisplayText.L("Bugün kiralandı") : DisplayText.L("Bugün için kirala · $%d").Replace("%d", burstCost.ToString()), () => Rent(sc), 14, 117, 408, canBurst);
            b.interactable = canBurst;
            SubscriberPanel.Line(sc, burst, "DatacenterBurstRule", Reason(d), 14, 177, 406, 27, 15, !b.interactable ? MenuStyle071.Gold : MenuStyle071.Muted);

            var build = MenuStyle071.Surface(p, 26, 425, 889, 95, Hex("#FFFFFF"));
            var air = WorkstationConditions.Exposure(sc.Sim.State);
            string office = Summary(air);
            var affected = air.GetDict("affected");
            if (affected.Count > 0)
            {
                foreach (var kv in affected)
                {
                    if (kv.Value is Dictionary<string, object> person)
                    {
                        office += $"    ·    {person.GetString("name", "")}  ·  {DisplayText.L("Gürültü")} {Mathf.RoundToInt(100f * (float)person.GetDouble("noise", 0.0))}%";
                        break;
                    }
                }
            }
            SubscriberPanel.Line(sc, build, "DatacenterBuildHint", office, 14, 4, 858, 27, 16, affected.Count > 0 ? MenuStyle071.Gold : SubscriberPanel.Sea);

            var choices = new (string Id, string Tool, string Key, int X)[]
            {
                ("Room", "room", "B → Duvar ör", 14),
                ("Rack", "rack", "Kabin ekle", 304),
                ("AC", "ac", "Klima ekle", 594),
            };
            for (int i = 0; i < choices.Length; i++)
            {
                var c = choices[i];
                string capTool = c.Tool;
                SubscriberPanel.Btn(sc, build, "DatacenterBuild" + c.Id, DisplayText.L(c.Key), () => sc.ManagementMenu.Place(sc, capTool, 0), c.X, 40, 278);
            }

            string note = sc.ManagementMenu.SubscriberNote;
            if (string.IsNullOrEmpty(note)) note = DisplayText.L("34 °C: sıcaklık uyarısı · 38 °C: termal kısma başlar.");
            SubscriberPanel.Line(sc, p, "DatacenterFeedback", note, 27, 531, 886, 28, 16, MenuStyle071.Muted);
        }

        /// <summary>The capacity line of the card: a cabinet tells what it carries itself, an air conditioner the whole room.</summary>
        public static string CapacityText(Menu080 sc, string id, Dictionary<string, object> e, Dictionary<string, object> reading)
        {
            if (e.GetString("kind", "") != "rack")
                return string.Format(sc.Tx("Müşteri kapasitesi: {0} · çalışan klima: {1}", "Customer capacity: {0} · running coolers: {1}"), reading.GetInt("local_capacity", 0), reading.GetInt("ac", 0));
            int tier = e.GetInt("tier", 0);
            return string.Format(sc.Tx("Bu kabin: {0} / {1} müşteri · çalışan klima: {2}", "This cabinet: {0} / {1} customers · running coolers: {2}"),
                CloudDatacenter.CabinetCustomers(sc.Sim.State, id, tier), CloudDatacenter.CabinetLimit(tier), reading.GetInt("ac", 0));
        }

        public static void Inspector(Menu080 sc, Dictionary<string, object> e)
        {
            if (sc == null || sc.Paper == null || e == null) return;
            var d = CloudDatacenter.EquipmentReading(sc.Sim.Studio, CloudDatacenter.Snapshot(sc.Sim.State), e);
            bool isRack = e.GetString("kind", "") == "rack";

            var card = MenuStyle071.Surface(sc.Paper, 853, 206, 404, isRack ? 306 : 259, Hex("#FAFBFCF7"));
            card.name = "PhysicalCloudInspector";
            if (sc.OfficeHudRef != null) sc.OfficeHudRef.CloudInspector = card;

            SubscriberPanel.Line(sc, card, "CloudInspectTitle", DisplayText.L("Canlı sistem odası"), 13, 6, 375, 31, 21, MenuStyle071.Ink);
            string variantKey = isRack
                ? (e.GetInt("tier", 0) == 0 ? "Kompakt kabin" : "Endüstriyel kabin")
                : (e.GetInt("tier", 0) == 0 ? "Duvar kliması" : "Kule tipi klima");
            string stateKey = e.GetBool("fault", false) ? "Arızalı" : (e.GetBool("power", true) ? "Devrede" : "Kapalı");
            SubscriberPanel.Line(sc, card, "CloudInspectEquipment", $"{DisplayText.L(variantKey)} · {DisplayText.L(stateKey)}", 13, 39, 375, 27, 17, SubscriberPanel.Sea);

            string zone = d.GetString("zone", "cool");
            SubscriberPanel.Line(sc, card, "CloudInspectTemperature", $"{d.GetDouble("temperature", 22.0):F2} °C · {Thermal(zone)}", 13, 70, 375, 27, 18, Ink(zone));
            SubscriberPanel.Line(sc, card, "CloudInspectCapacity", CapacityText(sc, sc.SelectedItem, e, d), 13, 100, 375, 25, 16, MenuStyle071.Muted);
            string loc = CloudDatacenter.Location(sc.Sim.Studio, e) == "isolated" ? DisplayText.L("İzole sistem odası") : DisplayText.L("Açık ofis · duvarsız");
            SubscriberPanel.Line(sc, card, "CloudInspectLocation", loc, 13, 129, 375, 25, 16, MenuStyle071.Ink);
            SubscriberPanel.Line(sc, card, "CloudInspectOffice", Summary(WorkstationConditions.Exposure(sc.Sim.State)), 13, 158, 375, 25, 16, MenuStyle071.Gold);
            SubscriberPanel.Btn(sc, card, "CloudInspectManage", DisplayText.L("Sistem odasını yönet"), () => sc.ManagementMenu.OpenDatacenter(sc), 13, 199, 187);
            SubscriberPanel.Btn(sc, card, "CloudInspectBuildRoom", DisplayText.L("B → Duvar ör"), () => PhysicalPlantUi.OpenInsulatedRoomTool(sc), 207, 199, 180);
            if (!isRack) return;
            string id = sc.SelectedItem;
            int shelves = ModularRacks.RackMaxU(e.GetInt("tier", 0));
            SubscriberPanel.Line(sc, card, "CloudInspectShelves", string.Format(sc.Tx("Dolu raf: {0} / {1}U", "Shelves in use: {0} / {1}U"), ModularRacks.FilledU(sc.Sim.State, id), shelves), 13, 254, 187, 32, 17, MenuStyle071.Ink);
            SubscriberPanel.Btn(sc, card, "CloudInspectFill", sc.Tx("Sunucu tak / çıkar", "Add / remove servers"), () => sc.ManagementMenu.OpenRacks(sc, id), 207, 250, 180);
        }
    }
}
