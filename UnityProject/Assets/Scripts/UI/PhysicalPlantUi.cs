using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;

namespace SaaSGame.UI
{
    /// <summary>
    /// Physical server room / rack / AC inspector overlay.
    /// </summary>
    public static class PhysicalPlantUi
    {
        public static void OpenInsulatedRoomTool(Menu080 sc)
        {
            if (sc == null) return;
            sc.Nav("play");
            sc.SelectedItem = "";
            sc.RotationSlot = 0;
            if (!sc.Building) sc.ToggleBuild();
            sc.ChooseTool("box_room");
            sc.FreeWallType = "insulated_tech";
            sc.FreeWallKind = FreeformWalls.WallSpec("insulated_tech").GetString("kind", "server");
            sc.Refresh();
        }

        public static void Draw(Menu080 sc, string id)
        {
            if (sc == null || sc.Paper == null || string.IsNullOrEmpty(id)) return;
            var s = sc.Sim;
            var d = s.Studio;
            var items = d.GetDict("items");
            if (!items.ContainsKey(id)) return;
            var item = items.GetDict(id);

            if (s.Phase == 8 && s.Product)
            {
                DatacenterPanel.Inspector(sc, item);
                return;
            }

            var fp = StudioLayout.Footprint(item);
            var r = StudioLayout.ServerRoomEnclosing(d, fp);
            bool isolated = r.Size.X > 0 && r.Size.Y > 0;
            var rm = isolated ? new Dictionary<string, object>() : StudioLayout.RoomEnclosing(d, fp);
            bool inOfficeRoom = !isolated && rm.Count > 0;
            bool isRack = item.GetString("kind", "") == "rack";
            var zone = s.Hosts.GetDict("plant");
            bool closed = s.State.GetDict("management").GetBool("closed", false);

            int panelH = (!isolated && closed) ? 420 : (closed ? 369 : (!isolated ? 218 : 124));
            Color bg = ColorUtility.TryParseHtmlString("#D8E0EAF5", out var cbg) ? cbg : MenuStyle071.GlassSheet;
            var panel = MenuStyle071.Surface(sc.Paper, s.Phase >= 9 ? 853 : 18, s.Phase >= 9 ? 183 : 160, 404, panelH, bg);
            panel.name = "PhysicalPlantInspector";

            string location;
            if (isolated) location = $"{sc.Tx("İZOLE SİSTEM ODASI", "ISOLATED SERVER ROOM")}  ·  {r.Size.X} × {r.Size.Y}";
            else if (inOfficeRoom)
            {
                var rmRect = StudioLayout.Rect(rm.GetList("rect"));
                location = $"{sc.Tx("OFİS ODASI (YALITIMSIZ)", "OFFICE ROOM (UNINSULATED)")}  ·  {rmRect.Size.X} × {rmRect.Size.Y}";
            }
            else location = sc.Tx("AÇIK OFİS · DUVAR YOK", "OPEN OFFICE · NO WALLS");

            var locLbl = sc.Put(location, 12, 6, 376, 31, 17, MenuStyle071.Gold, panel);
            if (locLbl != null) locLbl.overflowMode = TextOverflowModes.Ellipsis;

            if (!isolated)
            {
                var openHw = CloudDatacenter.OpenHardware(d, s.State);
                double tempC = CloudDatacenter.OfficeClimate(s.State, openHw);
                int acCnt = openHw.GetInt("open_ac", 0);
                var exp = WorkstationConditions.Exposure(s.State);
                string hwState = item.GetBool("fault", false) ? sc.Tx("ARIZALI", "FAULT") : (item.GetBool("power", true) ? sc.Tx("Aktif (açık)", "Active (on)") : sc.Tx("Kapalı", "Off"));
                var tLbl = sc.Put($"{tempC:F1} °C  ·  {sc.Tx("Klima", "AC")}: {acCnt}  ·  {hwState}", 12, 41, 380, 28, 16, tempC >= 27.0 ? MenuStyle071.Gold : MenuStyle071.Lime, panel);
                if (tLbl != null) tLbl.overflowMode = TextOverflowModes.Ellipsis;
                string warn = sc.Tx("Yalıtımsız alan: çalışanlara ısı ve gürültü cezası verir.", "Uninsulated area: heat & noise penalty on workers.");
                int aff = exp.GetDict("affected").Count;
                if (aff > 0) warn += $" ({sc.Tx("Etkilenen", "Affected")}: {aff})";
                var wLbl = sc.Put(warn, 12, 73, 380, 44, 15, MenuStyle071.Gold, panel);
                if (wLbl != null) { wLbl.textWrappingMode = TextWrappingModes.Normal; wLbl.overflowMode = TextOverflowModes.Ellipsis; }
                sc.Btn("PlantBuildRoom", sc.Tx("İzole sistem odası ör", "Build isolated room"), () => OpenInsulatedRoomTool(sc), 12, 123, 378, 36, false, panel);

                if (!closed)
                {
                    if (isRack)
                    {
                        var rd = LiveHardware.RackReading(s.State, d, id);
                        var rLbl = sc.Put(rd.GetBool("online", false) ? sc.Tx("Kabin çevrimiçi — yalıtımsız çalışıyor.", "Cabinet online — running uninsulated.") : sc.Tx("Kabin hazır (gücü kapalı veya arızalı).", "Cabinet standby (powered off or faulted)."),
                            12, 167, 378, 34, 15, MenuStyle071.Ink, panel);
                        if (rLbl != null) { rLbl.textWrappingMode = TextWrappingModes.Normal; rLbl.overflowMode = TextOverflowModes.Ellipsis; }
                    }
                    else
                    {
                        sc.Put(sc.Tx("Bu klima: ", "This AC: ") + hwState, 12, 167, 378, 32, 16, item.GetBool("fault", false) ? MenuStyle071.Gold : MenuStyle071.Ink, panel);
                    }
                    return;
                }
            }

            if (!closed)
            {
                sc.Put(sc.Tx("Henüz müşteri sunucusu bağlı değil.", "No customer server connected yet."), 12, 49, 380, 32, 16, MenuStyle071.Ink, panel);
                sc.Put(sc.Tx("Tesis vardiyası tamamlanınca buraya taşı.", "Move a server here after the plant shift."), 12, 84, 380, 32, 15, MenuStyle071.Muted, panel);
                return;
            }

            var bindings = new List<string>();
            foreach (var h in new[] { "annex", "rack" })
                if (PhysicalPlant.Bound(s.Hosts, h) != "-") bindings.Add(h);

            if (isolated)
            {
                if (bindings.Count == 0)
                {
                    sc.Put(sc.Tx("Boş kabin kapasite üretmez.", "An empty cabinet supplies no capacity."), 12, 42, 380, 35, 17, MenuStyle071.Muted, panel);
                }
                else
                {
                    double heat = HostRoom.Heat(s.Hosts, true) + 0.1 * zone.GetDouble("other", 0.0);
                    double cool = PhysicalPlant.Cooling(s.Hosts);
                    sc.Put($"{zone.GetDouble("temp", 22.0):F1} °C  ·  {sc.Tx("Isı / soğutma", "Heat / cooling")} {heat:F1} / {cool:F1}",
                        12, 41, 383, 32, 18, zone.GetInt("hot", 0) > 0 ? MenuStyle071.Gold : MenuStyle071.Lime, panel);
                    sc.Put(sc.Tx("Devredeki klima: ", "Active AC: ") + zone.GetInt("active_ac", 0), 12, 73, 380, 28, 16, MenuStyle071.Muted, panel);
                }
            }

            int y = isolated ? 107 : 168;
            if (isRack)
            {
                string occupied = "";
                foreach (var h in new[] { "annex", "rack" })
                    if (PhysicalPlant.Bound(s.Hosts, h) == id) occupied = h;

                foreach (var h in new[] { "annex", "rack" })
                {
                    if (h == "rack" && !s.Hosts.GetBool("rack", false)) continue;
                    if (!string.IsNullOrEmpty(occupied) && occupied != h) continue;
                    string label = h == "annex" ? sc.Tx("Ana sunucu", "Primary host") : sc.Tx("İkinci sunucu", "Second host");
                    string capH = h;
                    string target = occupied == h ? "-" : id;
                    sc.Btn("Mount" + h, (occupied == h ? sc.Tx("Tesise geri taşı: ", "Return to plant: ") : sc.Tx("Kabine taşı: ", "Mount in cabinet: ")) + label, () => Change(sc, capH, target), 12, y, 378, 37, false, panel);
                    y += 39;
                }

                if (!string.IsNullOrEmpty(occupied))
                {
                    var u = HostRoom.Usage(s.Hosts, occupied, s.Hosts.GetInt("hour", 0));
                    var cap = HostRoom.HOSTS.GetList(occupied);
                    if (u.Count >= 3 && cap.Count >= 3)
                        sc.Put($"CPU {u[0]}/{cap[0]}   RAM {u[1]}/{cap[1]} GB   SSD {u[2]}/{cap[2]} GB", 12, y, 378, 28, 15, MenuStyle071.Ink, panel);
                    y += 30;

                    var assignDict = s.Hosts.GetDict("assign");
                    var clients = new List<string>(assignDict.Keys);
                    clients.Sort(StringComparer.Ordinal);
                    if (clients.Count > 0)
                    {
                        int idx = sc.PlantClientIndex % clients.Count;
                        if (idx < 0) idx += clients.Count;
                        string client = clients[idx];
                        string cname = client switch
                        {
                            "booking_clinic_01" => sc.Tx("Klinik", "Clinic"),
                            HostRoom.ROTA => sc.Tx("Rota Randevu", "Rota Booking"),
                            "continuation_prospect_01" => sc.Tx("Yeni kurumsal müşteri", "New business account"),
                            _ => client,
                        };
                        bool here = assignDict.GetString(client, "") == occupied;
                        string action = $"{client}|{occupied}";
                        string why = here ? "" : s.PlantHostActionReason(action);
                        string desc = here ? $"{DisplayText.L(HostRoom.Health(s.Hosts, client))} · {s.Hosts.GetDict("service").GetInt(client, 0)}"
                            : (!string.IsNullOrEmpty(why) ? DisplayText.L(why) : sc.Tx("Taşınabilir", "Available to migrate"));
                        sc.Put($"{cname} · {desc}", 12, y, 379, 34, 16, (here && zone.GetInt("hot", 0) > 0) ? MenuStyle071.Gold : MenuStyle071.Ink, panel);
                        y += 36;
                        var b = sc.Btn("PlantClient" + client, here ? sc.Tx("Burada çalışıyor", "Hosted here") : sc.Tx("Bu müşteriyi taşı", "Migrate customer"), () => Assign(sc, action), 12, y, 210, 40, false, panel);
                        b.interactable = !here && string.IsNullOrEmpty(why);
                        if (clients.Count > 1)
                            sc.Btn("NextPlantClient", $"{sc.Tx("Müşteri", "Account")} {idx + 1}/{clients.Count} ›", () => Next(sc), 228, y, 158, 40, false, panel);
                        y += 48;
                    }
                }
            }
            else
            {
                string st = item.GetBool("fault", false) ? sc.Tx("ARIZALI", "FAULT") : (item.GetBool("power", true) ? sc.Tx("Açık", "On") : sc.Tx("Kapalı", "Off"));
                sc.Put(sc.Tx("Bu klima: ", "This AC: ") + st, 12, y, 378, 40, 19, item.GetBool("fault", false) ? MenuStyle071.Gold : MenuStyle071.Ink, panel);
            }

            if (bindings.Count > 0)
            {
                bool hasTeam = s.State.GetList("team").Count > 0;
                string act = hasTeam ? "tick" : "hour";
                string why = hasTeam ? TeamShift.Reason(s.State.GetDict("team_book"), s.Hosts, act, s.Cash) : HostRoom.Reason(s.Hosts, act, s.Cash);
                var stepBtn = sc.Btn("PlantHour", sc.Tx("İşlet: 1 saat", "Operate: 1 hour"), () => Step(sc), 12, Mathf.Max(y, 258), 378, 38, true, panel);
                stepBtn.interactable = string.IsNullOrEmpty(why);
            }
        }

        public static void Next(Menu080 sc) { sc.PlantClientIndex++; sc.Refresh(); }

        public static void Change(Menu080 sc, string h, string id)
        {
            if (!sc.Sim.PlantMount(h, id)) sc.StudioNote = sc.TextReason("plant_busy");
            sc.Refresh();
        }

        public static void Assign(Menu080 sc, string a)
        {
            if (!sc.Sim.HostAction(a)) sc.StudioNote = sc.TextReason("plant_busy");
            sc.Refresh();
        }

        public static void Step(Menu080 sc)
        {
            if (sc.Sim.State.GetList("team").Count == 0) sc.Sim.HostAction("hour");
            else sc.Sim.TeamAction("tick");
            sc.Refresh();
        }
    }
}
