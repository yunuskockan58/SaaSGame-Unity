using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;
using Vector2Int = UnityEngine.Vector2Int;

namespace SaaSGame.UI
{
    /// <summary>
    /// Full company management modal window coordinating all departments,
    /// sub-views (subscribers, prepaid, managed DB, datacenter, racks, VPS,
    /// marketing, fairs, tech, milestones, HR/roster, desk planner, shop/inventory,
    /// maintenance, finance, loans, charts, annual reports).
    /// Translated from scripts/ui/office_management.gd.
    /// </summary>
    public class OfficeManagement
    {
        public static readonly Color ObsScrim = MenuStyle071.Hex("#1E293B66");
        public static readonly Color ObsSheet = MenuStyle071.Hex("#D8E0EAF5");
        public static readonly Color ObsHeader = MenuStyle071.Hex("#CDD7E3");
        public static readonly Color ObsCard = MenuStyle071.Hex("#E5EBF2");
        public static readonly Color ObsInset = MenuStyle071.Hex("#CDD7E3");
        public static readonly Color ObsHairline = MenuStyle071.Hex("#B6C4D4");
        public static readonly Color ObsHairlineStrong = MenuStyle071.Hex("#8D9FB3");
        public static readonly Color ObsHead = MenuStyle071.Hex("#36537E");
        public static readonly Color ObsHeadLip = MenuStyle071.Hex("#273E61");
        public static readonly Color ObsOnHead = MenuStyle071.Hex("#F1F5F9");
        public static readonly Color ObsText = MenuStyle071.Hex("#1E293B");
        public static readonly Color ObsMuted = MenuStyle071.Hex("#475569");
        public static readonly Color ObsSubtle = MenuStyle071.Hex("#5B6B80");
        public static readonly Color ObsEmerald = MenuStyle071.Hex("#14532D");
        public static readonly Color ObsAmber = MenuStyle071.Hex("#78350F");
        public static readonly Color ObsCoral = MenuStyle071.Hex("#881337");
        public static readonly Color ObsIce = MenuStyle071.Hex("#36537E");
        public static readonly Color Sea = ObsIce;
        public static readonly Color Card = ObsCard;

        public bool AnnualReportsOpen = false;
        public int AnnualReportYear = 0;
        public bool ChartsOpen = false;
        public string ChartsRange = "30d";
        public bool TechOpen = false;
        public string TechNote = "";
        public bool FairsOpen = false;
        public string SelectedFairId = "";
        public string FairsNote = "";
        public bool DatacenterOpen = false;
        public bool RacksOpen = false;
        public string SelectedRackId = "";
        public bool VpsOpen = false;
        public bool BoardV2Open = false;
        public bool MarketingOpen = false;
        public bool InfrastructureOpen = false;
        public bool ManagedOpen = false;
        public bool ManagedCustomers = false;
        public bool SubscriberOpen = false;
        public bool PrepaidOpen = false;
        public bool StudioOpen = false;
        public Dictionary<string, object> StudioDraft = new Dictionary<string, object>();
        public string StudioNote = "";
        public string PortfolioTab = "booking";
        public string SubscriberNote = "";
        public bool MaintenanceOpen = false;
        public string MaintenanceNote = "";
        public bool PolicyPicker = false;
        public int MilestonePreview = 0;
        public HybridPlanner Planner = new HybridPlanner();
        public string TargetDesk = "";
        public bool LoansOpen = false;
        public string LockedRoute = "";
        public int Category = 0;
        public string Message = "";
        public bool InventoryActive = false;
        public string InventoryId = "";
        public int InventoryScroll = 0;
        public string InventoryNote = "";
        public bool StockOpen = false;
        public string StockKind = "pc";
        public int StockTier = 0;
        public string UpgradeFeedback = "";

        private static readonly string[] Fittable = { "pc", "monitor", "headset", "lamp" };

        private static readonly (string Num, string Tr, string En)[] DeptShort =
        {
            ("01", "İŞLER", "JOBS"),
            ("02", "ALTYAPI", "INFRA"),
            ("03", "PAZAR", "MARKET"),
            ("04", "EKİP", "TEAM"),
            ("05", "FİNANS", "FINANCE"),
        };

        private static readonly (string Label, string Id, (string Route, string Label, string BtnId)[] Tabs)[] Departments =
        {
            ("İşler & Ürün", "Tab0", new[]
            {
                ("jobs", "Sözleşmeler", "ContractsTab"),
                ("studio", "Ürün Stüdyosu", "OpenProductStudio"),
                ("subscribers", "Aboneler & Peşin", "SaaSOpenSubscribers"),
            }),
            ("Altyapı & Bulut", "TabInfra", new[]
            {
                ("datacenter", "Sistem & Rack", "OpenDatacenter"),
                ("vps", "VPS & DB", "OpenVpsPanel"),
            }),
            ("Pazar & Büyüme", "TabMarket", new[]
            {
                ("marketing", "Pazarlama & Fuar", "OpenMarketing"),
                ("tech", "Teknoloji & Hedefler", "OpenTechEvolution"),
            }),
            ("Personel & Ofis", "Tab3", new[]
            {
                ("team", "Ekip & Politika", "TeamTab"),
                ("shop", "Depo", "OpenShop"),
            }),
            ("Finans", "Tab1", new[]
            {
                ("finance", "Finansal Sağlık", "FinanceHealthTab"),
                ("loans", "Banka Kredisi", "OpenLoansBtn"),
                ("charts", "Grafik & Bilanço", "OpenChartsBtn"),
            }),
        };

        public string SelectedRoute(Menu080 sc)
        {
            if (!string.IsNullOrEmpty(LockedRoute)) return LockedRoute;
            switch (sc.Area)
            {
                case 1:
                    if (AnnualReportsOpen || ChartsOpen) return "charts";
                    return LoansOpen ? "loans" : "finance";
                case 2:
                    return MaintenanceOpen ? "datacenter" : "shop";
                case 3:
                case 5:
                    return "team";
                case 4:
                    return "tech";
            }
            if (VpsOpen || ManagedOpen) return "vps";
            if (RacksOpen || InfrastructureOpen) return "datacenter";
            if (SubscriberOpen || PrepaidOpen) return "subscribers";
            if (StudioOpen) return "studio";
            if (FairsOpen || MarketingOpen) return "marketing";
            if (TechOpen) return "tech";
            return "jobs";
        }

        private static string CanonicalRoute(string route) => route switch
        {
            "prepaid" => "subscribers",
            "racks" => "datacenter",
            "maintenance" => "datacenter",
            "resilience" => "datacenter",
            "managed" => "vps",
            "fairs" => "marketing",
            "milestones" => "tech",
            "policies" => "team",
            "annual" => "charts",
            _ => route,
        };

        public int DepartmentFor(string route)
        {
            var key = CanonicalRoute(route);
            for (var i = 0; i < Departments.Length; i++)
            {
                foreach (var tab in Departments[i].Tabs)
                    if (tab.Route == key) return i;
            }
            return 0;
        }

