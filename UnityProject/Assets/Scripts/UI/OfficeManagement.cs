using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.Office;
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
        [NonSerialized] public Dictionary<string, object> StudioDraft = new Dictionary<string, object>();
        public string StudioNote = "";
        public string PortfolioTab = "booking";
        public string SubscriberNote = "";
        public bool MaintenanceOpen = false;
        public string MaintenanceNote = "";
        public bool PolicyPicker = false;
        public int MilestonePreview = 0;
        [NonSerialized] public HybridPlanner Planner = new HybridPlanner();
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

        [NonSerialized] private float _inventoryScrollNorm = 1f;
        [NonSerialized] private StudioHardware _fallbackHardware;
        [NonSerialized] private RectTransform _activeTooltip;

        private static readonly string[] Fittable = { "pc", "monitor", "headset", "lamp" };

        private static readonly (string Num, string Tr, string En)[] DeptShort =
        {
            ("01", "İŞLER", "JOBS"),
            ("02", "ALTYAPI", "INFRA"),
            ("03", "PAZAR", "MARKET"),
            ("04", "EKİP", "TEAM"),
            ("05", "FİNANS", "FINANCE"),
        };

        private static readonly (string Label, string EnFallback, string Id, (string Route, string Label, string EnFallback, string BtnId)[] Tabs)[] Departments =
        {
            ("İşler & Ürün", "Work & Product", "Tab0", new[]
            {
                ("jobs", "Sözleşmeler", "Contracts", "ContractsTab"),
                ("studio", "Ürün Stüdyosu", "Product Studio", "OpenProductStudio"),
                ("subscribers", "Aboneler & Peşin", "Subscribers & Prepaid", "SaaSOpenSubscribers"),
            }),
            ("Altyapı & Bulut", "Infrastructure & Cloud", "TabInfra", new[]
            {
                ("datacenter", "Sistem & Rack", "Server & Racks", "OpenDatacenter"),
                ("vps", "VPS & DB", "VPS & DB", "OpenVpsPanel"),
            }),
            ("Pazar & Büyüme", "Market & Growth", "TabMarket", new[]
            {
                ("marketing", "Pazarlama & Fuar", "Marketing & Fairs", "OpenMarketing"),
                ("tech", "Teknoloji & Hedefler", "Tech & Goals", "OpenTechEvolution"),
            }),
            ("Personel & Ofis", "Staff & Office", "Tab3", new[]
            {
                ("team", "Ekip & Politika", "Team & Policies", "TeamTab"),
                ("shop", "Depo", "Shop & Inventory", "OpenShop"),
            }),
            ("Finans", "Finance", "Tab1", new[]
            {
                ("finance", "Finansal Sağlık", "Financial Health", "FinanceHealthTab"),
                ("loans", "Banka Kredisi", "Bank Loan", "OpenLoansBtn"),
                ("charts", "Grafik & Bilanço", "Charts & Reports", "OpenChartsBtn"),
            }),
        };

        private static string LocalizedOr(string trKey, string enFallback)
        {
            var translated = DisplayText.L(trKey);
            if (DisplayText.Locale == "en" && translated == trKey && !string.IsNullOrEmpty(enFallback))
                return enFallback;
            return translated;
        }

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

        private static void Hairline(Transform parent, float x, float y, float w, float h, Color? color = null, string name = "Hairline")
        {
            var rt = UiHelpers.CreatePanel(name, parent, color ?? ObsHairline);
            rt.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(rt, x, y, w, h);
        }

        private static void ObsBadge(Button b, float w, float h, int count)
        {
            if (b == null || count <= 0) return;
            var badge = Box(b.transform, "Badge", w - 32f, Mathf.Floor((h - 18f) * 0.5f), 26f, 18f, MenuStyle071.WarnBg, MenuStyle071.WarnEdge);
            var img = badge.GetComponent<Image>();
            if (img != null) img.raycastTarget = false;
            var num = UiHelpers.CreateLabel("Count", badge, count < 100 ? count.ToString() : "99+", 11);
            num.color = ObsAmber;
            num.alignment = TextAlignmentOptions.Center;
            num.raycastTarget = false;
            MenuStyle071.Place(num.rectTransform, 0f, 0f, 26f, 18f);
            var lbl = b.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null)
            {
                lbl.rectTransform.offsetMax = new Vector2(-34f, lbl.rectTransform.offsetMax.y);
            }
        }

        private void AttachTooltip(GameObject target, Menu080 sc, string text)
        {
            if (target == null || sc == null || string.IsNullOrEmpty(text)) return;
            var trigger = target.GetComponent<EventTrigger>() ?? target.AddComponent<EventTrigger>();

            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => ShowTooltip(sc, target.GetComponent<RectTransform>(), text));
            trigger.triggers.Add(enter);

            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => HideTooltip());
            trigger.triggers.Add(exit);
        }

        private void ShowTooltip(Menu080 sc, RectTransform anchor, string text)
        {
            HideTooltip();
            if (sc == null || sc.Paper == null || anchor == null || string.IsNullOrEmpty(text)) return;

            var corners = new Vector3[4];
            anchor.GetWorldCorners(corners);
            var topLeft = sc.Paper.InverseTransformPoint(corners[1]);
            var x = Mathf.Clamp(topLeft.x + 640f, 20f, 900f);
            var y = Mathf.Clamp(360f - topLeft.y - 44f, 16f, 650f);

            var w = Mathf.Clamp(text.Length * 7.2f + 24f, 180f, 440f);
            var h = text.Length > 55 ? 46f : 30f;
            var tip = Box(sc.Paper, "ManagementTooltip", x, y, w, h, ObsHead, ObsHeadLip);
            var tipImg = tip.GetComponent<Image>();
            if (tipImg != null) tipImg.raycastTarget = false;
            var lbl = UiHelpers.CreateLabel("Text", tip, text, 12);
            lbl.color = ObsOnHead;
            lbl.textWrappingMode = TextWrappingModes.Normal;
            lbl.alignment = TextAlignmentOptions.MidlineLeft;
            lbl.raycastTarget = false;
            MenuStyle071.Place(lbl.rectTransform, 10f, 3f, w - 20f, h - 6f);
            _activeTooltip = tip;
        }

        private void HideTooltip()
        {
            if (_activeTooltip != null)
            {
                NodeHelpers.SafeDestroy(_activeTooltip.gameObject);
                _activeTooltip = null;
            }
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
            HideTooltip();
            var s = sc.Sim;
            var selected = SelectedRoute(sc);
            var active = DepartmentFor(selected);
            var rawCounts = NotificationCenter.Counts(NotificationCenter.Collect(sc));
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var kv in rawCounts)
            {
                var ck = CanonicalRoute(kv.Key);
                counts[ck] = (counts.TryGetValue(ck, out var cur) ? cur : 0) + kv.Value;
            }

            var bg = UiHelpers.CreatePanel("ManagementScrim", sc.Paper, ObsScrim);
            MenuStyle071.Place(bg, 0, 0, 1280, 720);
            var frame = Box(sc.Paper, "ManagementWindow", 14, 12, 1252, 696, ObsSheet, ObsHairlineStrong);

            // Row 1: Steel-indigo numbered department strip
            var side = Box(frame, "Departments", 0, 0, 1252, 48, ObsHead, ObsHeadLip);
            MenuStyle071.Icon(side, "main", 16, 12, 24, false);
            BoardLine(sc, side, "CompanyName", s.Founder.GetString("company", "SaaSGame"), 46, 11, 144, 26, 14, ObsOnHead);
            Hairline(side, 196, 10, 1, 28, new Color(1f, 1f, 1f, 0.19f));
            var en = DisplayText.Locale == "en";
            Button activeDeptBtn = null;
            for (var i = 0; i < Departments.Length; i++)
            {
                var idx = i;
                var total = 0;
                foreach (var tab in Departments[i].Tabs)
                    total += counts.TryGetValue(tab.Route, out var c) ? c : 0;
                var caption = $"{DeptShort[i].Num} {(en ? DeptShort[i].En : DeptShort[i].Tr)}";
                var isAct = i == active;
                var b = sc.Btn(Departments[i].Id, caption, () => OpenDepartment(sc, idx), 204 + 166 * i, 0, 162, 47, isAct, side);
                MenuStyle071.FlatFill(b, isAct ? MenuStyle071.Hex("#273E61") : Color.clear, MenuStyle071.Hex("#436494"), MenuStyle071.Hex("#223654"));
                var lbl = b.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.color = isAct ? ObsOnHead : MenuStyle071.Hex("#CBD5E1");
                    lbl.fontSize = 13;
                }
                if (isAct)
                {
                    activeDeptBtn = b;
                    Hairline(b.transform, 0, 45, 162, 2, MenuStyle071.Hex("#93C5FD"), "ActiveRule");
                }
                ObsBadge(b, 162, 47, total);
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

            // Row 2: Compact title/cash/close row + primary section tab strip
            var header = Box(frame, "ManagementHeader", 0, 48, 1252, 72, ObsHeader, Color.clear);
            var dept = Departments[active];
            BoardLine(sc, header, "DepartmentTitle", $"{DeptShort[active].Num}  ·  {LocalizedOr(dept.Label, dept.EnFallback)}", 22, 6, 420, 26, 16, ObsText);
            var tabHint = BoardLine(sc, header, "TabHint", sc.Tx("Tab · Sekme değiştir", "Tab · Switch section"), 492, 8, 250, 22, 11, ObsSubtle);
            tabHint.alignment = TextAlignmentOptions.Center;
            var cashText = $"{DisplayText.L("Kasa")}  ${s.Cash}";
            var cashLbl = BoardLine(sc, header, "CompanyCash", cashText, 810, 6, 214, 26, 14, ObsEmerald);
            cashLbl.alignment = TextAlignmentOptions.Right;
            var cashW = cashLbl.GetPreferredValues(cashText).x;
            MenuStyle071.Icon(header, "finance", Mathf.Max(792, Mathf.RoundToInt(1024f - cashW - 24f)), 9, 18, true);
            var closeBtn = sc.Btn("Close", sc.Tx("× Sahneye Dön   Esc", "× Back   Esc"), () => sc.Nav("play"), 1040, 4, 192, 28, false, header);
            var closeImg = closeBtn.GetComponent<Image>();
            if (closeImg != null) closeImg.color = ObsCard;
            var closeLbl = closeBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (closeLbl != null) { closeLbl.color = ObsText; closeLbl.fontSize = 12; }
            if (activeDeptBtn != null && activeDeptBtn.interactable) activeDeptBtn.Select();
            else if (closeBtn != null && closeBtn.interactable) closeBtn.Select();
            Hairline(header, 16, 36, 1220, 1);

            var strip = new GameObject("DepartmentTabs", typeof(RectTransform)).GetComponent<RectTransform>();
            strip.SetParent(header, false);
            MenuStyle071.Place(strip, 16, 38, 1220, 33);
            var tabW = Mathf.FloorToInt((1220f - 4f * (dept.Tabs.Length - 1)) / dept.Tabs.Length);
            for (var i = 0; i < dept.Tabs.Length; i++)
            {
                var tab = dept.Tabs[i];
                var isAct = selected == tab.Route;
                var tabCount = counts.TryGetValue(tab.Route, out var tc) ? tc : 0;
                var b = sc.Btn(tab.BtnId, LocalizedOr(tab.Label, tab.EnFallback), () => OpenRoute(sc, tab.Route), i * (tabW + 4), 0, tabW, 33, isAct, strip);
                MenuStyle071.FlatFill(b, isAct ? ObsCard : Color.clear, MenuStyle071.Hex("#E5EBF2B0"), MenuStyle071.Hex("#DCE4EE"));
                var lbl = b.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.color = isAct ? ObsText : ObsMuted;
                    lbl.fontSize = 13;
                }
                if (isAct) Hairline(b.transform, 14, 31, tabW - 28, 2, ObsHead, "ActiveRule");
                ObsBadge(b, tabW, 33, tabCount);
            }
            Hairline(header, 0, 71, 1252, 1);

            // Row 3: Expanded editorial stage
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
            var mainImg = main.GetComponent<Image>();
            if (mainImg != null) mainImg.raycastTarget = false;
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
                    MenuStyle071.FlatFill(sb, si.Active ? ObsHead : Color.clear, si.Active ? MenuStyle071.Hex("#436494") : MenuStyle071.Hex("#E5EBF2B0"), MenuStyle071.Hex("#DCE4EE"));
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
                if (MarketingOpen)
                {
                    var mSnap = MacroEconomy.Snapshot(s.State);
                    var cSnap = CrisisDirector.Snapshot(s.State);
                    var showCrisis = !mSnap.GetBool("is_normal", true) || mSnap.GetBool("forecast_active", false) || cSnap.GetBool("has_active", false);
                    MarketingPanel.Draw(sc, main, !showCrisis);
                    if (showCrisis)
                    {
                        var cAct = cSnap.GetDict("active");
                        string badgeTxt = cSnap.GetBool("has_active", false)
                            ? string.Format(sc.Tx("Kriz: {0} · {1}/{2}", "Crisis: {0} · {1}/{2}"),
                                cAct.GetString(en ? "label_en" : "label_tr", ""),
                                cAct.GetInt("day_index", 1),
                                cAct.GetInt("duration", 2))
                            : string.Format(sc.Tx("Makro: {0}", "Macro: {0}"),
                                mSnap.GetString(en ? "label_en" : "label_tr", ""));
                        var mb = sc.Btn("MarketMacroCrisisBtn", badgeTxt, sc.OpenCrisisFromPanel, 375, 10, 337, 42, cSnap.GetBool("has_active", false), main);
                        var mbLbl = mb.GetComponentInChildren<TextMeshProUGUI>();
                        if (mbLbl != null)
                        {
                            mbLbl.fontSize = 13;
                            mbLbl.overflowMode = TextOverflowModes.Ellipsis;
                        }
                        AttachTooltip(mb.gameObject, sc, badgeTxt);
                    }
                    return;
                }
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

            var sr = UiHelpers.CreateScrollRect(p, "FinanceLedgerScroll", 6f, null, false, true);
            MenuStyle071.Place(sr.GetComponent<RectTransform>(), 28, 74, 884, 481);
            var vlg = sr.content.GetComponent<VerticalLayoutGroup>();
            vlg.childControlHeight = true;
            var rows = sr.content;

            if (LoansOpen) { LoanPanel.Draw(sc, rows); return; }
            FinancePanel.Draw(sc, rows);

            var summary = UiHelpers.CreatePanel("CalendarSummary", rows, Card);
            var summaryLe = summary.gameObject.AddComponent<LayoutElement>();
            summaryLe.minHeight = 115f;
            summaryLe.preferredHeight = 115f;
            var metrics = new[]
            {
                (sc.Tx("Aylık sabit gider", "Monthly fixed cost"), $"${data.GetInt("fixed_monthly", 0)}"),
                (sc.Tx("Fazla mesai primi · toplam", "Overtime premium · total"), $"${data.GetInt("overtime_total", 0)}"),
                (sc.Tx("Ödenmemiş takvim borcu", "Unpaid calendar debt"), $"${data.GetInt("debt", 0)}"),
            };
            for (var i = 0; i < 3; i++)
            {
                sc.Put(metrics[i].Item1, 16 + 289 * i, 12, 275, 25, 16, MenuStyle071.Muted, summary);
                var value = sc.Put(metrics[i].Item2, 16 + 289 * i, 39, 275, 33, 24, i == 2 && data.GetInt("debt", 0) > 0 ? MenuStyle071.Gold : MenuStyle071.Ink, summary);
                value.name = $"CalendarMetric{i}";
            }
            var scenarioMonthly = data.GetInt("scenario_monthly", 0);
            var breakdown = scenarioMonthly > 0
                ? string.Format(sc.Tx("Kira ${0} + işletme ${1} + hızlandırıcı raporlaması ${2}", "Rent ${0} + operations ${1} + accelerator reporting ${2}"),
                    data.GetInt("rent", 0), data.GetInt("operating", 0), scenarioMonthly)
                : string.Format(sc.Tx("Kira ${0} + işletme ${1}  ·  Maaşlar günlük; ay başında tekrar alınmaz.", "Rent ${0} + operations ${1}  ·  Daily wages are not charged again at month start."),
                    data.GetInt("rent", 0), data.GetInt("operating", 0));
            sc.Put(breakdown, 16, 79, 850, 25, 15, Sea, summary);
            sc.Finance(rows);
            sc.Row(rows, sc.Tx("Sözleşmeli günlük bordro", "Contracted daily payroll"), $"${s.DailyWages()}");
            if (s.Office.GetInt("wages_due", 0) > 0) sc.Row(rows, sc.Tx("Ödenmemiş ücret", "Unpaid wages"), $"${s.Office.GetInt("wages_due", 0)}");
        }

        public void ProductHeader(Menu080 sc, Transform p, int x, int y, int width)
        {
            var state = ProductJourney.Product(sc.Sim.State);
            if (!state.GetBool("available", false)) return;
            var badge = Box(p, "JobsProductLabel", x, y, 292, 36, MenuStyle071.Hex("#CBE3D4"), MenuStyle071.Hex("#96C2A7"));
            var title = ProductJourney.Label(state, DisplayText.Locale);
            var tip = ProductJourney.NextBenefit(sc.Sim.State, DisplayText.Locale);
            if (sc.Sim.SelectedProduct() != "booking")
            {
                var fp = sc.Sim.FeaturePoints();
                title = ProductPortfolioPanel.NameOf(sc, sc.Sim.SelectedProduct()) + "   " + (fp >= 6 ? "v2.0" : (fp >= 3 ? "v1.5" : "v1.0"));
                tip = string.Format(sc.Tx("Seçili geliştirme hedefi: {0}/6 özellik", "Selected development target: {0}/6 features"), fp);
            }
            var brand = BoardLine(sc, badge, "JobsProductBadge", title, 9, 4, 274, 28, 16, MenuStyle071.Lime);
            brand.alignment = TextAlignmentOptions.Center;
            BoardLine(sc, p, "JobsProductNext", tip, x + 304, y + 4, width - 304, 29, 16, Sea);
        }

        public void ProductSteps(Menu080 sc, Transform p)
        {
            var s = sc.Sim;
            var panel = MenuStyle071.Surface(p, 28, 351, 884, 117, Card);
            panel.name = "JobsRoadmap";
            var alternate = s.SelectedProduct() != "booking";
            var points = s.FeaturePoints();
            (string ver, string rank, string benefit)[] stages =
            {
                ("v1.0", sc.Tx("Çekirdek", "Core"), sc.Tx("İlk aboneliği başlat", "Start taking subscriptions")),
                ("v1.5", sc.Tx("Gelişmiş", "Advanced"), alternate
                    ? sc.Tx("3/6 özellik · Lansman raporu", "3/6 features · Launch review")
                    : sc.Tx("3/6 özellik · Gelir değişmez", "3/6 features · Revenue unchanged")),
                ("v2.0", sc.Tx("Olgun Sürüm", "Mature"), alternate
                    ? sc.Tx("6/6 özellik · Lansman raporu", "6/6 features · Launch review")
                    : string.Format(sc.Tx("6/6 özellik · +${0}/abone baz", "6/6 features · +${0}/sub base"), Shift.MatureDayBonusPerSubscriber)),
            };

            for (var i = 0; i < stages.Length; i++)
            {
                var px = 18 + i * 286;
                var color = points >= i * 3 ? MenuStyle071.Lime : MenuStyle071.Muted;
                BoardLine(sc, panel, $"Milestone{i}", $"{stages[i].ver}  ·  {stages[i].rank}", px, 9, 270, 30, 18, color);
                BoardLine(sc, panel, $"Benefit{i}", stages[i].benefit, px, 40, 270, 27, 15, MenuStyle071.Ink);
                var track = UiHelpers.CreatePanel($"Track{i}", panel, MenuStyle071.Hex("#BDCAD8"));
                track.GetComponent<Image>().raycastTarget = false;
                MenuStyle071.Place(track, px, 77, 270, 3);
                var fraction = i == 0 ? 1f : Mathf.Clamp01((points - (i - 1) * 3) / 3f);
                var fill = UiHelpers.CreatePanel($"Fill{i}", track, ObsEmerald);
                fill.GetComponent<Image>().raycastTarget = false;
                MenuStyle071.Place(fill, 0, 0, 270f * fraction, 3);
            }

            string hint;
            if (s.Phase != 8)
                hint = sc.Tx("Aboneliği başlatıp geceyi tamamla. Ekip gününde Geliştir ile özellik ekle.", "After the first subscription and overnight shift, choose Develop to add features.");
            else if (points < 6)
                hint = sc.Tx("Geliştir ile ilerle. Ekip günü sonunda kalan destek talepleri güveni düşürür.", "Choose Develop to progress. Unresolved tickets reduce trust at the end of the team day.");
            else if (alternate)
                hint = sc.Tx("Bu ürünün geliştirmesi tamamlandı. Ürün ve aboneler ekranından aboneliklerini yönet.", "Development complete. Manage subscriptions in Product & subscribers.");
            else
                hint = string.Format(sc.Tx("Tahsilata uygun her abonenin baz gelirine +${0} eklenir; sonra fiyat stratejisi uygulanır.", "Add +${0} to each billable subscriber’s base fee before applying the pricing strategy."), Shift.MatureDayBonusPerSubscriber);
            BoardLine(sc, panel, "RoadmapHint", hint, 18, 87, 850, 24, 14, Sea);
        }

        public void PeriodCard(Menu080 sc, Transform p, bool flow)
        {
            var data = ProductJourney.Period(sc.Sim.State);
            var panel = UiHelpers.CreatePanel("PeriodSummary", p, Card);
            if (!flow) MenuStyle071.Place(panel, 28, sc.Sim.Phase == 9 ? 149 : 317, 884, 143);
            else
            {
                panel.sizeDelta = new Vector2(0, 143);
                var le = panel.gameObject.AddComponent<LayoutElement>();
                le.minHeight = 143f;
                le.preferredHeight = 143f;
            }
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
            ProductHeader(sc, p, 133, 23, 781);
            var ready = s.Founder.Count == 0 || !string.IsNullOrEmpty(sc.UsableDesk("")) || sc.HasProjectStaff();
            var job = s.Office.GetString("job", "");
            var minute = s.Office.GetDouble("minute", 540.0);
            var closeFor = OfficeClock.CloseFor(s.State);

            if (BoardV2Open && string.IsNullOrEmpty(job) && minute < closeFor && ContractBoard.UnlockedV2(s.State))
            {
                BoardV2View(sc, p, ready);
                return;
            }
            if (s.Phase == 8 && minute >= closeFor) PeriodCard(sc, p, false);
            else if (s.Phase == 5 || s.Phase == 6 || s.Phase == 8) ProductSteps(sc, p);

            if (s.Phase == 4 || s.Phase == 7)
            {
                sc.OfficeHudRef.NightPanel(sc, p, 28, 97, 884);
                return;
            }
            if (string.IsNullOrEmpty(job) && minute < closeFor && ContractBoard.Unlocked(s.State))
            {
                DailyJobs(sc, p, ready);
                return;
            }
            if (s.Phase == 0 && string.IsNullOrEmpty(job) && minute < closeFor)
            {
                sc.Put(sc.Tx("Müşteri teklifleri   /   Ödeme teslimatta yapılır.", "Client offers   /   Payment on delivery."), 28, 75, 860, 32, 18, MenuStyle071.Muted, p);
                for (int i = 0; i < Shift.Offers.Count; i++)
                {
                    var idx = i;
                    var offer = Shift.Offers[i];
                    var tile = Box(p, $"StarterOffer{i}", 28 + i * 448, 130, 432, 263, Card, ObsHairline);
                    var title = i == 0
                        ? sc.Tx(offer.GetString("name", ""), "Local website")
                        : sc.Tx(offer.GetString("name", ""), "Clinic booking app");
                    var fee = offer.GetInt("fee", 480);
                    var hours = offer.GetInt("hours", 3);
                    var cancel = Mathf.CeilToInt(fee * 0.2f);
                    sc.Put(title, 19, 17, 401, 39, 23, MenuStyle071.Ink, tile);
                    sc.Put($"${fee}", 19, 69, 175, 42, 30, MenuStyle071.Lime, tile);
                    sc.Put(string.Format(sc.Tx("{0} saat çalışma", "{0} hours of work"), hours), 186, 75, 228, 34, 18, Sea, tile);
                    sc.Put($"{sc.Tx("İptal bedeli", "Cancellation fee")}   ${cancel}", 19, 125, 390, 25, 16, MenuStyle071.Muted, tile);
                    var terms = sc.Put(sc.OfferTerms(i), 19, 154, 394, 28, 15, MenuStyle071.Gold, tile);
                    terms.name = $"Offer{i}DeadlineTerms";
                    var accept = sc.Btn($"AcceptOffer{i}", sc.Tx("İşi al", "Accept job"), () =>
                    {
                        sc.AcceptJob(idx);
                    }, 18, 193, 396, 50, true, tile);
                    accept.interactable = ready;
                }
                sc.Put(sc.Tx("İptal bedeli karşılanamazsa kalan nakit ve 5 güven puanı kesilir.", "Insufficient cash on cancellation costs your remaining balance and 5 trust."), 28, 405, 886, 35, 16, MenuStyle071.Muted, p);
                if (!ready) NeedDesk(sc, p);
                return;
            }

            var state = sc.OfficeHudRef.Decisions(sc);
            if (!string.IsNullOrEmpty(job))
            {
                var active = Box(p, "ActiveJobCard", 28, 85, 882, 116, Card, ObsHairline);
                sc.OfficeHudRef.ProgressPanel(sc, active);
                sc.OfficeHudRef.UpdateProgress(sc);
                if (job == "contract")
                {
                    var quote = ContractBoard.Active(s.State);
                    BoardLine(sc, active, "SignedClient", quote.GetString("client", ""), 550, 9, 315, 27, 19, Sea);
                    BoardLine(sc, active, "SignedFee", string.Format(sc.Tx("Bedel ${0} · zamanında +${1}", "Fee ${0} · on time +${1}"), quote.GetInt("fee", 0), quote.GetInt("bonus", 0)), 550, 44, 315, 24, 16, MenuStyle071.Ink);
                    BoardLine(sc, active, "SignedCancel", string.Format(sc.Tx("İptal bedeli: ${0}", "Cancellation: ${0}"), quote.GetInt("cancel_fee", 0)), 550, 76, 315, 24, 16, MenuStyle071.Gold);
                }
            }
            else
            {
                sc.Put(state.Title, 28, 83, 880, 42, 24, Sea, p);
                sc.Put(state.Subtitle, 28, 132, 882, 36, 17, MenuStyle071.Muted, p);
            }

            var blocked = !ready && string.IsNullOrEmpty(job) && (s.Phase == 2 || s.Phase == 8) && minute < closeFor;
            for (var i = 0; i < state.Actions.Count; i++)
            {
                var a = state.Actions[i];
                var needsResume = a.Id == "DeskJob" || a.Id == "StopJob" || a.Id == "CustomJob" || a.Id == "ProductJob" || a.Id == "Support" || a.Id == "Feature";
                Action cb = needsResume ? () => ResumeAction(sc, a.Callback) : a.Callback;
                var b = sc.Btn(a.Id, a.Label, cb, 28 + (i % 2) * 448, 205 + (i / 2) * 66, 432, 53, i == 0 && !a.Disabled, p);
                b.interactable = !a.Disabled && !(blocked && (a.Id == "ProductJob" || a.Id == "CustomJob" || a.Id == "Support" || a.Id == "Feature"));
                if (a.Id == "CustomJob" || a.Id == "ProductJob")
                {
                    var kind = a.Id == "CustomJob" ? "custom" : "product";
                    var terms = sc.Put(sc.OfficeHudRef.TermsLabel(sc, kind), 28 + (i % 2) * 448, 265, 432, 33, 16, MenuStyle071.Gold, p);
                    terms.name = a.Id + "DeadlineTerms";
                }
            }
            if (blocked) NeedDesk(sc, p);
            else if (s.Phase == 3 && s.Product && !s.HasOnCallSpecialist())
                sc.Btn("VisitStaff", sc.Tx("Personel alımını incele", "Review hiring"), () => sc.Section(3), 28, 409, 430, 48, false, p);
            if (sc.GettingUp)
                sc.Put(sc.Tx("Kurucunun masadan kalkması için ofise dön.", "Return to the office to finish leaving the desk."), 28, 490, 880, 34, 16, MenuStyle071.Gold, p);
            if (s.Phase == 8 && string.IsNullOrEmpty(job) && minute < closeFor && ContractBoard.UnlockedV2(s.State))
            {
                var v2b = sc.Btn("OpenBoardV2", DisplayText.L("Büyük Projeler (+2)"), () => ToggleBoardV2(sc, true), 28, 480, 260, 40, false, p);
                var v2Lbl = v2b.GetComponentInChildren<TextMeshProUGUI>();
                if (v2Lbl != null) v2Lbl.fontSize = 15;
            }
        }

        public void ToggleBoardV2(Menu080 sc, bool open) { BoardV2Open = open; sc.Refresh(); }

        private void BoardV2View(Menu080 sc, Transform p, bool ready)
        {
            var s = sc.Sim;
            var offers = ContractBoard.OffersV2(s.State);
            BoardLine(sc, p, "BoardV2Header", string.Format(sc.Tx("Gün {0}   /   Büyük Kurumsal Projeler (v2)", "Day {0}   /   Large Enterprise Projects (v2)"), s.Office.GetInt("day", 1)), 28, 65, 610, 28, 21, Sea);
            var back = sc.Btn("CloseBoardV2", sc.Tx("İşlere dön", "Back to jobs"), () => ToggleBoardV2(sc, false), 702, 60, 210, 36, false, p);
            var backLbl = back.GetComponentInChildren<TextMeshProUGUI>();
            if (backLbl != null) backLbl.fontSize = 15;

            for (var i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                var id = offer.GetString("id", "");
                var card = Box(p, $"BoardV2Card{i}", 28, 112 + 110 * i, 884, 96, Card, ObsHairline);
                BoardLine(sc, card, $"BoardV2Client{i}", offer.GetString("client", ""), 16, 8, 240, 29, 20, MenuStyle071.Ink);
                BoardLine(sc, card, $"BoardV2Type{i}", sc.Tx(offer.GetString("title_tr", ""), offer.GetString("title_en", "")), 16, 42, 310, 42, 15, MenuStyle071.Muted);
                BoardLine(sc, card, $"BoardV2Fee{i}", $"${offer.GetInt("fee", 0)}", 336, 8, 108, 30, 22, MenuStyle071.Lime);
                BoardLine(sc, card, $"BoardV2Effort{i}", string.Format(sc.Tx("{0} iş saati", "{0} work hours"), offer.GetInt("hours", 0)), 336, 44, 116, 24, 15, MenuStyle071.Muted);

                var specialist = offer.GetString("profile", "") == "cloud_setup" ? sc.Tx("Ağ", "Network") : sc.Tx("Yazılım", "Dev");
                var missingRaw = offer.GetList("missing_roles");
                var teamReady = missingRaw.Count == 0;
                string skillLine;
                if (teamReady)
                {
                    skillLine = sc.Tx("Ekip: ", "Team: ") + HrUi.Role(sc, offer.GetString("role", "")) + " + " + specialist;
                }
                else
                {
                    var missNames = new List<string>(missingRaw.Count);
                    foreach (var mr in missingRaw) missNames.Add(HrUi.Role(sc, mr?.ToString() ?? ""));
                    skillLine = sc.Tx("Eksik: ", "Missing: ") + string.Join(" + ", missNames);
                }
                BoardLine(sc, card, $"BoardV2Role{i}", skillLine, 462, 10, 235, 26, 15, teamReady ? Sea : MenuStyle071.Hex("#9F2A3B"));

                var dlMin = offer.GetInt("deadline_minute", 1080);
                var due = string.Format(sc.Tx("Teslim: G{0}", "Due: D{0}"), offer.GetInt("deadline_day", 1)) + $"  {dlMin / 60:D2}:{dlMin % 60:D2}";
                BoardLine(sc, card, $"BoardV2Deadline{i}", due, 462, 40, 235, 24, 15, MenuStyle071.Ink);
                BoardLine(sc, card, $"BoardV2Bonus{i}", string.Format(sc.Tx("Prim +${0} · İptal ${1}", "Bonus +${0} · Cancel ${1}"), offer.GetInt("bonus", 0), offer.GetInt("cancel_fee", 0)), 462, 65, 245, 22, 14, MenuStyle071.Gold);

                var used = offer.GetBool("used", false);
                var expired = offer.GetBool("expired", false);
                var closed = s.Office.GetDouble("minute", 540.0) >= OfficeClock.Close;
                var title = sc.Tx("İşi al", "Accept job");
                if (used) title = sc.Tx("Alındı", "Claimed");
                else if (expired) title = sc.Tx("Süresi doldu", "Expired");
                else if (!teamReady) title = sc.Tx("Ekip gerekli", "Need team");
                else if (closed) title = sc.Tx("Paydos", "Closed");

                var b = sc.Btn($"BoardV2Offer{i}", title, () => sc.AcceptBoardJob(id), 718, 24, 148, 48, i == 0 && !used && teamReady, card);
                b.interactable = !(used || expired || !teamReady || !ready || sc.GettingUp || closed);
            }

            BoardLine(sc, p, "BoardV2Rules", sc.Tx("Büyük projeler v2 makbuz anahtarı kullanır; eski teklif fiyatlarını değiştirmez.", "Large projects use v2 receipt keys and never alter earlier offer prices."), 28, 348, 884, 26, 15, MenuStyle071.Muted);
        }

        private void DailyJobs(Menu080 sc, Transform p, bool ready)
        {
            var s = sc.Sim;
            var offers = ContractBoard.Offers(s.State);
            BoardLine(sc, p, "BoardHeader", string.Format(sc.Tx("Gün {0}   /   Danışmanlık teklifleri", "Day {0}   /   Consulting offers"), s.Office.GetInt("day", 1)), 28, 65, 460, 28, 21, Sea);
            var countText = string.Format(sc.Tx("{0} teklif", "{0} offers"), offers.Count);
            if (offers.Count > 3) countText += sc.Tx("   ·   Proje panosu +1", "   ·   Project board +1");
            var v2Unlocked = ContractBoard.UnlockedV2(s.State);
            var countLbl = BoardLine(sc, p, "BoardCount", countText, 497, 65, v2Unlocked ? 230 : 415, 28, 17, MenuStyle071.Lime);
            countLbl.alignment = TextAlignmentOptions.Right;

            if (v2Unlocked)
            {
                var vb = sc.Btn("OpenBoardV2", DisplayText.L("Büyük Projeler (+2)"), () => ToggleBoardV2(sc, true), 735, 61, 177, 32, false, p);
                var vbLbl = vb.GetComponentInChildren<TextMeshProUGUI>();
                if (vbLbl != null) vbLbl.fontSize = 13;
            }

            for (var i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                var id = offer.GetString("id", "");
                var card = Box(p, $"BoardCard{i}", 28, 101 + 79 * i, 884, 75, Card, ObsHairline);
                BoardLine(sc, card, $"BoardClient{i}", offer.GetString("client", ""), 15, 6, 210, 29, 19, MenuStyle071.Ink);
                BoardLine(sc, card, $"BoardType{i}", sc.Tx(offer.GetString("title_tr", ""), offer.GetString("title_en", "")), 15, 39, 210, 25, 15, MenuStyle071.Muted);
                BoardLine(sc, card, $"BoardFee{i}", $"${offer.GetInt("fee", 0)}", 234, 6, 92, 30, 21, MenuStyle071.Lime);
                BoardLine(sc, card, $"BoardEffort{i}", string.Format(sc.Tx("{0} iş saati", "{0} work hours"), offer.GetInt("hours", 0)), 234, 40, 102, 24, 15, MenuStyle071.Muted);

                var skill = HrUi.Role(sc, offer.GetString("role", ""));
                var profile = offer.GetString("profile", "");
                var specialist = profile == "migration" ? sc.Tx("Ağ", "Network") : (profile == "urgent" ? sc.Tx("Destek", "Support") : "");
                var skillLine = sc.Tx("Uzmanlık: ", "Skill: ") + skill + (string.IsNullOrEmpty(specialist) ? "" : " / " + specialist);
                var skillTag = BoardLine(sc, card, $"BoardRole{i}", skillLine, 342, 7, 195, 27, 16, Sea);
                if (!string.IsNullOrEmpty(specialist))
                {
                    skillTag.raycastTarget = true;
                    AttachTooltip(skillTag.gameObject, sc, string.Format(sc.Tx("Kurucu uzmanlığı: {0}. Bu işte öne çıkan çalışan: {1}.", "Founder specialty: {0}. Strong staff match: {1}."), skill, specialist));
                }

                var dlMin = offer.GetInt("deadline_minute", 1080);
                var due = string.Format(sc.Tx("Teslim: G{0}", "Due: D{0}"), offer.GetInt("deadline_day", 1)) + $"  {dlMin / 60:D2}:{dlMin % 60:D2}";
                BoardLine(sc, card, $"BoardDeadline{i}", due, 342, 40, 198, 24, 15, MenuStyle071.Ink);
                BoardLine(sc, card, $"BoardBonus{i}", string.Format(sc.Tx("Zamanında +${0}", "On time +${0}"), offer.GetInt("bonus", 0)), 538, 7, 175, 27, 16, MenuStyle071.Lime);
                BoardLine(sc, card, $"BoardCancel{i}", string.Format(sc.Tx("İptal (%20): ${0}", "Cancel (20%): ${0}"), offer.GetInt("cancel_fee", 0)), 538, 40, 179, 24, 15, MenuStyle071.Gold);

                var used = offer.GetBool("used", false);
                var expired = offer.GetBool("expired", false);
                var closed = s.Office.GetDouble("minute", 540.0) >= OfficeClock.Close;
                var title = sc.Tx("İşi al", "Accept job");
                if (used) title = sc.Tx("Alındı", "Claimed");
                else if (expired) title = sc.Tx("Süresi doldu", "Expired");
                else if (closed) title = sc.Tx("Paydos", "Closed");

                var b = sc.Btn($"BoardOffer{i}", title, () => sc.AcceptBoardJob(id), 721, 14, 147, 46, i == 0 && !used, card);
                b.interactable = !(used || expired || !ready || sc.GettingUp || closed);
            }

            var notice = ready
                ? sc.Tx("Geç teslim: prim yok, −5 güven. İptal bedeli karşılanamazsa kalan nakit ve 5 güven kesilir.", "Late: no bonus and −5 trust. A cancellation shortfall costs the remaining cash and 5 trust.")
                : sc.Tx("İş almak için bir masa ve PC kur veya çalışanına istasyon ata.", "Install a desk and PC or assign a workstation to an employee to accept work.");
            BoardLine(sc, p, "BoardRules", notice, 28, 419, 884, 26, 15, ready ? MenuStyle071.Muted : MenuStyle071.Gold);

            if (s.Phase == 2)
            {
                for (var i = 0; i < 2; i++)
                {
                    var kind = i == 0 ? "custom" : "product";
                    var id = i == 0 ? "CustomJob" : "ProductJob";
                    var title = i == 0 ? sc.Tx("Özel iş   +$340", "Custom job   +$340") : sc.Tx("Randevu v1.0 geliştir   −$180", "Build Booking v1.0   −$180");
                    var b = sc.Btn(id, title, () => ResumeAction(sc, () => sc.Order(kind)), 28 + i * 448, 455, 432, 45, false, p);
                    b.interactable = !(!ready || sc.GettingUp || (i == 1 && s.Cash < 180));
                    var rule = sc.Put(sc.OfficeHudRef.TermsLabel(sc, kind), 28 + i * 448, 504, 432, 24, 15, MenuStyle071.Gold, p);
                    rule.name = id + "DeadlineTerms";
                }
                BoardLine(sc, p, "FollowUpTerms", sc.Tx("Özel iş: 3 saat · İptal %20 ($68). Ürün: şirkete aittir.", "Custom: 3 work hours · Cancel 20% ($68). The product belongs to your company."), 28, 534, 882, 23, 15, MenuStyle071.Muted);
            }
            else if (!ready)
            {
                sc.Btn("VisitShop", sc.Tx("Mağazaya git", "Open shop"), () => sc.Section(2), 28, 455, 288, 45, true, p);
            }
        }

        private static void ResumeAction(Menu080 sc, Action action)
        {
            sc.Nav("play");
            action?.Invoke();
        }

        private static void NeedDesk(Menu080 sc, Transform p)
        {
            sc.Put(sc.Tx("Kurucu için boş bir istasyon gerekiyor.", "The founder needs a free workstation."), 28, 476, 540, 46, 18, MenuStyle071.Gold, p);
            sc.Btn("VisitShop", sc.Tx("Mağazaya git", "Open shop"), () => sc.Section(2), 605, 476, 305, 46, true, p);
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
            foreach (var e in s.Employees()) if (e != null && e.Count > 0) total++;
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

            if (Category == 2)
            {
                RosterView(sc, p);
            }
            else
            {
                var key = Category switch { 1 => "dev", 4 => "support", 5 => "network", 6 => "sales", _ => "systems" };
                var n = s.NextCandidateIndex(key);
                for (var i = 0; i < 3; i++)
                {
                    var opt = i;
                    var c = Hiring.Candidate(key, n, opt);
                    var tile = Box(p, $"Candidate{i}", 28 + i * 298, 139, 284, 312, Card, ObsHairline);
                    var band = StaffExpectations.Level(c);
                    sc.Put(c.GetString("name", ""), 15, 5, 255, 30, 21, MenuStyle071.Ink, tile);
                    BoardLine(sc, tile, $"CandidateRole{i}", $"{HrUi.Role(sc, key)}  ·  {HrUi.Rank(sc, band)}", 15, 35, 254, 24, 16, Sea);
                    var stats = string.Format(sc.Tx("{0} yıl · Beceri {1}/100", "{0} yr · Skill {1}/100"), c.GetInt("years", 1), c.GetInt("skill", 50))
                        + $"   ·   ×{c.GetDouble("rate", 1.0):F2}";
                    BoardLine(sc, tile, $"CandidateStats{i}", stats, 15, 60, 254, 24, 15, MenuStyle071.Ink);
                    sc.Put($"{sc.Tx("Günlük maaş", "Daily wage")}   ${c.GetInt("wage", 0)}", 15, 84, 255, 26, 17, MenuStyle071.Gold, tile);

                    var badge = Box(tile, $"CandidateTraitBox{i}", 14, 115, 256, 27, MenuStyle071.Hex("#CBE3D4"), MenuStyle071.Hex("#96C2A7"));
                    var traitLbl = BoardLine(sc, badge, $"CandidateTrait{i}", HrUi.Title(c), 8, 0, 240, 27, 16, MenuStyle071.Lime);
                    traitLbl.alignment = TextAlignmentOptions.Center;
                    BoardLine(sc, tile, $"CandidateEffect{i}", HrUi.Summary(c), 15, 144, 254, 23, 14, MenuStyle071.Ink);
                    sc.Put(sc.Tx("Donanım beklentisi", "Equipment expected"), 15, 172, 254, 22, 14, Sea, tile);
                    var partsArr = HrUi.Parts(sc, key, band).Split(new[] { ", " }, StringSplitOptions.None);
                    var partsText = partsArr.Length == 4
                        ? $"{partsArr[0]}, {partsArr[1]}\n{partsArr[2]}, {partsArr[3]}"
                        : string.Join(", ", partsArr);
                    var req = sc.Put(partsText, 15, 198, 254, 47, 14, MenuStyle071.Muted, tile);
                    req.name = $"CandidateNeeds{i}";
                    req.textWrappingMode = TextWrappingModes.Normal;

                    var fee = c.GetInt("fee", 0);
                    var canAfford = s.Cash >= fee;
                    var caption = canAfford ? $"{sc.Tx("İşe al", "Hire")}   ${fee}" : $"{sc.Tx("Kasa yetersiz", "Not enough cash")}   ${fee}";
                    var b = sc.Btn($"HireCandidate{i}", caption, () => HirePerson(sc, key, opt, n), 15, 257, 254, 42, true, tile);
                    b.interactable = canAfford && !s.HiringWindowClosed();
                }
            }

            var hint = sc.Tx("Masa ve PC ayrıca alınır. İstasyon bekleyen çalışan maaş alır.", "Desk and PC sold separately. Waiting staff still earn wages.");
            if (Category == 4) hint = sc.Tx("Destek uzmanı yoğun talep kuyruğunda etkilidir; projede daha yavaş ilerler.", "Support specialists clear a busy backlog faster but progress slowly on projects.");
            else if (Category == 6) hint = sc.Tx("Satış uzmanı erişilebilir bir masada müşteri adaylarını değerlendirir; destek veya geliştirme yapmaz.", "Sales qualifies leads at a reachable workstation; it never handles support or development.");
            else if (Category == 5) hint = sc.Tx("Ağ mühendisi ağ ve işletim işlerinde etkilidir; uzman nöbeti üstlenebilir.", "Network engineers specialize in network operations and can cover expert on-call shifts.");
            else if (Category == 2) hint = sc.Tx("İhtiyaçlar 0–100  ·  ↑ yüksek daha iyi   ↓ düşük daha iyi", "Needs 0–100  ·  ↑ higher is better   ↓ lower is better");

            var legend = sc.Put(string.IsNullOrEmpty(Message) ? hint : Message, 28, Category == 2 ? 464 : 454, 887, 27, 15, Sea, p);
            legend.name = "StaffLegend";
            Message = "";
            sc.Btn("AssignDesk", sc.Tx("Ofiste istasyon ata", "Assign in office"), () => Place(sc, "select", 0), 28, 491, 275, 51, false, p).interactable = total > 0;
            sc.Btn("OpenHybrid", sc.Tx("Haftalık masa planı", "Weekly desk plan"), () => OpenHybrid(sc), 316, 491, 296, 51, true, p);
            sc.Btn("StaffShop", sc.Tx("Mağazayı aç", "Open shop"), () => sc.Section(2), 626, 491, 286, 51, false, p);
        }

        public void RosterView(Menu080 sc, Transform p)
        {
            var sr = UiHelpers.CreateScrollRect(p, "CrewRoster", 7f, null, false, true);
            MenuStyle071.Place(sr.GetComponent<RectTransform>(), 28, 135, 883, 320);
            var vlg = sr.content.GetComponent<VerticalLayoutGroup>();
            vlg.childControlHeight = true;
            var rows = sr.content;

            var air = WorkstationConditions.Exposure(sc.Sim.State);
            var affected = air.GetDict("affected");
            var climate = air.GetDouble("climate", 22.0);
            var crew = sc.Crew;
            var count = crew != null ? crew.Members.Count : 0;

            var needKeys = new[] { "energy", "hunger", "motivation", "comfort", "stress" };
            var needLabels = new[]
            {
                sc.Tx("Enerji", "Energy"),
                sc.Tx("Açlık", "Hunger"),
                sc.Tx("Motivasyon", "Motivation"),
                sc.Tx("Konfor", "Comfort"),
                sc.Tx("Stres", "Stress"),
            };

            for (var i = 0; i < count; i++)
            {
                var idx = i;
                var e = crew.Members[i];
                if (e == null || e.Count == 0 || i >= crew.Records.Count) continue;
                var w = crew.Records[i];
                var empId = e.GetString("id", "");
                var empRole = e.GetString("role", "");

                var card = Box(rows, $"CrewCard{i}", 0, 0, 883, 316, Card, ObsHairline);
                card.sizeDelta = new Vector2(0, 316);
                var cardLe = card.gameObject.AddComponent<LayoutElement>();
                cardLe.minHeight = 316f;
                cardLe.preferredHeight = 316f;

                var role = HrUi.Role(sc, empRole);
                var led = PoliciesPanel.IsLeader(sc, empId);
                BoardLine(sc, card, $"CrewName{i}", $"{e.GetString("name", "")}   ·   {role}", 13, 4, led ? 240 : 360, 25, 17, MenuStyle071.Ink);
                if (led) PoliciesPanel.Badge(sc, card, $"CrewLeadBadge{i}", 254, 6, 112);
                sc.Put($"${e.GetInt("wage", 0)}{sc.Tx("/gün", "/day")}", 375, 4, 90, 25, 15, MenuStyle071.Gold, card);

                var task = sc.Put("", 472, 4, 375, 25, 15, Sea, card);
                task.name = $"CrewTask{i}";
                task.alignment = TextAlignmentOptions.Right;

                var needs = w.GetDict("needs");
                for (var n = 0; n < needKeys.Length; n++)
                {
                    var key = needKeys[n];
                    var value = Mathf.Clamp(Mathf.RoundToInt((float)needs.GetDouble(key, key == "hunger" || key == "stress" ? 20.0 : 75.0)), 0, 100);
                    var lowGood = key == "hunger" || key == "stress";
                    var nx = 13 + 168 * n;
                    var metric = sc.Put($"{needLabels[n]} {(lowGood ? "↓" : "↑")}  {value}", nx, 36, 164, 24, 16, MenuStyle071.Ink, card);
                    metric.name = $"CrewNeeds{i}_{key}";
                    var track = UiHelpers.CreatePanel($"CrewNeedsTrack{i}_{key}", card, MenuStyle071.Hex("#BDCAD8"));
                    track.GetComponent<Image>().raycastTarget = false;
                    MenuStyle071.Place(track, nx, 63, 151, 3);
                    var fill = UiHelpers.CreatePanel($"CrewNeedsFill{i}_{key}", track, lowGood ? ObsAmber : Sea);
                    fill.GetComponent<Image>().raycastTarget = false;
                    MenuStyle071.Place(fill, 0, 0, 151f * value / 100f, 3);
                }

                sc.Put(sc.Tx("Öncelik", "Priority"), 13, 83, 73, 32, 15, MenuStyle071.Muted, card);

                var dutyNames = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["auto"] = sc.Tx("Otomatik", "Automatic"),
                    ["support_first"] = sc.Tx("Önce destek → proje", "Support first → project"),
                    ["project_first"] = sc.Tx("Önce proje → destek", "Project first → support"),
                    ["support"] = sc.Tx("Yalnızca destek", "Support only"),
                    ["project"] = sc.Tx("Yalnızca proje", "Project only"),
                    ["off"] = sc.Tx("Beklemede", "Stand by"),
                };
                var dutyOpts = new List<string>(OfficeCrew.Duties.Length);
                var currentDuty = crew.DutyFor(i);
                var selDutyIdx = 0;
                for (var dIdx = 0; dIdx < OfficeCrew.Duties.Length; dIdx++)
                {
                    var dKey = OfficeCrew.Duties[dIdx];
                    var label = (empRole == "sales" && dKey == "auto") ? sc.Tx("Satış", "Sales") : dutyNames[dKey];
                    dutyOpts.Add(label);
                    if (dKey == currentDuty) selDutyIdx = dIdx;
                }

                var picker = UiHelpers.CreateDropdown(card, $"CrewPriority{i}", dutyOpts, MenuStyle071.GlassSoft, ObsHairline, MenuStyle071.Ink, 13);
                MenuStyle071.ApplyBoxBorder(picker.gameObject, ObsHairline, true);
                MenuStyle071.Place(picker.GetComponent<RectTransform>(), 88, 78, 243, 40);
                picker.SetValueWithoutNotify(selDutyIdx);
                picker.RefreshShownValue();

                var net = sc.Put("", 343, 84, 505, 31, 15, MenuStyle071.Ink, card);
                net.name = $"CrewNet{i}";
                net.alignment = TextAlignmentOptions.Right;

                picker.onValueChanged.AddListener(choice => PrioritySelected(choice, sc, idx, empId, picker, rows));

                UpdateAssignment(sc, i, task, net);
                CrewDetails(sc, card, e, i);
                TraitLine(sc, card, i);
                HrUi.Environment(sc, card, i, affected.GetDict(empId), climate);
            }

            if (rows.childCount == 0)
                sc.Body(rows, sc.Tx("Henüz çalışan yok.", "No employees yet."));
        }

        private void TraitLine(Menu080 sc, Transform card, int i)
        {
            var existing = card.Find($"CrewTrait{i}");
            var line = existing != null ? existing.GetComponent<TextMeshProUGUI>() : BoardLine(sc, card, $"CrewTrait{i}", "", 13, 236, 832, 24, 15, Sea);
            var info = HrUi.Effects(sc, i);
            var text = $"{info.Title}  ·  {info.Detail}" + (string.IsNullOrEmpty(info.Link) ? "" : "    |    " + info.Link);
            line.text = text;
            line.color = info.Warning ? MenuStyle071.Gold : Sea;
            AttachTooltip(line.gameObject, sc, text);
        }

        private void CrewDetails(Menu080 sc, Transform card, Dictionary<string, object> e, int i)
        {
            var empId = e.GetString("id", "");
            var stationId = HybridPlanner.FirstDesk(sc, empId);
            var plan = HybridPlanner.Schedule(sc, empId);
            if (plan == sc.Tx("Atama yok", "Not assigned")) stationId = "";
            var profile = StaffExpectations.Measure(sc.Sim.State, e, stationId);

            var required = new List<string>();
            foreach (var kv in profile.GetDict("required"))
                required.Add($"{sc.ProductName(kv.Key)} {1 + Convert.ToInt32(kv.Value)}");
            var missing = new List<string>();
            foreach (var rawNeed in profile.GetList("missing"))
            {
                if (rawNeed is Dictionary<string, object> need)
                    missing.Add($"{sc.ProductName(need.GetString("kind", ""))} {1 + need.GetInt("tier", 0)}");
            }

            var coverage = sc.Put(
                string.Format(sc.Tx("{0} · Donanım uyumu {1}% · Etki ×{2:F2}", "{0} · Equipment fit {1}% · Factor ×{2:F2}"),
                    HrUi.Rank(sc, profile.GetString("level", "junior")),
                    Mathf.RoundToInt((float)profile.GetDouble("satisfaction", 100.0)),
                    profile.GetDouble("factor", 1.0)),
                13, 121, 566, 24, 16, Sea, card);
            coverage.name = $"CrewCoverage{i}";

            var expectation = sc.Put(sc.Tx("Beklenti: ", "Requires: ") + string.Join(", ", required), 13, 145, 614, 22, 15, MenuStyle071.Muted, card);
            expectation.name = $"CrewRequired{i}";

            var unmet = sc.Put(
                sc.Tx("Eksik parça / seviye: ", "Missing part / tier: ") + (missing.Count > 0 ? string.Join(", ", missing) : sc.Tx("Yok", "None")),
                13, 167, 824, 22, 15, missing.Count == 0 ? MenuStyle071.Ink : MenuStyle071.Gold, card);
            unmet.name = $"CrewMissing{i}";

            var rota = sc.Put(plan, 13, 189, 828, 23, 16, MenuStyle071.Ink, card);
            rota.name = $"CrewSchedule{i}";
            rota.overflowMode = TextOverflowModes.Ellipsis;
            rota.raycastTarget = true;
            AttachTooltip(rota.gameObject, sc, plan);

            sc.Btn($"CrewPlan{i}", sc.Tx("Planı düzenle", "Edit schedule"), () => OpenHybrid(sc, stationId, empId), 636, 122, 209, 40, false, card);

            var review = sc.Sim.HrPreview(empId);
            if (review.Count > 0)
            {
                sc.Btn($"CrewPromote{i}", sc.Tx("Terfiyi incele", "Review promotion"), () => sc.ConfirmAsk("hr_promote:" + empId), 13, 264, 260, 42, false, card);
                sc.Btn($"CrewDismiss{i}", sc.Tx("İşten çıkarma", "Review dismissal"), () => sc.ConfirmAsk("hr_dismiss:" + empId), 284, 264, 261, 42, false, card);
                var days = review.GetInt("days", 0);
                var mins = Mathf.FloorToInt((float)review.GetDouble("minutes", 0.0));
                var daysFmt = days == 1
                    ? sc.Tx("{0} gün · {1} üretken dk", "{0} day · {1} productive min")
                    : sc.Tx("{0} gün · {1} üretken dk", "{0} days · {1} productive min");
                sc.Put(string.Format(daysFmt, days, mins), 555, 270, 288, 28, 15, MenuStyle071.Muted, card);
            }
        }

        private void PrioritySelected(int choice, Menu080 sc, int i, string id, TMP_Dropdown picker, Transform rows)
        {
            if (choice < 0 || choice >= OfficeCrew.Duties.Length) return;
            if (!sc.Crew.SetDuty(sc.Sim, id, OfficeCrew.Duties[choice]))
            {
                var actual = Array.IndexOf(OfficeCrew.Duties, sc.Crew.DutyFor(i));
                picker.SetValueWithoutNotify(Mathf.Max(0, actual));
                picker.RefreshShownValue();
            }
            for (var j = 0; j < sc.Crew.Members.Count; j++)
            {
                var card = rows.Find($"CrewCard{j}");
                if (card == null) continue;
                var taskLbl = card.Find($"CrewTask{j}")?.GetComponent<TextMeshProUGUI>();
                var netLbl = card.Find($"CrewNet{j}")?.GetComponent<TextMeshProUGUI>();
                if (taskLbl != null && netLbl != null) UpdateAssignment(sc, j, taskLbl, netLbl);
                TraitLine(sc, card, j);
            }
            var air = WorkstationConditions.Exposure(sc.Sim.State);
            var envLine = rows.Find($"CrewCard{i}/CrewEnvironment{i}")?.GetComponent<TextMeshProUGUI>();
            if (envLine != null)
                HrUi.UpdateEnvironment(sc, envLine, air.GetDict("affected").GetDict(id), air.GetDouble("climate", 22.0));
        }

        private static double EmployeeStageFactor(Dictionary<string, object> s, int stage, string role)
        {
            var planning = ((stage == 0 || stage == 1) && WorkstationConditions.MeetingAccess(s.GetDict("studio")))
                ? WorkstationConditions.MEETING_SPEED
                : 1.0;
            var office = s.GetDict("office");
            if (role == "support" || role == "network")
            {
                if (office.GetString("job", "") == "contract")
                {
                    var profile = ContractBoard.Active(s).GetString("profile", "");
                    if (role == "support" && profile == "urgent") return planning * 1.65;
                    if (role == "network" && (profile == "migration" || profile == "cloud_setup")) return planning * 1.75;
                }
                return planning * (OfficeClock.StaffStage.TryGetValue(role, out var arrSpec) ? arrSpec[stage] : 1.0);
            }
            if (!office.ContainsKey("deadline"))
                return planning * (role == "systems" ? 0.2 : 1.0);
            return planning * (OfficeClock.StaffStage.TryGetValue(role, out var arr) ? arr[stage] : 1.0);
        }

        private void UpdateAssignment(Menu080 sc, int i, TextMeshProUGUI task, TextMeshProUGUI net)
        {
            var w = sc.Crew.Records[i];
            var duty = sc.Crew.ProjectedTask(sc.Sim, i);
            var title = duty == "support" ? sc.Tx("Destek", "Support") : (duty == "marketing" ? sc.Tx("Satış", "Sales") : sc.Tx("Proje", "Project"));
            var mode = sc.OfficeHudRef.WorkerState(sc, i);
            var seatValid = i < sc.Crew.Seats.Count && float.IsFinite(sc.Crew.Seats[i].x) && float.IsFinite(sc.Crew.Seats[i].y) && float.IsFinite(sc.Crew.Seats[i].z);
            var working = mode == "work" && !string.IsNullOrEmpty(duty) && seatValid;
            var activity = working ? title : sc.OfficeHudRef.StateLabel(sc, mode != "work" ? mode : "idle");
            if (!seatValid) activity += " · " + sc.Tx("İstasyon yok", "No station");
            else if (!working && !string.IsNullOrEmpty(duty)) activity += " · " + sc.Tx("Sırada: ", "Next: ") + title;
            task.text = sc.Tx("Şimdi: ", "Now: ") + activity;

            var capacity = sc.Crew.StationRate(sc.Sim, i);
            var rate = working ? capacity : 0.0;
            var member = sc.Crew.Members[i];
            var empRole = member.GetString("role", "");
            var empTrait = member.GetString("trait", "");
            var stationId = i < sc.Crew.StationIds.Count ? sc.Crew.StationIds[i] : "";

            if (working && duty == "marketing")
            {
                var interval = WorkstationConditions.SalesInterval(WorkstationConditions.Measure(sc.Sim.State, stationId).GetString("complaint", ""));
                rate = interval == 0 ? 1.0 : 1.0 - 1.0 / interval;
                if (sc.Crew.MentorFor(i) >= 0) rate *= StaffTraits.Catalog.GetDict("mentor").GetDouble("speed", 1.0);
                if (OfficeCrew.LedShift(sc.Sim)) rate *= 1.05;
            }
            else if (working)
            {
                if (sc.Sim.Phase == 8)
                {
                    rate *= OfficeCrew.TaskFactor(empRole, duty == "project") * StaffTraits.TaskRate(empTrait, duty);
                }
                else
                {
                    var size = OfficeClock.ProjectSize(sc.Sim.State);
                    if (size > 0.0)
                    {
                        var stage = OfficeClock.Stage(sc.Sim.Office.GetDouble("done", 0.0), size, OfficeClock.Edges(sc.Sim.State));
                        rate *= EmployeeStageFactor(sc.Sim.State, stage, empRole) * StaffTraits.TaskRate(empTrait, duty, stage);
                    }
                }
            }

            var needsFactor = CrewNeeds.Efficiency(w.GetDict("needs"));
            var equipment = capacity > 0.0 ? WorkstationConditions.Measure(sc.Sim.State, stationId).GetDouble("net_speed", 1.0) : 0.0;
            var needsPct = (needsFactor - 1.0) * 100.0;
            var needsSign = needsPct >= 0.0 ? "+" : "";
            net.text = string.Format(
                sc.Tx("Net hız ×{0:F2}  ·  İstasyon ×{1:F2}  ·  İhtiyaç {2}{3:F1}%", "Net rate ×{0:F2}  ·  Station ×{1:F2}  ·  Needs {2}{3:F1}%"),
                rate, equipment, needsSign, needsPct);
            net.raycastTarget = true;
            AttachTooltip(net.gameObject, sc, sc.Tx("Net hız; uzmanlık, istasyon, donanım uyumu ve ihtiyaçları içerir. Çalışmıyorsa sıfırdır.", "Net rate includes task skill, workstation, equipment fit and needs. It is zero while not working."));
        }

        private StudioHardware GetHardware(Menu080 sc)
        {
            if (sc != null && sc.StudioSet != null && sc.StudioSet.Hardware != null)
                return sc.StudioSet.Hardware;
            return _fallbackHardware ??= new StudioHardware();
        }

        public void Preview(Menu080 sc, Transform tile, int desk, int pc, Dictionary<string, object> extras = null)
        {
            var previewExtras = new Dictionary<string, object>();
            if (extras != null)
            {
                foreach (var kv in extras) previewExtras[kv.Key] = kv.Value;
            }
            previewExtras["pc_tier"] = pc;
            previewExtras["chair"] = desk;
            var tex = GetHardware(sc).RenderPreviewTexture("desk", desk, 368, 176, previewExtras);
            if (tex == null) return;
            var go = new GameObject("StationPreview", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(tile, false);
            var raw = go.GetComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            MenuStyle071.Place(go.GetComponent<RectTransform>(), 13, 41, 184, 88);
        }

        public void Shop(Menu080 sc, Transform p)
        {
            var count = sc.Data().GetDict("depot").Count;
            sc.Btn("ShopCatalog", sc.Tx("Katalog", "Catalog"), () => SetShop(sc, false), 626, 17, 124, 44, !InventoryActive, p);
            sc.Btn("ShopInventory", $"{sc.Tx("Depo", "Inventory")}   ·   {count}", () => SetShop(sc, true), 758, 17, 154, 44, InventoryActive, p);
            if (InventoryActive && !string.IsNullOrEmpty(TargetDesk)) { TargetUpgradeView(sc, p); return; }
            if (InventoryActive) { InventoryView(sc, p); return; }

            sc.Put(sc.Tx("Ödeme, ofiste yerleşimi onayladığında alınır.", "Payment is taken when you confirm placement in the office."), 28, 71, 880, 30, 17, MenuStyle071.Muted, p);

            for (var i = 0; i < 4; i++)
            {
                var idx = i;
                var tile = Box(p, $"StationBundle{i}", 28 + i * 224, 106, 211, 223, Card, ObsHairline);
                var desk = i < 3 ? i : sc.Station.Desk;
                var pc = i < 3 ? i : sc.Station.Pc;
                var cost = sc.Station.Cost(i);
                sc.Put(WorkstationMenu.Names[i], 13, 10, 185, 34, 21, MenuStyle071.Ink, tile);
                Preview(sc, tile, desk, pc, i == 3 ? sc.Station.Parts : null);
                var baseSpeed = StudioLayout.Rate("desk", desk) * StudioLayout.Rate("pc", pc);
                sc.Put($"{sc.Tx("Temel hız", "Base speed")}  ×{baseSpeed:F2}", 13, 130, 185, 27, 16, Sea, tile);
                var b = sc.Btn($"BuyStation{i}", $"{sc.Tx("Seç", "Select")}   ${cost}", () => Place(sc, "station", idx), 12, 164, 187, 46, true, tile);
                b.interactable = !(sc.Sim.Cash < cost && i < 3);
            }

            sc.Put(sc.Tx("Parçalar ve ofis düzeni", "Components and layout"), 28, 335, 568, 34, 19, MenuStyle071.Ink, p);
            string[] catalog = { "desk", "pc", "coffee", "room", "rack", "ac", "monitor", "headset", "lamp", "plant", "sofa", "snack", "meeting", "project_board", "ops_kiosk" };
            var roomCfg = StudioLayout.C.GetDict("room");
            for (var i = 0; i < catalog.Length; i++)
            {
                var key = catalog[i];
                var caption = key == "room" ? sc.Tx("Oda", "Room") : sc.ProductName(key);
                var price = key == "room"
                    ? string.Format(sc.Tx("${0}/kenar", "${0}/edge"), roomCfg.GetInt("wall", 0))
                    : $"${StudioLayout.Price(key)}";
                if (key == "desk" || key == "pc" || key == "monitor") price += " +";
                var b = sc.Btn("Buy" + key, caption + "   " + price, () => Place(sc, key, 0), 28 + (i % 4) * 223, 370 + (i / 4) * 45, 214, 42, false, p);
                if (key == "room")
                {
                    AttachTooltip(b.gameObject, sc, string.Format(
                        sc.Tx("Duvar: ${0}/kenar + ilk kapı ${1}. Kesin fiyat önizlemede.", "Wall: ${0}/edge + first door ${1}. Preview shows exact quote."),
                        roomCfg.GetInt("wall", 0), roomCfg.GetInt("door", 0)));
                }
                else if (key == "sofa" || key == "snack" || key == "meeting" || key == "ops_kiosk")
                {
                    AttachTooltip(b.gameObject, sc, sc.Quick.PlacementTip(sc, key));
                }
            }
            sc.Btn("EditLayout", sc.Tx("Yerleşimi düzenle", "Edit office layout"), () => Place(sc, "select", 0), 697, 326, 214, 42, false, p);
        }

        public void Place(Menu080 sc, string key, int index)
        {
            sc.Nav("play");
            sc.SelectedItem = "";
            sc.RotationSlot = 0;
            sc.ToggleBuild();
            if (key == "station") sc.Station.Choose(sc, index);
            else sc.ChooseTool(key);
        }

        private void BeginDepotPlacement(Menu080 sc, string id, bool upgrade = false)
        {
            if (!sc.Data().GetDict("depot").ContainsKey(id)) return;
            if (sc.Stage != "play") sc.Nav("play");
            if (!sc.Building) sc.ToggleBuild();
            sc.DepotId = id;
            sc.DepotUpgrade = upgrade;
            sc.RotationSlot = 0;
            sc.SelectedItem = "";
            sc.ChooseTool("depot");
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
            _inventoryScrollNorm = 1f;
            InventoryNote = "";
        }

        public void OpenMaintenance(Menu080 sc) { InventoryActive = false; StockOpen = false; TargetDesk = ""; MaintenanceOpen = true; MaintenanceNote = ""; sc.Section(2); }
        public void OpenInventory(Menu080 sc) { MaintenanceOpen = false; MaintenanceNote = ""; TargetDesk = ""; InventoryActive = true; StockOpen = false; InventoryNote = ""; sc.Section(2); }
        public void SetShop(Menu080 sc, bool stored) { MaintenanceOpen = false; MaintenanceNote = ""; TargetDesk = ""; InventoryActive = stored; StockOpen = false; InventoryNote = ""; sc.Refresh(); }

        public void SelectPart(Menu080 sc, string id, ScrollRect list)
        {
            InventoryId = id;
            if (list != null)
            {
                _inventoryScrollNorm = Mathf.Clamp01(list.verticalNormalizedPosition);
                InventoryScroll = Mathf.RoundToInt((1f - _inventoryScrollNorm) * 1000f);
            }
            InventoryNote = "";
            sc.Refresh();
            var selected = sc.Paper != null ? FindRecursive(sc.Paper, "DepotPart_" + id) : null;
            var btn = selected != null ? selected.GetComponent<Button>() : null;
            if (btn != null && btn.interactable) btn.Select();
        }

        private static Transform FindRecursive(Transform root, string name)
        {
            if (root == null) return null;
            foreach (Transform child in root)
            {
                if (child.name == name) return child;
                var hit = FindRecursive(child, name);
                if (hit != null) return hit;
            }
            return null;
        }

        private static int NaturalCompare(string a, string b)
        {
            a ??= "";
            b ??= "";
            int ia = 0, ib = 0;
            while (ia < a.Length && ib < b.Length)
            {
                if (char.IsDigit(a[ia]) && char.IsDigit(b[ib]))
                {
                    int sa = ia, sb = ib;
                    while (ia < a.Length && char.IsDigit(a[ia])) ia++;
                    while (ib < b.Length && char.IsDigit(b[ib])) ib++;
                    if (int.TryParse(a.Substring(sa, ia - sa), out int na) && int.TryParse(b.Substring(sb, ib - sb), out int nb) && na != nb)
                        return na.CompareTo(nb);
                }
                else
                {
                    var ca = char.ToLowerInvariant(a[ia]);
                    var cb = char.ToLowerInvariant(b[ib]);
                    if (ca != cb) return ca.CompareTo(cb);
                    ia++;
                    ib++;
                }
            }
            return a.Length.CompareTo(b.Length);
        }

        public string TierLabel(Menu080 sc, int tier) => string.Format(sc.Tx("Seviye {0}", "Tier {0}"), tier + 1);

        public void InventoryView(Menu080 sc, Transform p)
        {
            if (StockOpen)
            {
                StockOrder(sc, p);
                return;
            }
            sc.Btn("OpenStock", sc.Tx("Parça satın al", "Buy spare parts"), () => ChooseStock(sc, StockKind, StockTier), 701, 70, 211, 42, false, p);
            var depot = sc.Data().GetDict("depot");
            var ids = new List<string>(depot.Keys);
            ids.Sort(NaturalCompare);
            var summary = string.Format(sc.Tx("Şirket demirbaşı   /   {0} parça depoda", "Company assets   /   {0} parts in storage"), ids.Count);
            var sumLbl = sc.Put(string.IsNullOrEmpty(InventoryNote) ? summary : InventoryNote, 28, 75, 660, 32, 17, string.IsNullOrEmpty(InventoryNote) ? MenuStyle071.Muted : MenuStyle071.Lime, p);
            sumLbl.name = "InventorySummary";

            if (ids.Count == 0)
            {
                var empty = Box(p, "InventoryEmpty", 28, 120, 884, 388, Card, ObsHairline);
                sc.Put(sc.Tx("DEPO   /   00", "INVENTORY   /   00"), 30, 40, 760, 34, 16, Sea, empty);
                sc.Put(sc.Tx("Depoda henüz parça yok.", "No parts in storage yet."), 30, 95, 820, 55, 32, MenuStyle071.Ink, empty);
                var desc = sc.Put(sc.Tx("İnşa modunda bir eşya seçip depoya taşı. Mevcut eşyalarını buradan ücretsiz kurabilirsin.", "Select an item in Build mode and put it in storage. You can reinstall owned parts here for free."), 30, 171, 781, 70, 19, MenuStyle071.Muted, empty);
                desc.textWrappingMode = TextWrappingModes.Normal;
                sc.Btn("InventoryBuild", sc.Tx("Ofiste eşya seç", "Select an item in the office"), () => Place(sc, "select", 0), 30, 267, 342, 51, true, empty);
                return;
            }

            if (!depot.ContainsKey(InventoryId)) InventoryId = ids[0];

            var left = Box(p, "DepotLeft", 28, 120, 266, 422, ObsInset, ObsHairline);
            sc.Put(sc.Tx("DEPODAKİ PARÇALAR", "STORED PARTS"), 15, 12, 240, 31, 15, Sea, left);

            var list = UiHelpers.CreateScrollRect(left, "DepotList", 6f, null, false, true);
            MenuStyle071.Place(list.GetComponent<RectTransform>(), 11, 52, 244, 355);
            list.content.GetComponent<VerticalLayoutGroup>().childControlHeight = true;

            foreach (var id in ids)
            {
                var capId = id;
                var part = depot.GetDict(id);
                var caption = $"{sc.ProductName(part.GetString("kind", ""))}   ·   {TierLabel(sc, part.GetInt("tier", 0))}\n{id.ToUpperInvariant()}";
                var b = UiHelpers.CreateButton("DepotPart_" + id, list.content, caption, () => SelectPart(sc, capId, list));
                MenuStyle071.Paint(b, id == InventoryId);
                var bTmp = b.GetComponentInChildren<TextMeshProUGUI>();
                if (bTmp != null)
                {
                    bTmp.fontSize = 13;
                    bTmp.textWrappingMode = TextWrappingModes.Normal;
                }
                var rt = b.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(0, 64);
                var le = b.gameObject.AddComponent<LayoutElement>();
                le.minHeight = 64f;
                le.preferredHeight = 64f;
            }
            Canvas.ForceUpdateCanvases();
            list.verticalNormalizedPosition = _inventoryScrollNorm;

            var detail = Box(p, "InventoryInspector", 308, 120, 604, 422, Card, ObsHairline);
            var q = CompanyInventory.Quote(sc.Sim.State, InventoryId);
            if (q.Count == 0) return;
            InspectPart(sc, detail, InventoryId, q, false);
        }

        public void PartPreview(Menu080 sc, Transform p, string kind, int tier, int x = 437)
        {
            var tex = GetHardware(sc).RenderPreviewTexture(kind, tier, 280, 160);
            if (tex == null) return;
            var go = new GameObject("PartPreview", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(p, false);
            var raw = go.GetComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            MenuStyle071.Place(go.GetComponent<RectTransform>(), x, 8, 144, 83);
        }

        public void ConditionBar(Menu080 sc, Transform p, Dictionary<string, object> q)
        {
            var value = Mathf.Clamp((float)q.GetDouble("condition", 100.0), 0f, 100f);
            sc.Put(sc.Tx("Kondisyon", "Condition"), 23, 90, 150, 26, 16, MenuStyle071.Muted, p);
            var score = sc.Put($"{value:F2} / 100", 425, 90, 156, 26, 17, MenuStyle071.Ink, p);
            score.name = "ConditionValue";
            score.alignment = TextAlignmentOptions.Right;

            var track = UiHelpers.CreatePanel("ConditionTrack", p, MenuStyle071.Track);
            track.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(track, 23, 122, 558, 4);
            var fill = UiHelpers.CreatePanel("ConditionFill", track, value >= 50f ? Sea : ObsAmber);
            fill.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(fill, 0, 0, 558f * value / 100f, 4);
        }

        public void InspectPart(Menu080 sc, Transform p, string id, Dictionary<string, object> q, bool review)
        {
            NodeHelpers.ClearChildren(p);

            sc.Put(review ? sc.Tx("SATIŞ ONAYI", "CONFIRM SALE") : sc.Tx("PARÇA KARTI", "PART DETAILS"), 23, 12, 342, 24, 15, review ? MenuStyle071.Gold : Sea, p);
            var kind = q.GetString("kind", "");
            var title = $"{sc.ProductName(kind)}  /  {TierLabel(sc, q.GetInt("tier", 0))}";
            sc.Put(title, 23, 37, 418, 44, 27, MenuStyle071.Ink, p);
            PartPreview(sc, p, kind, q.GetInt("tier", 0));
            ConditionBar(sc, p, q);

            (string label, string val)[] metrics =
            {
                (sc.Tx("Alış fiyatı", "Purchase price"), $"${q.GetInt("purchase_price", 0)}"),
                (sc.Tx("Parçanın yaşı", "Item age"), string.Format(sc.Tx("{0} gün", "{0} days"), q.GetInt("age_days", 0))),
                (sc.Tx("Teknoloji eskimesi", "Tech depreciation"), $"{q.GetInt("obsolescence", 0)}%"),
            };
            for (var i = 0; i < metrics.Length; i++)
            {
                sc.Put(metrics[i].label, 23 + 185 * i, 149, 183, 25, 15, MenuStyle071.Muted, p);
                sc.Put(metrics[i].val, 23 + 185 * i, 175, 182, 32, 21, MenuStyle071.Ink, p);
            }

            var resale = Box(p, "ResalePanel", 17, 220, 570, 84, ObsInset, ObsHairline);
            sc.Put(sc.Tx("Net satış tutarı", "Net resale value"), 13, 6, 342, 33, 19, MenuStyle071.Ink, resale);
            var proceeds = q.GetInt("proceeds", 0);
            var net = sc.Put($"${proceeds}", 424, 6, 131, 33, 25, MenuStyle071.Lime, resale);
            net.alignment = TextAlignmentOptions.Right;
            net.name = "ResaleNet";
            sc.Put(sc.Tx("Alış × %70 × kondisyon × (1 − eskime)", "Purchase × 70% × condition × (1 − depreciation)"), 13, 44, 549, 27, 15, MenuStyle071.Muted, resale);

            if (review)
            {
                var warn = sc.Put(string.Format(sc.Tx("Onayladığında bu parça depodan çıkar ve kasaya ${0} girer.", "Confirm to remove this part from storage and add ${0} to cash."), proceeds), 23, 312, 562, 44, 16, MenuStyle071.Gold, p);
                warn.textWrappingMode = TextWrappingModes.Normal;
                var cancel = sc.Btn("CancelSale", sc.Tx("Vazgeç", "Cancel"), () => InspectPart(sc, p, id, q, false), 22, 362, 253, 44, false, p);
                cancel.Select();
                var snap = q.Duplicate(true);
                sc.Btn("ConfirmSale", $"{sc.Tx("Satışı onayla", "Confirm sale")}  +${proceeds}", () => SellPart(sc, id, snap), 286, 362, 294, 44, true, p);
                return;
            }

            var mounted = StudioLayout.MountedKind(kind);
            var installOk = !mounted;
            var upgradeOk = false;
            if (mounted || kind == "desk")
            {
                foreach (var kv in sc.Data().GetDict("items"))
                {
                    if (kv.Value is not Dictionary<string, object> item || item.GetString("kind", "") != "desk") continue;
                    if (!installOk)
                        installOk = string.IsNullOrEmpty(sc.Sim.StudioReason(new Dictionary<string, object> { ["op"] = "install", ["id"] = id, ["desk"] = kv.Key }));
                    if (!upgradeOk)
                        upgradeOk = string.IsNullOrEmpty(sc.Sim.StudioReason(new Dictionary<string, object> { ["op"] = "upgrade", ["id"] = id, ["desk"] = kv.Key }));
                }
            }

            var hint = sc.Tx("Kurulum ücretsiz. Konumu ofiste seç.", "Installation is free. Choose a location in the office.");
            if (mounted && !installOk) hint = sc.Tx("Boş yuva yok. Yükseltmek için uyumlu bir masa gerekir.", "No free slot. An upgrade needs a compatible desk.");
            if (upgradeOk) hint = sc.Tx("Yükseltme ücretsiz. Değişen parça depoya döner.", "Upgrades are free. The replaced part returns to storage.");
            if (kind == "chair")
            {
                installOk = false;
                upgradeOk = false;
                hint = sc.Tx("Eski sandalye satılabilir. Yeni masalara sandalye dahildir.", "This legacy chair can be sold. New desks include a chair.");
            }

            var hintLbl = sc.Put(hint, 23, 312, 562, 44, 16, MenuStyle071.Muted, p);
            hintLbl.textWrappingMode = TextWrappingModes.Normal;

            var installBtn = sc.Btn("InstallPart", sc.Tx("Kur", "Install"), () => BeginDepotPlacement(sc, id, false), 22, 362, 176, 44, installOk, p);
            installBtn.interactable = installOk;
            var upgradeBtn = sc.Btn("UpgradePart", sc.Tx("Yükselt", "Upgrade"), () => BeginDepotPlacement(sc, id, true), 210, 362, 176, 44, upgradeOk && !installOk, p);
            upgradeBtn.interactable = upgradeOk;

            var sell = sc.Btn("ReviewSale", sc.Tx("Sat…", "Sell…"), () => InspectPart(sc, p, id, q, true), 398, 362, 182, 44, false, p);
            var why = sc.Sim.StudioReason(new Dictionary<string, object> { ["op"] = "sell", ["id"] = id });
            sell.interactable = string.IsNullOrEmpty(why);
            if (!sell.interactable) AttachTooltip(sell.gameObject, sc, sc.TextReason(why));
        }

        public void SellPart(Menu080 sc, string id, Dictionary<string, object> reviewed)
        {
            var current = CompanyInventory.Quote(sc.Sim.State, id);
            if (JsonHelper.Stringify(current) != JsonHelper.Stringify(reviewed))
            {
                InventoryNote = sc.Tx("Parça veya fiyat değişti. Güncel tutarı tekrar incele.", "The item or price changed. Review the updated quote.");
            }
            else
            {
                var action = new Dictionary<string, object> { ["op"] = "sell", ["id"] = id };
                var why = sc.Sim.StudioReason(action);
                if (string.IsNullOrEmpty(why) && sc.Sim.StudioAction(action))
                    InventoryNote = string.Format(sc.Tx("{0} satıldı. Kasaya ${1} eklendi.", "{0} sold. Added ${1} to cash."), sc.ProductName(current.GetString("kind", "")), current.GetInt("proceeds", 0));
                else
                    InventoryNote = sc.TextReason(why);
            }
            sc.Refresh();
        }

        public void ChooseStock(Menu080 sc, string kind, int tier)
        {
            StockKind = kind;
            StockTier = tier;
            StockOpen = true;
            InventoryNote = "";
            sc.Refresh();
        }

        public void StockOrder(Menu080 sc, Transform p)
        {
            sc.Put(sc.Tx("Yedek parça siparişi", "Order a spare part"), 28, 76, 580, 45, 25, MenuStyle071.Ink, p);
            sc.Btn("BackToInventory", sc.Tx("Depoya dön", "Back to inventory"), () => SetShop(sc, true), 701, 76, 211, 42, false, p);

            var choice = Box(p, "StockChoices", 28, 137, 364, 389, ObsInset, ObsHairline);
            sc.Put(sc.Tx("PARÇA TÜRÜ", "PART TYPE"), 16, 13, 321, 32, 16, Sea, choice);
            string[] products = { "pc", "desk", "monitor", "headset", "lamp", "plant", "coffee", "rack", "ac", "sofa", "snack", "meeting", "ops_kiosk" };
            for (var i = 0; i < products.Length; i++)
            {
                var k = products[i];
                sc.Btn("StockKind_" + k, sc.ProductName(k), () => ChooseStock(sc, k, 0), 14 + (i % 2) * 171, 46 + (i / 2) * 47, 164, 42, k == StockKind, choice);
            }

            var panel = Box(p, "StockPurchase", 406, 137, 506, 389, Card, ObsHairline);
            sc.Put(sc.Tx("SATIN ALMA", "PURCHASE"), 18, 12, 302, 25, 15, Sea, panel);
            sc.Put(sc.ProductName(StockKind), 18, 40, 305, 46, 28, MenuStyle071.Ink, panel);
            PartPreview(sc, panel, StockKind, StockTier, 336);

            sc.Put(sc.Tx("Donanım seviyesi", "Hardware tier"), 18, 106, 442, 30, 17, MenuStyle071.Muted, panel);
            var tiers = 1 + StudioLayout.C.GetDict("assets").GetDict(StockKind).GetList("upgrades").Count;
            for (var i = 0; i < tiers; i++)
            {
                var tierIdx = i;
                sc.Btn($"StockTier{i}", string.Format(sc.Tx("Seviye {0}", "Tier {0}"), i + 1), () => ChooseStock(sc, StockKind, tierIdx), 18 + 157 * i, 145, 147, 44, i == StockTier, panel);
            }

            var price = StudioLayout.Price(StockKind, StockTier);
            var action = new Dictionary<string, object> { ["op"] = "stock", ["kind"] = StockKind, ["tier"] = StockTier };
            var why = sc.Sim.StudioReason(action);
            sc.Put($"{sc.Tx("Alış fiyatı", "Purchase price")}   ${price}", 18, 204, 462, 36, 21, MenuStyle071.Ink, panel);
            var balanceText = $"{sc.Tx("Alım sonrası kasa", "Cash after purchase")}   ${sc.Sim.Cash - price}";
            var balLbl = sc.Put(string.IsNullOrEmpty(why) ? balanceText : sc.TextReason(why), 18, 244, 463, 42, 17, string.IsNullOrEmpty(why) ? MenuStyle071.Muted : MenuStyle071.Gold, panel);
            balLbl.textWrappingMode = TextWrappingModes.Normal;
            var infoLbl = sc.Put(sc.Tx("Parça depoya gelir. Ofiste kurulum ücretsizdir.", "Delivered to inventory. Installation in the office is free."), 18, 288, 472, 38, 16, Sea, panel);
            infoLbl.textWrappingMode = TextWrappingModes.Normal;
            var buyBtn = sc.Btn("BuyToInventory", $"{sc.Tx("Satın al ve depola", "Buy into inventory")}   ${price}", () => BuyStock(sc, action), 18, 331, 470, 46, true, panel);
            buyBtn.interactable = string.IsNullOrEmpty(why);
        }

        public void OpenUpgrade(Menu080 sc, string deskId, string workerId = "")
        {
            TargetDesk = deskId;
            StockOpen = false;
            InventoryActive = true;
            UpgradeFeedback = "";
            StockKind = "pc";
            Dictionary<string, object> worker = null;
            foreach (var e in sc.Sim.Employees())
            {
                if (e != null && e.Count > 0 && e.GetString("id", "") == workerId)
                {
                    worker = e;
                    var result = StaffExpectations.Measure(sc.Sim.State, e, deskId);
                    var missing = result.GetList("missing");
                    if (missing.Count > 0 && missing[0] is Dictionary<string, object> m0)
                        StockKind = m0.GetString("kind", "pc");
                    break;
                }
            }
            var installed = StudioLayout.Component(sc.Data(), deskId, StockKind);
            var maxUpgrade = StudioLayout.C.GetDict("assets").GetDict(StockKind).GetList("upgrades").Count;
            StockTier = Mathf.Min(1 + installed.GetInt("tier", -1), maxUpgrade);
            if (worker != null)
            {
                var req = StaffExpectations.Measure(sc.Sim.State, worker, deskId).GetDict("required");
                StockTier = Mathf.Max(StockTier, req.GetInt(StockKind, 0));
            }
            sc.Section(2);
        }

        public void PickTargetPart(Menu080 sc, string kind, int value)
        {
            StockKind = kind;
            StockTier = value;
            UpgradeFeedback = "";
            sc.Refresh();
        }

        public void TargetTransaction(Menu080 sc, Dictionary<string, object> command)
        {
            var why = sc.Sim.StudioReason(command);
            if (string.IsNullOrEmpty(why) && sc.Sim.StudioAction(command))
            {
                UpgradeFeedback = command.GetString("op", "") == "stock"
                    ? sc.Tx("Parça depoya alındı; takmak için onayla.", "Part bought into inventory; confirm to fit it.")
                    : sc.Tx("Parça seçilen istasyona takıldı.", "Part fitted to the selected workstation.");
            }
            else
            {
                UpgradeFeedback = sc.TextReason(why);
            }
            sc.Refresh();
        }

        private void TargetUpgradeView(Menu080 sc, Transform p)
        {
            var box = Box(p, "TargetUpgrade", 28, 79, 884, 458, Card, ObsHairline);
            sc.Put($"{HybridPlanner.DeskName(sc, TargetDesk)}   /   {sc.Tx("Donanım yükseltmesi", "Equipment upgrade")}", 18, 14, 850, 46, 24, MenuStyle071.Ink, box);
            sc.Put(sc.Tx("Bu masaya takılacak parçayı seç. Depodaki parçayı takmak ücretsizdir.", "Choose a component for this desk. Fitting a part from inventory is free."), 18, 67, 849, 36, 17, MenuStyle071.Muted, box);

            var data = sc.Data();
            if (data.GetDict("items").GetDict(TargetDesk).GetString("kind", "") != "desk")
            {
                sc.Put(sc.Tx("Bu istasyon artık yok.", "This workstation no longer exists."), 18, 125, 840, 44, 19, MenuStyle071.Gold, box);
                sc.Btn("TargetBack", sc.Tx("Depoya dön", "Back to inventory"), () => SetShop(sc, true), 18, 330, 280, 46, false, box);
                return;
            }

            for (var i = 0; i < Fittable.Length; i++)
            {
                var key = Fittable[i];
                var current = StudioLayout.Component(data, TargetDesk, key);
                var nextTier = Mathf.Min(1 + current.GetInt("tier", -1), StudioLayout.C.GetDict("assets").GetDict(key).GetList("upgrades").Count);
                sc.Btn("TargetKind_" + key, sc.ProductName(key), () => PickTargetPart(sc, key, nextTier), 18 + i * 170, 119, 160, 46, key == StockKind, box);
            }

            var have = StudioLayout.Component(data, TargetDesk, StockKind);
            var actual = have.GetInt("tier", -1);
            var headline = $"{sc.ProductName(StockKind)}   /   {(actual < 0 ? sc.Tx("Takılı değil", "Not installed") : string.Format(sc.Tx("Takılı seviye {0}", "Installed tier {0}"), actual + 1))}";
            sc.Put(headline, 18, 184, 620, 36, 20, Sea, box);

            var count = 1 + StudioLayout.C.GetDict("assets").GetDict(StockKind).GetList("upgrades").Count;
            for (var i = 0; i < count; i++)
            {
                var tierIdx = i;
                sc.Btn($"TargetTier{i}", string.Format(sc.Tx("Seviye {0}", "Tier {0}"), i + 1), () => PickTargetPart(sc, StockKind, tierIdx), 18 + i * 154, 231, 143, 43, i == StockTier, box);
            }

            var spare = "";
            var depot = data.GetDict("depot");
            foreach (var kv in depot)
            {
                if (kv.Value is Dictionary<string, object> part && part.GetString("kind", "") == StockKind && part.GetInt("tier", 0) == StockTier)
                {
                    spare = kv.Key;
                    break;
                }
            }

            var cmd = string.IsNullOrEmpty(spare)
                ? new Dictionary<string, object> { ["op"] = "stock", ["kind"] = StockKind, ["tier"] = StockTier }
                : new Dictionary<string, object> { ["op"] = have.Count == 0 ? "install" : "upgrade", ["id"] = spare, ["desk"] = TargetDesk };

            var reason = StockTier <= actual ? "tier_upgrade" : sc.Sim.StudioReason(cmd);
            var state = !string.IsNullOrEmpty(spare)
                ? sc.Tx("Depoda var · Kurulum $0", "In stock · Install $0")
                : string.Format(sc.Tx("Depoda yok · Satın alma ${0}", "Out of stock · Purchase ${0}"), StudioLayout.Price(StockKind, StockTier));
            var hint = !string.IsNullOrEmpty(UpgradeFeedback) ? UpgradeFeedback : (string.IsNullOrEmpty(reason) ? state : sc.TextReason(reason));
            var fbLbl = sc.Put(hint, 18, 294, 840, 59, 17, (!string.IsNullOrEmpty(reason) && string.IsNullOrEmpty(UpgradeFeedback)) ? MenuStyle071.Gold : MenuStyle071.Ink, box);
            fbLbl.name = "TargetUpgradeFeedback";
            fbLbl.textWrappingMode = TextWrappingModes.Normal;

            var actText = !string.IsNullOrEmpty(spare)
                ? sc.Tx("Bu masaya tak", "Fit to this desk")
                : $"{sc.Tx("Depoya satın al", "Buy into inventory")}  ${StudioLayout.Price(StockKind, StockTier)}";
            var actBtn = sc.Btn("TargetUpgradeAction", actText, () => TargetTransaction(sc, cmd), 18, 375, 357, 48, true, box);
            actBtn.interactable = string.IsNullOrEmpty(reason);
            sc.Btn("TargetBack", sc.Tx("Depoya dön", "Back to inventory"), () => SetShop(sc, true), 390, 375, 228, 48, false, box);
        }

        public void BuyStock(Menu080 sc, Dictionary<string, object> action)
        {
            var before = new HashSet<string>(sc.Data().GetDict("depot").Keys, StringComparer.Ordinal);
            if (string.IsNullOrEmpty(sc.Sim.StudioReason(action)) && sc.Sim.StudioAction(action))
            {
                foreach (var id in sc.Data().GetDict("depot").Keys)
                {
                    if (!before.Contains(id))
                    {
                        InventoryId = id;
                        break;
                    }
                }
                StockOpen = false;
                InventoryNote = string.Format(sc.Tx("{0} depoya alındı. Kurulum ücretsiz.", "{0} added to inventory. Installation is free."), sc.ProductName(action.GetString("kind", "")));
            }
            sc.Refresh();
        }
    }
}