        private bool IsAvailable(Menu080 sc, string route) => route switch
        {
            "studio" or "subscribers" or "prepaid" or "racks" or "vps" or "managed" or "marketing" or "fairs" or "tech" => sc.Sim.Phase == 8 && sc.Sim.Product,
            "datacenter" => sc.Sim.Phase >= 8 && sc.Sim.Product,
            "policies" => sc.Sim.Phase >= 8,
            "maintenance" or "loans" or "charts" or "annual" => sc.Sim.Phase <= 9,
            _ => true,
        };

        private List<(string Route, string Label, bool Active)> SubViewItems(Menu080 sc, string selected)
        {
            var s = sc.Sim;
            var items = new List<(string, string, bool)>();
            switch (selected)
            {
                case "subscribers":
                    if (s.Phase == 8 && s.Product)
                    {
                        items.Add(("subscribers", sc.Tx("Aboneler", "Subscribers"), SubscriberOpen && !PrepaidOpen));
                        items.Add(("prepaid", sc.Tx("Peşin", "Prepaid"), PrepaidOpen));
                    }
                    break;
                case "datacenter":
                    if (s.Phase == 8 && s.Product)
                    {
                        items.Add(("datacenter", sc.Tx("Sistem Odası", "Server Room"), sc.Area == 0 && InfrastructureOpen && !RacksOpen && !VpsOpen));
                        items.Add(("racks", sc.Tx("Rack", "Racks"), sc.Area == 0 && RacksOpen));
                        items.Add(("maintenance", sc.Tx("Bakım", "Maint."), sc.Area == 2 && MaintenanceOpen));
                    }
                    break;
                case "vps":
                    if (s.Phase == 8 && s.Product)
                    {
                        items.Add(("vps", "VPS", sc.Area == 0 && VpsOpen));
                        items.Add(("managed", sc.Tx("Yönetilen DB", "Managed DB"), sc.Area == 0 && ManagedOpen));
                    }
                    break;
                case "marketing":
                    if (s.Phase == 8 && s.Product)
                    {
                        items.Add(("marketing", sc.Tx("Pazarlama", "Marketing"), sc.Area == 0 && MarketingOpen));
                        items.Add(("fairs", sc.Tx("Fuarlar", "Fairs"), sc.Area == 0 && FairsOpen));
                    }
                    break;
                case "tech":
                    if (s.Phase == 8 && s.Product)
                    {
                        items.Add(("tech", sc.Tx("Teknoloji", "Tech"), sc.Area == 0 && TechOpen));
                        items.Add(("milestones", sc.Tx("Hedefler", "Goals"), sc.Area == 4));
                    }
                    break;
                case "team":
                    if (s.Phase >= 8)
                    {
                        items.Add(("team", sc.Tx("Kadro", "Roster"), sc.Area == 3));
                        items.Add(("policies", sc.Tx("Politikalar", "Policies"), sc.Area == 5));
                    }
                    break;
                case "charts":
                    if (s.Phase <= 9)
                    {
                        items.Add(("charts", sc.Tx("Trend", "Trend"), sc.Area == 1 && ChartsOpen));
                        items.Add(("annual", sc.Tx("Bilanço", "Reports"), sc.Area == 1 && AnnualReportsOpen));
                    }
                    break;
            }
            return items;
        }

        public bool Back(Menu080 sc)
        {
            if (BoardV2Open) { ToggleBoardV2(sc, false); return true; }
            if (StockOpen) { StockOpen = false; sc.Refresh(); return true; }
            if (!string.IsNullOrEmpty(TargetDesk)) { TargetDesk = ""; sc.Refresh(); return true; }
            if (Category == 3 && sc.Area == 3) { ShowGroup(sc, 2); return true; }
            if (PolicyPicker && sc.Area == 5) { PolicyPicker = false; sc.Refresh(); return true; }
            if (AnnualReportsOpen) { CloseAnnualReports(sc); return true; }
            if (ChartsOpen) { CloseCharts(sc); return true; }
            if (LoansOpen) { LoansOpen = false; sc.Refresh(); return true; }
            if (MaintenanceOpen) { MaintenanceOpen = false; sc.Refresh(); return true; }
            if (InventoryActive) { InventoryActive = false; sc.Refresh(); return true; }
            return false;
        }

        public void OpenRoute(Menu080 sc, string route)
        {
            LockedRoute = "";
            if (!IsAvailable(sc, route))
            {
                LockedRoute = CanonicalRoute(route);
                sc.Section(0);
                return;
            }
            switch (route)
            {
                case "jobs": SwitchTab(sc, 0); break;
                case "studio": OpenProductStudio(sc); break;
                case "subscribers": OpenSubscribers(sc); break;
                case "prepaid": OpenPrepaid(sc); break;
                case "datacenter":
                    if (sc.Sim.Phase == 8) OpenDatacenter(sc);
                    else OpenInfrastructure(sc);
                    break;
                case "resilience": OpenInfrastructure(sc); break;
                case "racks": OpenRacks(sc); break;
                case "vps": OpenVps(sc); break;
                case "managed": OpenManaged(sc); break;
                case "maintenance": OpenMaintenance(sc); break;
                case "marketing": OpenMarketing(sc); break;
                case "fairs": OpenFairs(sc); break;
                case "tech": OpenTech(sc); break;
                case "milestones": OpenMilestones(sc); break;
                case "team": SwitchTab(sc, 3); break;
                case "policies": OpenPolicies(sc); break;
                case "shop": ResetInventory(); SwitchTab(sc, 2); break;
                case "finance": SwitchTab(sc, 1); break;
                case "loans":
                    AnnualReportsOpen = false;
                    ChartsOpen = false;
                    LoansOpen = true;
                    sc.Section(1);
                    break;
                case "charts": OpenCharts(sc); break;
                case "annual": OpenAnnualReports(sc); break;
            }
        }

        public void OpenDepartment(Menu080 sc, int index)
        {
            var clamped = Mathf.Clamp(index, 0, Departments.Length - 1);
            OpenRoute(sc, Departments[clamped].Tabs[0].Route);
        }

        public void CycleSection(Menu080 sc, int delta = 1)
        {
            var cur = DepartmentFor(SelectedRoute(sc));
            var next = ((cur + delta) % Departments.Length + Departments.Length) % Departments.Length;
            OpenDepartment(sc, next);
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color fill, Color border)
        {
            var rt = UiHelpers.CreatePanel(name, parent, fill);
            MenuStyle071.Place(rt, x, y, w, h);
            if (border.a > 0f)
            {
                var outline = rt.gameObject.AddComponent<Outline>();
                outline.effectColor = border;
                outline.effectDistance = new Vector2(1f, -1f);
            }
            return rt;
        }

        private static void Hairline(Transform parent, float x, float y, float w, float h, Color? color = null)
        {
            var rt = UiHelpers.CreatePanel("Hairline", parent, color ?? ObsHairline);
            rt.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(rt, x, y, w, h);
        }

        public TextMeshProUGUI BoardLine(Menu080 sc, Transform p, string id, string t, float x, float y, float w, float h, int sizePx, Color color)
        {
            var line = sc.Put(t, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), Mathf.RoundToInt(h), sizePx, color, p);
            line.name = id;
            line.overflowMode = TextOverflowModes.Ellipsis;
            line.enableAutoSizing = true;
            line.fontSizeMin = Mathf.Min(13, sizePx);
            line.fontSizeMax = sizePx;
            return line;
        }

        public void Draw(Menu080 sc)
        {
            var s = sc.Sim;
            var selected = SelectedRoute(sc);
            var active = DepartmentFor(selected);
            var rawCounts = NotificationCenter.Counts(NotificationCenter.Collect(sc));
            var counts = new Dictionary<string, int>();
            foreach (var kv in rawCounts)
            {
                var ck = CanonicalRoute(kv.Key);
                counts[ck] = (counts.TryGetValue(ck, out var cur) ? cur : 0) + kv.Value;
            }

            var bg = UiHelpers.CreatePanel("ManagementScrim", sc.Paper, ObsScrim);
            MenuStyle071.Place(bg, 0, 0, 1280, 720);
            var frame = Box(sc.Paper, "ManagementWindow", 14, 12, 1252, 696, ObsSheet, ObsHairlineStrong);

            var side = Box(frame, "Departments", 0, 0, 1252, 48, ObsHead, ObsHeadLip);
            BoardLine(sc, side, "CompanyName", s.Founder.GetString("company", "SaaSGame"), 46, 11, 144, 26, 14, ObsOnHead);
            Hairline(side, 196, 10, 1, 28, new Color(1f, 1f, 1f, 0.19f));
            var en = DisplayText.Locale == "en";
            for (var i = 0; i < Departments.Length; i++)
            {
                var idx = i;
                var caption = $"{DeptShort[i].Num} {(en ? DeptShort[i].En : DeptShort[i].Tr)}";
                var isAct = i == active;
                var b = sc.Btn(Departments[i].Id, caption, () => OpenDepartment(sc, idx), 204 + 166 * i, 0, 162, 47, isAct, side);
                var img = b.GetComponent<Image>();
                if (img != null) img.color = isAct ? MenuStyle071.Hex("#273E61") : Color.clear;
                var lbl = b.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.color = isAct ? ObsOnHead : MenuStyle071.Hex("#CBD5E1");
                    lbl.fontSize = 13;
                }
            }
            Hairline(side, 1036, 10, 1, 28, new Color(1f, 1f, 1f, 0.19f));
            if (s.Phase > 8)
            {
                var info = sc.BridgeStageCopy();
                var clk = BoardLine(sc, side, "ClockSummary", info.title, 1046, 11, 192, 26, 12, MenuStyle071.Hex("#CBD5E1"));
                clk.alignment = TextAlignmentOptions.Right;
            }
            else
            {
                var minVal = Mathf.FloorToInt((float)s.Office.GetDouble("minute", 540.0));
                var t = ((minVal % 1440) + 1440) % 1440;
                var today = s.Office.GetInt("day", 1) + Mathf.FloorToInt(minVal / 1440f);
                string[] dows = en
                    ? new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }
                    : new[] { "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz" };
                var dow = dows[((today - 1) % 7 + 7) % 7];
                var clkTxt = string.Format(sc.Tx("Gün {0} · {1} {2:D2}:{3:D2}", "Day {0} · {1} {2:D2}:{3:D2}"), today, dow, t / 60, t % 60);
                var clk = BoardLine(sc, side, "ClockSummary", clkTxt, 1046, 11, 192, 26, 12, MenuStyle071.Hex("#CBD5E1"));
                clk.alignment = TextAlignmentOptions.Right;
            }

            var header = Box(frame, "ManagementHeader", 0, 48, 1252, 72, ObsHeader, Color.clear);
            var dept = Departments[active];
            BoardLine(sc, header, "DepartmentTitle", $"{DeptShort[active].Num}  ·  {DisplayText.L(dept.Label)}", 22, 6, 420, 26, 16, ObsText);
            var tabHint = BoardLine(sc, header, "TabHint", sc.Tx("Tab · Sekme değiştir", "Tab · Switch section"), 492, 8, 250, 22, 11, ObsSubtle);
            tabHint.alignment = TextAlignmentOptions.Center;
            var cashLbl = BoardLine(sc, header, "CompanyCash", $"{DisplayText.L("Kasa")}  ${s.Cash}", 810, 6, 214, 26, 14, ObsEmerald);
            cashLbl.alignment = TextAlignmentOptions.Right;
            sc.Btn("Close", sc.Tx("✕ Sahneye Dön   Esc", "✕ Back   Esc"), () => sc.Nav("play"), 1040, 4, 192, 28, false, header);
            Hairline(header, 16, 36, 1220, 1);

            var strip = new GameObject("DepartmentTabs", typeof(RectTransform)).GetComponent<RectTransform>();
            strip.SetParent(header, false);
            MenuStyle071.Place(strip, 16, 38, 1220, 33);
            var tabW = Mathf.FloorToInt((1220f - 4f * (dept.Tabs.Length - 1)) / dept.Tabs.Length);
            for (var i = 0; i < dept.Tabs.Length; i++)
            {
                var tab = dept.Tabs[i];
                var isAct = selected == tab.Route;
                var b = sc.Btn(tab.BtnId, DisplayText.L(tab.Label), () => OpenRoute(sc, tab.Route), i * (tabW + 4), 0, tabW, 33, isAct, strip);
                var img = b.GetComponent<Image>();
                if (img != null) img.color = isAct ? ObsCard : Color.clear;
                var lbl = b.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.color = isAct ? ObsText : ObsMuted;
                    lbl.fontSize = 13;
                }
            }
            Hairline(header, 0, 71, 1252, 1);

            var outer = Box(frame, "ManagementContent", 0, 120, 1252, 576, MenuStyle071.Hex("#D8E0EA"), Color.clear);
            var canvasX = 16;
            var canvasW = 1220;
            if (s.Phase > 8)
            {
                canvasX = 152;
                canvasW = 948;
                BoardLine(sc, outer, "IndexWatermark", DeptShort[active].Num, 22, 22, 108, 52, 40, new Color(0.12f, 0.16f, 0.23f, 0.13f));
                Hairline(outer, 24, 78, 36, 1, ObsHairlineStrong);
                var info = sc.BridgeStageCopy();
                var bs = sc.Put(info.title, 22, 94, 112, 56, 12, ObsText, outer);
                bs.name = "BridgeStage";
                bs.textWrappingMode = TextWrappingModes.Normal;
                var bgLbl = sc.Put(info.goal, 22, 158, 112, 96, 11, ObsMuted, outer);
                bgLbl.name = "BridgeGoal";
                bgLbl.textWrappingMode = TextWrappingModes.Normal;
                Hairline(outer, 151, 0, 1, 576);
                Hairline(outer, 1100, 0, 1, 576);
            }

            var main = Box(outer, "EditorialCanvas", canvasX, 0, canvasW, 576, Color.clear, Color.clear);
            var subItems = SubViewItems(sc, selected);
            if (subItems.Count > 0)
            {
                var swW = 302;
                var swX = s.Phase <= 8 ? canvasX + canvasW - swW - 2 : canvasX + 12;
                var sw = Box(outer, "SubViewSwitch", swX, 8, swW, 28, ObsInset, ObsHairlineStrong);
                var btnW = Mathf.FloorToInt((swW - 6f - 2f * (subItems.Count - 1)) / subItems.Count);
                for (var i = 0; i < subItems.Count; i++)
                {
                    var si = subItems[i];
                    var sb = sc.Btn("SubView_" + si.Route, si.Label, () => OpenRoute(sc, si.Route), 3 + i * (btnW + 2), 2, btnW, 24, si.Active, sw);
                    var img = sb.GetComponent<Image>();
                    if (img != null) img.color = si.Active ? ObsHead : Color.clear;
                    var lbl = sb.GetComponentInChildren<TextMeshProUGUI>();
                    if (lbl != null)
                    {
                        lbl.color = si.Active ? ObsOnHead : ObsMuted;
                        lbl.fontSize = 12;
                    }
                }
            }

            if (!string.IsNullOrEmpty(LockedRoute))
            {
                var msgKey = s.Phase < 8 ? "Bu bölüm ürün canlıya geçtiğinde kullanılabilir." : "Bu bölüm canlı ofis döneminde kullanılabilir.";
                var l = sc.Put(DisplayText.L(msgKey), 40, 224, 861, 44, 21, ObsText, main);
                l.alignment = TextAlignmentOptions.Center;
                sc.Btn("ReturnToContracts", DisplayText.L("İşlere dön"), () => SwitchTab(sc, 0), 375, 290, 190, 46, true, main);
                return;
            }

            if (s.Phase > 8 && (selected == "jobs" || selected == "team" || selected == "shop" || selected == "finance") && !(sc.Area == 2 && InventoryActive) && !(sc.Area == 3 && Category == 3))
            {
                sc.LegacyDepartment(main);
                return;
            }

            if (sc.Area == 0 && s.Phase == 8 && s.Product)
            {
                if (TechOpen) { TechEvolutionPanel.Draw(sc, main); return; }
                if (FairsOpen) { FairsPanel.Draw(sc, main); return; }
                if (StudioOpen) { ProductStudioPanel.Draw(sc, main); return; }
                if (MarketingOpen) { MarketingPanel.Draw(sc, main); return; }
            }
            if (sc.Area == 5) { PoliciesPanel.Draw(sc, main, PolicyPicker); return; }
            if (sc.Area == 4) { MilestonesPanel.Draw(sc, main, MilestonePreview); return; }
            if (sc.Area == 0 && s.Phase >= 8 && s.Product && InfrastructureOpen)
            {
                if (VpsOpen && s.Phase == 8) VpsPanel.Draw(sc, main);
                else if (RacksOpen && DatacenterOpen && s.Phase == 8) RackPanel.Draw(sc, main);
                else if (DatacenterOpen && s.Phase == 8) DatacenterPanel.Draw(sc, main);
                else ResiliencePanel.Draw(sc, main);
                return;
            }
            if (sc.Area == 0 && s.Phase == 8 && s.Product)
            {
                if (ManagedOpen) { ManagedServicesPanel.Draw(sc, main); return; }
                if (PrepaidOpen) { PrepaidPanel.Draw(sc, main); return; }
                if (SubscriberOpen) { SubscriberPanel.Draw(sc, main); return; }
            }
            if (sc.Area == 2 && MaintenanceOpen) { MaintenancePanel.Draw(sc, main); return; }
            if (sc.Area == 1 && AnnualReportsOpen) { AnnualReportPanel.DrawHistory(sc, main, this); return; }
            if (sc.Area == 1 && ChartsOpen) { ChartsPanel.Draw(sc, main, this); return; }

            string[] titles = { sc.Tx("İşler", "Jobs"), DisplayText.L(LoansOpen ? "Banka Kredisi" : "Finansal Sağlık"), sc.Tx("Mağaza", "Shop"), sc.Tx("Personel", "Staff") };
            if (sc.Area >= 0 && sc.Area < titles.Length) sc.Put(titles[sc.Area], 28, 19, 395, 40, 24, ObsText, main);

            switch (sc.Area)
            {
                case 0: Jobs(sc, main); break;
                case 1: FinanceCalendar(sc, main); break;
                case 2: Shop(sc, main); break;
                case 3: Staff(sc, main); break;
            }
        }

        private void ClearSubFlags()
        {
            TechOpen = false;
            FairsOpen = false;
            StudioOpen = false;
            MarketingOpen = false;
            BoardV2Open = false;
            VpsOpen = false;
            RacksOpen = false;
            DatacenterOpen = false;
            InfrastructureOpen = false;
            ManagedOpen = false;
            PrepaidOpen = false;
            SubscriberOpen = false;
            SubscriberNote = "";
        }

        public void OpenPolicies(Menu080 sc) { PolicyPicker = false; SwitchTab(sc, 5); }
        public void OpenMilestones(Menu080 sc) { MilestonePreview = 0; SwitchTab(sc, 4); }
        public void PreviewMilestone(Menu080 sc, int tier) { MilestonePreview = tier; sc.Refresh(); }

        private string AvailableMilestoneRoute(Menu080 sc, string route)
        {
            if ((route == "subscribers" || route == "managed") && (!sc.Sim.Product || sc.Sim.Phase != 8)) return "jobs";
            if (route == "infrastructure" && (!sc.Sim.Product || sc.Sim.Phase < 8)) return "jobs";
            return route;
        }

        public string MilestoneDestination(Menu080 sc, string route) => DisplayText.L(AvailableMilestoneRoute(sc, route) switch
        {
            "team" => "Personel",
            "shop" => "Mağaza",
            "finance" => "Finans",
            "goals" => "Şirket hedefleri",
            "subscribers" => "Aboneler",
            "managed" => "Hizmetler ve SLA",
            "infrastructure" => "Altyapı",
            _ => "İşler",
        });

        public void OpenMilestoneRoute(Menu080 sc, string route)
        {
            switch (AvailableMilestoneRoute(sc, route))
            {
                case "subscribers": OpenSubscribers(sc); break;
                case "managed": OpenManaged(sc); break;
                case "infrastructure": OpenInfrastructure(sc); break;
                case "finance": SwitchTab(sc, 1); break;
                case "team": Category = 0; SwitchTab(sc, 3); break;
                case "shop": ResetInventory(); SwitchTab(sc, 2); break;
                case "goals": OpenMilestones(sc); break;
                default: SwitchTab(sc, 0); break;
            }
        }

        public void OpenTech(Menu080 sc) { ClearSubFlags(); TechOpen = sc.Sim.Product && sc.Sim.Phase == 8; TechNote = ""; sc.Section(0); }
        public void OpenFairs(Menu080 sc) { ClearSubFlags(); FairsOpen = sc.Sim.Product && sc.Sim.Phase == 8; FairsNote = ""; sc.Section(0); }

        public void OpenRacks(Menu080 sc, string rackId = "")
        {
            if (!sc.Sim.Product || sc.Sim.Phase != 8) return;
            ClearSubFlags();
            DatacenterOpen = true;
            RacksOpen = true;
            InfrastructureOpen = true;
            if (!string.IsNullOrEmpty(rackId)) SelectedRackId = rackId;
            sc.Section(0);
        }

        public void OpenVps(Menu080 sc)
        {
            if (!sc.Sim.Product || sc.Sim.Phase != 8) return;
            ClearSubFlags();
            VpsOpen = true;
            InfrastructureOpen = true;
            sc.Section(0);
        }

        public void OpenDatacenter(Menu080 sc)
        {
            if (!sc.Sim.Product || sc.Sim.Phase != 8) return;
            ClearSubFlags();
            DatacenterOpen = true;
            InfrastructureOpen = true;
            sc.Section(0);
        }

        public void OpenProductStudio(Menu080 sc)
        {
            ClearSubFlags();
            StudioOpen = sc.Sim.Product && sc.Sim.Phase == 8;
            StudioDraft = new Dictionary<string, object>();
            StudioNote = "";
            sc.Section(0);
        }

        public void OpenMarketing(Menu080 sc) { ClearSubFlags(); MarketingOpen = sc.Sim.Product && sc.Sim.Phase == 8; sc.Section(0); }
        public void OpenInfrastructure(Menu080 sc) { ClearSubFlags(); InfrastructureOpen = sc.Sim.Product && sc.Sim.Phase >= 8; sc.Section(0); }
        public void OpenManaged(Menu080 sc) { ClearSubFlags(); ManagedOpen = sc.Sim.Product && sc.Sim.Phase == 8; ManagedCustomers = false; sc.Section(0); }
        public void OpenPrepaid(Menu080 sc) { ClearSubFlags(); PrepaidOpen = sc.Sim.Product && sc.Sim.Phase == 8; sc.Section(0); }

        public void OpenSubscribers(Menu080 sc, string productId = "")
        {
            ClearSubFlags();
            PortfolioTab = string.IsNullOrEmpty(productId) ? sc.Sim.SelectedProduct() : productId;
            SubscriberOpen = sc.Sim.Product && sc.Sim.Phase == 8;
            sc.Section(0);
        }

        public void CloseSubscribers(Menu080 sc) { ClearSubFlags(); sc.Section(0); }

        public void SwitchTab(Menu080 sc, int tab)
        {
            LockedRoute = "";
            LoansOpen = false;
            MaintenanceOpen = false;
            AnnualReportsOpen = false;
            ChartsOpen = false;
            ClearSubFlags();
            if (Category == 3) Category = 2;
            TargetDesk = "";
            sc.Section(tab);
        }

        public void OpenHybrid(Menu080 sc, string deskId = "", string workerId = "")
        {
            Planner.Open(sc, deskId, workerId);
            Category = 3;
            sc.Section(3);
        }

        public void OpenAnnualReports(Menu080 sc, int year = 0)
        {
            LoansOpen = false;
            ChartsOpen = false;
            AnnualReportsOpen = true;
            var pending = AnnualReport.PendingYear(sc.Sim.State);
            if (pending > 0)
            {
                if (year == 0) year = pending;
                if (year == pending) AnnualReport.DismissCard(sc.Sim.State);
            }
            if (year > 0) AnnualReportYear = year;
            sc.Section(1);
        }

        public void CloseAnnualReports(Menu080 sc) { AnnualReportsOpen = false; sc.Section(1); }
        public void SelectAnnualReportYear(Menu080 sc, int year) { AnnualReportYear = year; sc.Refresh(); }
        public void OpenCharts(Menu080 sc) { LoansOpen = false; AnnualReportsOpen = false; ChartsOpen = true; sc.Section(1); }
        public void CloseCharts(Menu080 sc) { ChartsOpen = false; sc.Section(1); }

        public void SetChartsRange(Menu080 sc, string rangeId)
        {
            if (rangeId == "15d" || rangeId == "30d" || rangeId == "all") ChartsRange = rangeId;
            sc.Refresh();
        }

        public void FinanceCalendar(Menu080 sc, Transform p)
        {
            var s = sc.Sim;
            var data = CalendarLedger.Summary(s.State);
            var quote = OfficeClock.OvertimeQuote(s.State);
            if (quote.GetBool("available", false) && !LoansOpen)
            {
                var qName = quote.GetString("kind", "") == "weekend" ? sc.Tx("Hafta sonu mesaisi", "Weekend overtime") : sc.Tx("Mesai uzatması · 20:00’a kadar", "Shift extension · until 20:00");
                BoardLine(sc, p, "OvertimePeriod", qName, 424, 6, 233, 25, 16, MenuStyle071.Ink);
                BoardLine(sc, p, "OvertimeQuote", sc.OfficeHudRef.OvertimeText(sc, quote), 424, 31, 233, 26, 15, MenuStyle071.Gold);
                sc.Btn("ReviewOvertime", sc.Tx("Fazla mesaiyi incele", "Review overtime"), () => sc.OfficeAction("overtime"), 667, 12, 231, 48, false, p);
            }

            var scrollGo = new GameObject("FinanceLedgerScroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(p, false);
            MenuStyle071.Place(scrollGo.GetComponent<RectTransform>(), 28, 74, 884, 481);
            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.horizontal = false;
            var rows = new GameObject("Rows", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            rows.transform.SetParent(scrollGo.transform, false);
            rows.GetComponent<VerticalLayoutGroup>().spacing = 6f;
            rows.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = rows.GetComponent<RectTransform>();

            if (LoansOpen) { LoanPanel.Draw(sc, rows.transform); return; }
            FinancePanel.Draw(sc, rows.transform);

            var summary = UiHelpers.CreatePanel("CalendarSummary", rows.transform, Card);
            var metrics = new[]
            {
                (sc.Tx("Aylık sabit gider", "Monthly fixed cost"), $"${data.GetInt("fixed_monthly", 0)}"),
                (sc.Tx("Fazla mesai primi · toplam", "Overtime premium · total"), $"${data.GetInt("overtime_total", 0)}"),
                (sc.Tx("Ödenmemiş takvim borcu", "Unpaid calendar debt"), $"${data.GetInt("debt", 0)}"),
            };
            for (var i = 0; i < 3; i++)
            {
                sc.Put(metrics[i].Item1, 16 + 289 * i, 12, 275, 25, 16, MenuStyle071.Muted, summary);
                sc.Put(metrics[i].Item2, 16 + 289 * i, 39, 275, 33, 24, i == 2 && data.GetInt("debt", 0) > 0 ? MenuStyle071.Gold : MenuStyle071.Ink, summary);
            }
            sc.Finance(rows.transform);
            sc.Row(rows.transform, sc.Tx("Sözleşmeli günlük bordro", "Contracted daily payroll"), $"${s.DailyWages()}");
            if (s.Office.GetInt("wages_due", 0) > 0) sc.Row(rows.transform, sc.Tx("Ödenmemiş ücret", "Unpaid wages"), $"${s.Office.GetInt("wages_due", 0)}");
        }

        public void PeriodCard(Menu080 sc, Transform p, bool flow)
        {
            var data = ProductJourney.Period(sc.Sim.State);
            var panel = UiHelpers.CreatePanel("PeriodSummary", p, Card);
            if (!flow) MenuStyle071.Place(panel, 28, sc.Sim.Phase == 9 ? 149 : 317, 884, 143);
            else panel.sizeDelta = new Vector2(0, 143);
            BoardLine(sc, panel, "PeriodTitle", sc.Tx("Dönem Geçiş Özeti", "Period summary"), 16, 8, 846, 29, 21, MenuStyle071.Ink);
            (string id, string label, string val)[] metrics =
            {
                ("PeriodCash", sc.Tx("Devreden kasa", "Cash carried forward"), $"${data.GetInt("cash", 0)}"),
                ("PeriodStaff", sc.Tx("Aktif çalışan", "Active staff"), data.GetInt("staff", 0).ToString()),
                ("PeriodWages", sc.Tx("Ödenmemiş maaş", "Unpaid wages"), $"${data.GetInt("wages_due", 0)}"),
                ("PeriodCalendar", sc.Tx("Takvim borcu", "Calendar debt"), $"${data.GetInt("calendar_due", 0)}"),
            };
            for (var i = 0; i < metrics.Length; i++)
            {
                var px = 16 + i * 214;
                BoardLine(sc, panel, metrics[i].id + "Label", metrics[i].label, px, 44, 201, 22, 14, MenuStyle071.Muted);
                BoardLine(sc, panel, metrics[i].id, metrics[i].val, px, 65, 201, 29, 21, i == 0 ? MenuStyle071.Lime : MenuStyle071.Ink);
            }
            var ver = data.GetString("version", "");
            BoardLine(sc, panel, "PeriodPortfolio",
                string.Format(sc.Tx("Ürün {0} ({1}/6)  ·  Güven {2}  ·  Abone / kapasite {3} / {4}", "Product {0} ({1}/6)  ·  Trust {2}  ·  Subscribers / capacity {3} / {4}"),
                    string.IsNullOrEmpty(ver) ? "—" : ver, data.GetInt("feature", 0), data.GetInt("trust", 0), data.GetInt("occupancy", 0), data.GetInt("capacity", 0)),
                16, 94, 850, 22, 15, MenuStyle071.Ink);
            BoardLine(sc, panel, "PeriodDecision", sc.Tx("Sıradaki karar: ", "Next decision: ") + ProductJourney.DecisionText(sc.Sim.State, DisplayText.Locale), 16, 118, 850, 22, 15, Sea);
        }

        public void Jobs(Menu080 sc, Transform p)
        {
            var s = sc.Sim;
            var ready = s.Founder.Count == 0 || !string.IsNullOrEmpty(sc.UsableDesk("")) || sc.HasProjectStaff();
            if (BoardV2Open && string.IsNullOrEmpty(s.Office.GetString("job", "")) && s.Office.GetDouble("minute", 540.0) < OfficeClock.CloseFor(s.State) && ContractBoard.UnlockedV2(s.State))
            {
                BoardV2View(sc, p, ready);
                return;
            }
            if (s.Phase == 8 && s.Office.GetDouble("minute", 540.0) >= OfficeClock.CloseFor(s.State)) PeriodCard(sc, p, false);
            if (s.Phase == 4 || s.Phase == 7) { sc.OfficeHudRef.NightPanel(sc, p, 28, 97, 884); return; }
            if (string.IsNullOrEmpty(s.Office.GetString("job", "")) && s.Office.GetDouble("minute", 540.0) < OfficeClock.CloseFor(s.State) && ContractBoard.Unlocked(s.State))
            {
                DailyJobs(sc, p, ready);
                return;
            }
            var (_, _, actions) = sc.OfficeHudRef.Decisions(sc);
            if (actions.Count == 0 && s.Phase == 0)
            {
                BoardLine(sc, p, "StarterSub", sc.Tx("Müşteri teklifleri  /  Ödeme teslimatta yapılır.", "Client offers  /  Paid on delivery."), 28, 72, 620, 24, 15, MenuStyle071.Muted);
                var offers = new[]
                {
                    (name: sc.Tx("Mahalle sitesi", "Neighborhood site"), fee: 480, hours: 3, cancel: 96, due: sc.Tx("Teslim: 4 Ocak 2027 18:00 · Gecikme: −5 güven", "Due: Jan 4, 2027 18:00 · Late: −5 trust"), job: "client"),
                    (name: sc.Tx("Klinik randevu uygulaması", "Clinic booking app"), fee: 720, hours: 4, cancel: 144, due: sc.Tx("Teslim: 5 Ocak 2027 18:00 · Gecikme: −5 güven", "Due: Jan 5, 2027 18:00 · Late: −5 trust"), job: "custom"),
                };
                for (int i = 0; i < offers.Length; i++)
                {
                    var o = offers[i];
                    var card = Box(p, $"StarterOffer{i}", 28 + i * 448, 114, 424, 210, Card, ObsHairline);
                    BoardLine(sc, card, $"OfferTitle{i}", o.name, 20, 18, 384, 30, 21, MenuStyle071.Ink);
                    BoardLine(sc, card, $"OfferFee{i}", $"${o.fee}", 20, 58, 120, 38, 28, MenuStyle071.Lime);
                    BoardLine(sc, card, $"OfferHours{i}", string.Format(sc.Tx("{0} saat çalışma", "{0} h work"), o.hours), 160, 68, 220, 24, 15, Sea);
                    BoardLine(sc, card, $"OfferCancel{i}", string.Format(sc.Tx("İptal bedeli  ${0}", "Cancel fee  ${0}"), o.cancel), 20, 106, 360, 22, 13, MenuStyle071.Muted);
                    BoardLine(sc, card, $"OfferDue{i}", o.due, 20, 128, 384, 22, 13, MenuStyle071.Gold);
                    var accept = sc.Btn($"AcceptOffer{i}", sc.Tx("İşi al", "Accept job"), () => { sc.Order(o.job); sc.Nav("play"); }, 20, 158, 384, 38, ready && i == 0, card);
                    accept.interactable = ready;
                }
                BoardLine(sc, p, "CancelNote", sc.Tx("İptal bedeli karşılanamazsa kalan nakit ve 5 güven puanı kesilir.", "If the cancel fee cannot be covered, remaining cash and 5 trust are deducted."), 28, 342, 760, 24, 13, MenuStyle071.Muted);
                if (!ready)
                    BoardLine(sc, p, "NeedDeskNote", sc.Tx("Kurucu için boş bir istasyon gerekiyor.", "The founder needs a free workstation."), 28, 398, 460, 28, 16, MenuStyle071.Gold);
                sc.Btn("GoToShop", sc.Tx("Mağazaya git", "Go to shop"), () => SwitchTab(sc, 2), 520, 390, 280, 44, true, p);
                return;
            }
            for (var i = 0; i < actions.Count; i++)
            {
                var a = actions[i];
                var b = sc.Btn(a.Id, a.Label, a.Callback, 28 + (i % 2) * 448, 205 + (i / 2) * 66, 432, 53, i == 0 && !a.Disabled, p);
                b.interactable = !a.Disabled;
            }
        }

        public void ToggleBoardV2(Menu080 sc, bool open) { BoardV2Open = open; sc.Refresh(); }

        private void BoardV2View(Menu080 sc, Transform p, bool ready)
        {
            var offers = ContractBoard.OffersV2(sc.Sim.State);
            BoardLine(sc, p, "BoardV2Header", string.Format(sc.Tx("Gün {0}   /   Büyük Kurumsal Projeler (v2)", "Day {0}   /   Large Enterprise Projects (v2)"), sc.Sim.Office.GetInt("day", 1)), 28, 65, 610, 28, 21, Sea);
            sc.Btn("CloseBoardV2", sc.Tx("İşlere dön", "Back to jobs"), () => ToggleBoardV2(sc, false), 702, 60, 210, 36, false, p);
            for (var i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                var id = offer.GetString("id", "");
                var card = Box(p, $"BoardV2Card{i}", 28, 112 + 110 * i, 884, 96, Card, ObsHairline);
                BoardLine(sc, card, $"BoardV2Client{i}", offer.GetString("client", ""), 16, 8, 240, 29, 20, MenuStyle071.Ink);
                BoardLine(sc, card, $"BoardV2Fee{i}", $"${offer.GetInt("fee", 0)}", 336, 8, 108, 30, 22, MenuStyle071.Lime);
                var b = sc.Btn($"BoardV2Offer{i}", sc.Tx("İşi al", "Accept job"), () => sc.AcceptBoardJob(id), 718, 24, 148, 48, i == 0 && ready, card);
                b.interactable = ready && !offer.GetBool("used", false) && !offer.GetBool("expired", false);
            }
        }

        private void DailyJobs(Menu080 sc, Transform p, bool ready)
        {
            var offers = ContractBoard.Offers(sc.Sim.State);
            BoardLine(sc, p, "BoardHeader", string.Format(sc.Tx("Gün {0}   /   Danışmanlık teklifleri", "Day {0}   /   Consulting offers"), sc.Sim.Office.GetInt("day", 1)), 28, 65, 460, 28, 21, Sea);
            if (ContractBoard.UnlockedV2(sc.Sim.State))
                sc.Btn("OpenBoardV2", DisplayText.L("Büyük Projeler (+2)"), () => ToggleBoardV2(sc, true), 735, 61, 177, 32, false, p);
            for (var i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                var id = offer.GetString("id", "");
                var card = Box(p, $"BoardCard{i}", 28, 101 + 79 * i, 884, 75, Card, ObsHairline);
                BoardLine(sc, card, $"BoardClient{i}", offer.GetString("client", ""), 15, 6, 210, 29, 19, MenuStyle071.Ink);
                BoardLine(sc, card, $"BoardFee{i}", $"${offer.GetInt("fee", 0)}", 234, 6, 92, 30, 21, MenuStyle071.Lime);
                var b = sc.Btn($"BoardOffer{i}", sc.Tx("İşi al", "Accept job"), () => sc.AcceptBoardJob(id), 721, 14, 147, 46, i == 0 && ready, card);
                b.interactable = ready && !offer.GetBool("used", false) && !offer.GetBool("expired", false);
            }
        }

        public void ShowGroup(Menu080 sc, int index) { Category = index; Message = ""; sc.Refresh(); }

        public void HirePerson(Menu080 sc, string key, int choice, int roundNumber)
        {
            var candidate = Hiring.Candidate(key, roundNumber, choice);
            if (sc.Sim.Recruit(key, choice, roundNumber))
            {
                var g = FounderGuide.Snapshot(sc.Sim.State);
                var name = candidate.GetString("name", "");
                Message = !g.GetBool("has_free_desk", false)
                    ? name + sc.Tx(" işe alındı. Boş istasyon yok — İnşa [B] ile istasyon kur veya Masa Planı'ndan paylaş.", " hired. No free workstation — build one [B] or share in Desk Planner.")
                    : name + sc.Tx(" işe alındı. İstasyon bekliyor.", " hired. Waiting for a workstation.");
            }
            sc.Refresh();
        }

        public void Staff(Menu080 sc, Transform p)
        {
            var s = sc.Sim;
            if (Category == 3) { Planner.Draw(sc, p, () => ShowGroup(sc, 2)); return; }
            var total = 0;
            foreach (var e in s.Employees()) if (e.Count > 0) total++;
            (int id, string label)[] tabs =
            {
                (0, sc.Tx("Sistem", "Systems")),
                (1, sc.Tx("Yazılım", "Development")),
                (4, sc.Tx("Destek", "Support")),
                (5, sc.Tx("Ağ", "Network")),
                (6, sc.Tx("Satış", "Sales")),
                (2, $"{sc.Tx("Ekibim", "My team")} · {total}"),
            };
            var x = 28;
            foreach (var t in tabs)
            {
                var grp = t.id;
                sc.Btn($"StaffGroup{grp}", t.label, () => ShowGroup(sc, grp), x, 76, 141, 44, Category == grp, p);
                x += 149;
            }
            var pay = sc.Put($"{sc.Tx("Bordro", "Payroll")}   ${s.DailyWages()}{sc.Tx(" / gün", " / day")}", 685, 21, 227, 34, 17, MenuStyle071.Gold, p);
            pay.alignment = TextAlignmentOptions.Right;

            if (Category != 2)
            {
                var key = Category switch { 1 => "dev", 4 => "support", 5 => "network", 6 => "sales", _ => "systems" };
                var n = s.NextCandidateIndex(key);
                for (var i = 0; i < 3; i++)
                {
                    var opt = i;
                    var c = Hiring.Candidate(key, n, opt);
                    var tile = Box(p, $"Candidate{i}", 28 + i * 298, 139, 284, 312, Card, ObsHairline);
                    sc.Put(c.GetString("name", ""), 15, 5, 255, 30, 21, MenuStyle071.Ink, tile);
                    sc.Put($"{sc.Tx("Günlük maaş", "Daily wage")}   ${c.GetInt("wage", 0)}", 15, 84, 255, 26, 17, MenuStyle071.Gold, tile);
                    var fee = c.GetInt("fee", 0);
                    var b = sc.Btn($"HireCandidate{i}", $"{sc.Tx("İşe al", "Hire")}   ${fee}", () => HirePerson(sc, key, opt, n), 15, 257, 254, 42, true, tile);
                    b.interactable = s.Cash >= fee;
                }
            }
            if (!string.IsNullOrEmpty(Message)) sc.Put(Message, 28, 454, 887, 27, 15, Sea, p);
            Message = "";
            sc.Btn("AssignDesk", sc.Tx("Ofiste istasyon ata", "Assign in office"), () => Place(sc, "select", 0), 28, 491, 275, 51, false, p).interactable = total > 0;
            sc.Btn("OpenHybrid", sc.Tx("Haftalık masa planı", "Weekly desk plan"), () => OpenHybrid(sc), 316, 491, 296, 51, true, p);
            sc.Btn("StaffShop", sc.Tx("Mağazayı aç", "Open shop"), () => sc.Section(2), 626, 491, 286, 51, false, p);
        }

        public void Shop(Menu080 sc, Transform p)
        {
            var count = sc.Data().GetDict("depot").Count;
            sc.Btn("ShopCatalog", sc.Tx("Katalog", "Catalog"), () => SetShop(sc, false), 626, 17, 124, 44, !InventoryActive, p);
            sc.Btn("ShopInventory", $"{sc.Tx("Depo", "Inventory")}   ·   {count}", () => SetShop(sc, true), 758, 17, 154, 44, InventoryActive, p);
            if (InventoryActive && !string.IsNullOrEmpty(TargetDesk)) { TargetUpgradeView(sc, p); return; }
            if (InventoryActive) { InventoryView(sc, p); return; }

            string[] catalog = { "desk", "pc", "coffee", "room", "rack", "ac", "monitor", "headset", "lamp", "plant", "sofa", "snack", "meeting", "project_board", "ops_kiosk" };
            for (var i = 0; i < catalog.Length; i++)
            {
                var key = catalog[i];
                sc.Btn("Buy" + key, key == "room" ? sc.Tx("Oda", "Room") : key, () => Place(sc, key, 0), 28 + (i % 4) * 223, 370 + (i / 4) * 45, 214, 42, false, p);
            }
            sc.Btn("EditLayout", sc.Tx("Yerleşimi düzenle", "Edit office layout"), () => Place(sc, "select", 0), 697, 326, 214, 42, false, p);
        }

        public void Place(Menu080 sc, string key, int index)
        {
            sc.Nav("play");
            sc.SelectedItem = "";
            sc.RotationSlot = 0;
            sc.ToggleBuild();
            if (key == "station") sc.ChooseTool("station");
            else sc.ChooseTool(key);
        }

        public void ResetInventory()
        {
            VpsOpen = false;
            MaintenanceOpen = false;
            MaintenanceNote = "";
            StudioOpen = false;
            MarketingOpen = false;
            RacksOpen = false;
            DatacenterOpen = false;
            InfrastructureOpen = false;
            ManagedOpen = false;
            PrepaidOpen = false;
            SubscriberOpen = false;
            SubscriberNote = "";
            InventoryActive = false;
            TargetDesk = "";
            StockOpen = false;
            InventoryId = "";
            InventoryScroll = 0;
            InventoryNote = "";
        }

        public void OpenMaintenance(Menu080 sc) { InventoryActive = false; StockOpen = false; TargetDesk = ""; MaintenanceOpen = true; MaintenanceNote = ""; sc.Section(2); }
        public void OpenInventory(Menu080 sc) { MaintenanceOpen = false; MaintenanceNote = ""; TargetDesk = ""; InventoryActive = true; StockOpen = false; InventoryNote = ""; sc.Section(2); }
        public void SetShop(Menu080 sc, bool stored) { MaintenanceOpen = false; MaintenanceNote = ""; TargetDesk = ""; InventoryActive = stored; StockOpen = false; InventoryNote = ""; sc.Refresh(); }

        public void InventoryView(Menu080 sc, Transform p)
        {
            var depot = sc.Data().GetDict("depot");
            var summary = string.Format(sc.Tx("Şirket demirbaşı   /   {0} parça depoda", "Company assets   /   {0} parts in storage"), depot.Count);
            sc.Put(string.IsNullOrEmpty(InventoryNote) ? summary : InventoryNote, 28, 75, 660, 32, 17, string.IsNullOrEmpty(InventoryNote) ? MenuStyle071.Muted : MenuStyle071.Lime, p);
            sc.Btn("OpenStock", sc.Tx("Parça satın al", "Buy spare parts"), () => { StockOpen = true; sc.Refresh(); }, 701, 70, 211, 42, false, p);
            if (depot.Count == 0)
            {
                sc.Put(sc.Tx("Depoda henüz parça yok.", "No parts in storage yet."), 58, 215, 820, 55, 32, MenuStyle071.Ink, p);
                sc.Btn("InventoryBuild", sc.Tx("Ofiste eşya seç", "Select an item in the office"), () => Place(sc, "select", 0), 58, 387, 342, 51, true, p);
            }
        }

        public void OpenUpgrade(Menu080 sc, string deskId, string workerId = "")
        {
            TargetDesk = deskId;
            StockOpen = false;
            InventoryActive = true;
            UpgradeFeedback = "";
            StockKind = "pc";
            sc.Section(2);
        }

        private void TargetUpgradeView(Menu080 sc, Transform p)
        {
            var box = Box(p, "TargetUpgrade", 28, 79, 884, 458, Card, ObsHairline);
            sc.Put($"{TargetDesk.ToUpper()}   /   {sc.Tx("Donanım yükseltmesi", "Equipment upgrade")}", 18, 14, 850, 46, 24, MenuStyle071.Ink, box);
            for (var i = 0; i < Fittable.Length; i++)
            {
                var key = Fittable[i];
                sc.Btn("TargetKind_" + key, key, () => { StockKind = key; sc.Refresh(); }, 18 + i * 170, 119, 160, 46, key == StockKind, box);
            }
            if (!string.IsNullOrEmpty(UpgradeFeedback)) sc.Put(UpgradeFeedback, 18, 294, 840, 59, 17, MenuStyle071.Ink, box);
            sc.Btn("TargetBack", sc.Tx("Depoya dön", "Back to inventory"), () => SetShop(sc, true), 390, 375, 228, 48, false, box);
        }
    }
}
