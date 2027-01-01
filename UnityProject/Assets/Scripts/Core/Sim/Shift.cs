using System;
using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class Shift
    {
        public static readonly List<Dictionary<string, object>> Offers = new List<Dictionary<string, object>>
        {
            new Dictionary<string, object> { ["name"] = "Mahalle sitesi", ["fee"] = 480, ["hours"] = 3 },
            new Dictionary<string, object> { ["name"] = "Klinik randevu uygulaması", ["fee"] = 720, ["hours"] = 4 },
        };

        public const int MatureDayBonusPerSubscriber = 30;

        // Hook for unmigrated scripts/office/office_crew.gd (Faz 5 #10)
        public static Func<Dictionary<string, object>> OfficeCrewVacantRecord = () => new Dictionary<string, object> { ["mode"] = "vacant" };

        public Dictionary<string, object> State { get; set; }

        static Shift()
        {
            CoreHooks.EnsureInitialized();
        }

        public Shift() : this(new Dictionary<string, object>()) { }

        public Shift(Dictionary<string, object> state)
        {
            State = state ?? new Dictionary<string, object>();
            EnsureDefaults();
        }

        private void EnsureDefaults()
        {
            SetDefault("scenario", () => new Dictionary<string, object>());
            SetDefault("studio", () => new Dictionary<string, object>());
            SetDefault("office", () => new Dictionary<string, object>());
            SetDefault("bank_loans", () => new Dictionary<string, object>());
            SetDefault("product_studio", () => new Dictionary<string, object>());
            SetDefault("vps_hosting", () => new Dictionary<string, object>());
            SetDefault("modular_racks", () => new Dictionary<string, object>());
            SetDefault("prepaid_contracts", () => new Dictionary<string, object>());
            SetDefault("annual_fairs", () => new Dictionary<string, object>());
            SetDefault("tech_evolution", () => new Dictionary<string, object>());
            SetDefault("growth_history", () => new List<object>());
            SetDefault("annual_report", () => new Dictionary<string, object>());
            SetDefault("office_style", () => new Dictionary<string, object>());
            SetDefault("macro_economy", () => new Dictionary<string, object>());
            SetDefault("crisis_director", () => new Dictionary<string, object>());
            SetDefault("insolvency", () => new Dictionary<string, object>());
            SetDefault("ceo_policies", () => new Dictionary<string, object>());
            SetDefault("guide_mode", () => "expanded");
            SetDefault("milestones", () => new Dictionary<string, object>());
            SetDefault("cash_days", () => new Dictionary<string, object> { ["today"] = new Dictionary<string, object>() });
            SetDefault("calendar_archive", () => new Dictionary<string, object>());
            SetDefault("asset_usage_archive", () => new Dictionary<string, object>());
            SetDefault("calendar_collections", () => new Dictionary<string, object>());
            SetDefault("founder", () => new Dictionary<string, object>());
            SetDefault(ProductIdentity.Key, () => new Dictionary<string, object>());
            SetDefault("hires", () => new Dictionary<string, object>());
            SetDefault("roster", () => new List<object>());
            SetDefault("hr", () => new Dictionary<string, object>());
            SetDefault("hr_revision", () => 0);
            SetDefault("staff_books", () => new Dictionary<string, object>());
            SetDefault("salary_bridge", () => new Dictionary<string, object>());
            SetDefault("staff_builds", () => new Dictionary<string, object>());
            SetDefault("continued", () => new Dictionary<string, object>());
            SetDefault("team", () => new Dictionary<string, object>());
            SetDefault("hosts", () => new Dictionary<string, object>());
            SetDefault("management", () => new Dictionary<string, object>());
            SetDefault("cash", () => 900);
            SetDefault("time", () => 8);
            SetDefault("phase", () => 0);
            SetDefault("board_log", () => new Dictionary<string, object>());
            SetDefault("board_invoice", () => "");
            SetDefault("selected", () => -1);
            SetDefault("remaining", () => 0);
            SetDefault("role", () => false);
            SetDefault("product", () => false);
            SetDefault("trust", () => 100);
            SetDefault("sales", () => 0);
            SetDefault("capacity", () => 0);
            SetDefault("load", () => 0);
            SetDefault("subscribers", () => new Dictionary<string, object>());
            SetDefault("company_events", () => new Dictionary<string, object>());
            SetDefault("invoice", () => 0);
            SetDefault("queue", () => 0);
            SetDefault("response", () => 0);
            SetDefault("recovery", () => 0);
            SetDefault("backup", () => 0);
            SetDefault("lost", () => 0);
            SetDefault("pending_mode", () => -1);
            SetDefault("pending_fault", () => true);
            SetDefault("day", () => 1);
            SetDefault("staff", () => 0);
            SetDefault("feature", () => 0);
            SetDefault("support_done", () => 0);
            SetDefault("payroll_paid", () => 0);
            SetDefault("headline", () => "İlk faturayı kesmek için bir müşteri işi seç.");
            SetDefault("hosting_offer", () => 0);
            SetDefault("rack_owned", () => false);
            SetDefault("uplink", () => false);
            SetDefault("hosting_net", () => 0);
            SetDefault("hosting_served", () => 0);
            SetDefault("archive_product", () => false);
            SetDefault("managed_db", () => false);
            SetDefault("archive_restored", () => 0);
            SetDefault("unit_tier", () => -1);
            SetDefault("rack_tier", () => -1);
            SetDefault("cooler_tier", () => -1);
            SetDefault("net_tier", () => -1);
            SetDefault("gear_enabled", () => false);
            SetDefault("portfolio", () => new Dictionary<string, object>());
            SetDefault("migration", () => new Dictionary<string, object>());
            SetDefault("week", () => new Dictionary<string, object>());
            SetDefault("sustain", () => new Dictionary<string, object>());
            SetDefault("growth", () => new Dictionary<string, object>());
            SetDefault("operator", () => new Dictionary<string, object>());
            SetDefault("site", () => new Dictionary<string, object>());
            SetDefault("rival", () => new Dictionary<string, object>());
            SetDefault("goal", () => new Dictionary<string, object>());
            State["MATURE_DAY_BONUS_PER_SUBSCRIBER"] = MatureDayBonusPerSubscriber;
        }

        private void SetDefault(string key, Func<object> factory)
        {
            if (!State.ContainsKey(key)) State[key] = factory();
        }

        private Dictionary<string, object> Dict(string key)
        {
            if (!State.TryGetValue(key, out var obj) || obj is not Dictionary<string, object> d)
            {
                d = new Dictionary<string, object>();
                State[key] = d;
            }
            return d;
        }

        private List<object> List(string key)
        {
            if (!State.TryGetValue(key, out var obj) || obj is not List<object> l)
            {
                l = new List<object>();
                State[key] = l;
            }
            return l;
        }

        // Typed properties backed directly by State (single source of truth)
        public Dictionary<string, object> Scenario { get => Dict("scenario"); set => State["scenario"] = value; }
        public Dictionary<string, object> Studio { get => Dict("studio"); set => State["studio"] = value; }
        public Dictionary<string, object> Office { get => Dict("office"); set => State["office"] = value; }
        public Dictionary<string, object> ProductStudioBook { get => Dict("product_studio"); set => State["product_studio"] = value; }
        public Dictionary<string, object> VpsHostingBook { get => Dict("vps_hosting"); set => State["vps_hosting"] = value; }
        public Dictionary<string, object> ModularRacksBook { get => Dict("modular_racks"); set => State["modular_racks"] = value; }
        public Dictionary<string, object> PrepaidContractsBook { get => Dict("prepaid_contracts"); set => State["prepaid_contracts"] = value; }
        public Dictionary<string, object> TechEvolutionBook { get => Dict("tech_evolution"); set => State["tech_evolution"] = value; }
        public Dictionary<string, object> OfficeStyle { get => Dict("office_style"); set => State["office_style"] = value; }
        public Dictionary<string, object> MacroEconomyBook { get => Dict("macro_economy"); set => State["macro_economy"] = value; }
        public Dictionary<string, object> CrisisDirectorBook { get => Dict("crisis_director"); set => State["crisis_director"] = value; }
        public Dictionary<string, object> InsolvencyBook { get => Dict("insolvency"); set => State["insolvency"] = value; }
        public string GuideMode { get => State.GetString("guide_mode", "expanded"); set => State["guide_mode"] = value; }
        public Dictionary<string, object> MilestonesBook { get => Dict("milestones"); set => State["milestones"] = value; }
        public Dictionary<string, object> CashDays { get => Dict("cash_days"); set => State["cash_days"] = value; }
        public Dictionary<string, object> CalendarArchive { get => Dict("calendar_archive"); set => State["calendar_archive"] = value; }
        public Dictionary<string, object> CalendarCollections { get => Dict("calendar_collections"); set => State["calendar_collections"] = value; }
        public Dictionary<string, object> Founder { get => Dict("founder"); set => State["founder"] = value; }
        public Dictionary<string, object> Hires { get => Dict("hires"); set => State["hires"] = value; }
        public List<object> Roster { get => List("roster"); set => State["roster"] = value; }
        public Dictionary<string, object> Hr { get => Dict("hr"); set => State["hr"] = value; }
        public int HrRevision { get => State.GetInt("hr_revision", 0); set => State["hr_revision"] = value; }
        public Dictionary<string, object> StaffBooks { get => Dict("staff_books"); set => State["staff_books"] = value; }
        public Dictionary<string, object> SalaryBridge { get => Dict("salary_bridge"); set => State["salary_bridge"] = value; }
        public Dictionary<string, object> StaffBuilds { get => Dict("staff_builds"); set => State["staff_builds"] = value; }
        public Dictionary<string, object> Continued { get => Dict("continued"); set => State["continued"] = value; }
        public Dictionary<string, object> Team { get => Dict("team"); set => State["team"] = value; }
        public Dictionary<string, object> Hosts { get => Dict("hosts"); set => State["hosts"] = value; }
        public Dictionary<string, object> Management { get => Dict("management"); set => State["management"] = value; }
        public int Cash { get => State.GetInt("cash", 900); set => State["cash"] = value; }
        public int Time { get => State.GetInt("time", 8); set => State["time"] = value; }
        public int Phase { get => State.GetInt("phase", 0); set => State["phase"] = value; }
        public Dictionary<string, object> BoardLog { get => Dict("board_log"); set => State["board_log"] = value; }
        public int Selected { get => State.GetInt("selected", -1); set => State["selected"] = value; }
        public int Remaining { get => State.GetInt("remaining", 0); set => State["remaining"] = value; }
        public bool Role { get => State.GetBool("role", false); set => State["role"] = value; }
        public bool Product { get => State.GetBool("product", false); set => State["product"] = value; }
        public int Trust { get => State.GetInt("trust", 100); set => State["trust"] = value; }
        public int Sales { get => State.GetInt("sales", 0); set => State["sales"] = value; }
        public int Capacity { get => State.GetInt("capacity", 0); set => State["capacity"] = value; }
        public int Load { get => State.GetInt("load", 0); set => State["load"] = value; }
        public Dictionary<string, object> Subscribers { get => Dict("subscribers"); set => State["subscribers"] = value; }
        public Dictionary<string, object> CompanyEventsBook { get => Dict("company_events"); set => State["company_events"] = value; }
        public int Invoice { get => State.GetInt("invoice", 0); set => State["invoice"] = value; }
        public int Queue { get => State.GetInt("queue", 0); set => State["queue"] = value; }
        public int Response { get => State.GetInt("response", 0); set => State["response"] = value; }
        public int Recovery { get => State.GetInt("recovery", 0); set => State["recovery"] = value; }
        public int Backup { get => State.GetInt("backup", 0); set => State["backup"] = value; }
        public int Lost { get => State.GetInt("lost", 0); set => State["lost"] = value; }
        public int PendingMode { get => State.GetInt("pending_mode", -1); set => State["pending_mode"] = value; }
        public bool PendingFault { get => State.GetBool("pending_fault", true); set => State["pending_fault"] = value; }
        public int Day { get => State.GetInt("day", 1); set => State["day"] = value; }
        public int Staff { get => State.GetInt("staff", 0); set => State["staff"] = value; }
        public int Feature { get => State.GetInt("feature", 0); set => State["feature"] = value; }
        public int SupportDone { get => State.GetInt("support_done", 0); set => State["support_done"] = value; }
        public int PayrollPaid { get => State.GetInt("payroll_paid", 0); set => State["payroll_paid"] = value; }
        public string Headline { get => State.GetString("headline", ""); set => State["headline"] = value; }
        public bool RackOwned { get => State.GetBool("rack_owned", false); set => State["rack_owned"] = value; }
        public bool Uplink { get => State.GetBool("uplink", false); set => State["uplink"] = value; }
        public bool ManagedDb { get => State.GetBool("managed_db", false); set => State["managed_db"] = value; }
        public int UnitTier { get => State.GetInt("unit_tier", -1); set => State["unit_tier"] = value; }
        public int RackTier { get => State.GetInt("rack_tier", -1); set => State["rack_tier"] = value; }
        public int CoolerTier { get => State.GetInt("cooler_tier", -1); set => State["cooler_tier"] = value; }
        public bool GearEnabled { get => State.GetBool("gear_enabled", false); set => State["gear_enabled"] = value; }
        public Dictionary<string, object> Migration { get => Dict("migration"); set => State["migration"] = value; }
        public Dictionary<string, object> Week { get => Dict("week"); set => State["week"] = value; }
        public Dictionary<string, object> Sustain { get => Dict("sustain"); set => State["sustain"] = value; }
        public Dictionary<string, object> Growth { get => Dict("growth"); set => State["growth"] = value; }
        public Dictionary<string, object> Operator { get => Dict("operator"); set => State["operator"] = value; }
        public Dictionary<string, object> Site { get => Dict("site"); set => State["site"] = value; }
        public Dictionary<string, object> Rival { get => Dict("rival"); set => State["rival"] = value; }
        public Dictionary<string, object> Goal { get => Dict("goal"); set => State["goal"] = value; }

        public void RecordCash(string key, int amount)
        {
            if (amount <= 0 || Office.IsEmpty() || Phase > 9) return;
            var today = CashDays.GetDict("today");
            if (!CashDays.ContainsKey("today")) CashDays["today"] = today;
            today[key] = today.GetInt(key, 0) + amount;
        }

        public void CloseCashDay()
        {
            CashDays = new Dictionary<string, object>
            {
                ["previous"] = CashDays.GetDict("today"),
                ["today"] = new Dictionary<string, object>(),
            };
        }

        public bool BetweenBooks()
        {
            return Phase == 20 || Phase == 22 || Phase == 25 || Phase == 29 || Phase == 30
                || Phase == 32 || Phase == 33 || Phase == 35 || Phase == 36 || Phase == 39 || Phase == 40;
        }

        private void RecordCollection(int before, int period)
        {
            int paid = CalendarLedger.Collect(State, Math.Max(0, Cash - before));
            if (paid > 0)
            {
                string pk = period.ToString();
                CalendarCollections[pk] = CalendarCollections.GetInt(pk, 0) + paid;
            }
        }

        public int WageBalance()
        {
            if (!Continued.IsEmpty()) return Continued.GetInt("debt", 0) + Team.GetInt("salary_debt", 0);
            if (Team.ContainsKey("salary_debt")) return Team.GetInt("salary_debt", 0) + Goal.GetInt("debt", 0);
            foreach (var b in new[] { Goal, Rival, Site, Operator, Growth, Sustain, Week })
            {
                if (!b.IsEmpty())
                {
                    if (b.ContainsKey("debt")) return b.GetInt("debt", 0);
                    if (b.ContainsKey("arrears")) return b.GetInt("arrears", 0);
                    return b.GetInt("salary_due", 0);
                }
            }
            return SalaryBridge.GetInt("due", Office.GetInt("wages_due", 0));
        }

        public List<Dictionary<string, object>> Employees()
        {
            return Hiring.Members(Roster, Role, Staff > 0, Hr);
        }

        public int CountRole(string key)
        {
            return Employees().Count(e => e != null && e.GetString("role", "") == key);
        }

        public int NextCandidateIndex(string key)
        {
            int total = 0;
            foreach (var e in Hiring.Members(Roster, Role, Staff > 0))
                if (e != null && e.GetString("role", "") == key) total += 1;
            return total;
        }

        public string PlantHostActionReason(string a)
        {
            return Team.IsEmpty()
                ? HostRoom.Reason(Hosts, a, Cash)
                : TeamShift.Reason(Team, Hosts, "room|" + a, Cash);
        }

        public bool PlantMount(string host, string id)
        {
            if ((host != "annex" && host != "rack") || Studio.IsEmpty() || !PhysicalPlant.Mounted(Studio, id)) return false;
            if (Hosts.IsEmpty() && !OpenHosts()) return false;
            string a = PhysicalPlant.Bound(Hosts, "annex");
            string b = PhysicalPlant.Bound(Hosts, "rack");
            if ((host == "annex" ? a : b) == id) return false;
            if (host == "annex") a = id;
            else b = id;
            string action = PhysicalPlant.Snapshot(Studio, a, b);
            return PlantHostActionReason(action) == "" && HostAction(action);
        }

        public string PlantChange(Dictionary<string, object> d)
        {
            if (!Hosts.ContainsKey("plant")) return "";
            string a = PhysicalPlant.Bound(Hosts, "annex");
            string b = PhysicalPlant.Bound(Hosts, "rack");
            if (a == "-" && b == "-") return "";
            if (!PhysicalPlant.Mounted(d, a) || !PhysicalPlant.Mounted(d, b)) return "plant_in_use";
            string old = PhysicalPlant.Snapshot(Studio, a, b, 0);
            string cur = PhysicalPlant.Snapshot(d, a, b, 0);
            return old == cur ? "" : PhysicalPlant.Snapshot(d, a, b);
        }

        private static bool VecFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

        private Dictionary<string, bool> LayoutUnreachable(Dictionary<string, object> d)
        {
            var entry = new Vector3(0f, 0f, 2.64f);
            var grid = StudioNavigation.MakeGrid(d, entry);
            var blocked = new Dictionary<string, bool>();
            if (!StudioNavigation.Open(d, entry, entry)) blocked["entry"] = true;
            if (d.GetBool("annex_floor", false) && !StudioNavigation.Reachable(grid, entry, new Vector3(3.84f, 0f, 0.24f)))
                blocked["annex_door"] = true;
            var room = StudioLayout.Rect(d.GetList("room"));
            if (room.HasArea() && !StudioNavigation.RoomEntryReachable(d, entry, grid))
                blocked["plant_door"] = true;
            foreach (var kv in d.GetDict("items"))
            {
                if (kv.Value is not Dictionary<string, object> e) continue;
                string kind = e.GetString("kind", "");
                if (kind == "desk" && !VecFinite(StudioNavigation.SeatSpot(d, entry, e, false, grid))) blocked[kv.Key] = true;
                else if (StudioNavigation.ServiceKind(kind) && !VecFinite(StudioNavigation.ServiceSpot(d, entry, e, false, grid))) blocked[kv.Key] = true;
                else if (kind == "coffee" && !VecFinite(StudioNavigation.InteractionSpot(d, entry, e))) blocked[kv.Key] = true;
            }
            return blocked;
        }

        private bool RegisterOwned(Dictionary<string, object> d, string id)
        {
            var baseline = LayoutUnreachable(d);
            foreach (var cell in StudioLayout.OwnedPositions(d, id))
            {
                var atList = new List<object> { cell.X, cell.Y };
                var a = new Dictionary<string, object> { ["op"] = "own", ["id"] = id, ["at"] = atList };
                var e = StudioLayout.OwnedEntry(d, id, atList);
                if (e.IsEmpty()) continue;
                var trial = StudioLayout.Draft(d);
                trial.GetDict("items")[id] = e;
                var blocked = LayoutUnreachable(trial);
                bool worse = false;
                foreach (var k in blocked.Keys)
                {
                    if (!baseline.ContainsKey(k)) { worse = true; break; }
                }
                if (!worse) return StudioLayout.Apply(d, a, 0);
            }
            return false;
        }

        public bool EnsureLayoutScope()
        {
            bool passive = Studio.IsEmpty() && Office.IsEmpty() && Founder.IsEmpty();
            if (Studio.IsEmpty()) Studio = StudioLayout.Seed();
            if (!Studio.ContainsKey("scope"))
                StudioLayout.Apply(Studio, new Dictionary<string, object> { ["op"] = "scope", ["passive"] = passive }, 0);

            var ids = new List<string>();
            if (Founder.IsEmpty())
                ids.AddRange(new[] { "legacy_desk", "legacy_pc", "legacy_coffee", "decor_rug", "decor_plant", "decor_cabinet" });
            bool showDefault = !GearEnabled && (Founder.IsEmpty() || RackOwned);
            if (showDefault || RackTier >= 0) ids.Add("office_rack");
            if (showDefault || UnitTier >= 0) ids.Add("office_unit");
            if (showDefault || CoolerTier >= 0) ids.Add("office_cooler");
            if (OperationsSite().GetInt("room", 0) > 0)
            {
                if (!Studio.GetBool("annex_floor", false))
                    StudioLayout.Apply(Studio, new Dictionary<string, object> { ["op"] = "annex_floor" }, 0);
                ids.Add("annex_rack");
                ids.Add("annex_cooler");
                if (Hosts.GetBool("rack", false)) ids.Add("annex_rack2");
                string extra = Hosts.GetString("extra", "");
                if (extra == "wall" || extra == "tower") ids.Add("annex_extra");
            }
            bool ready = true;
            var items = Studio.GetDict("items");
            foreach (var id in ids)
                if (!items.ContainsKey(id) && !RegisterOwned(Studio, id)) ready = false;
            return ready;
        }

        public bool FixtureSpace(List<string> ids)
        {
            if (Studio.GetInt("scope", 0) != 1) return true;
            var floor = StudioLayout.Draft(Studio);
            var items = floor.GetDict("items");
            foreach (var id in ids)
            {
                if (!items.ContainsKey(id) && !RegisterOwned(floor, id))
                {
                    Headline = "Cihaz için erişilebilir alan yok. İnşa modunda yer aç; ödeme alınmadı.";
                    return false;
                }
            }
            return true;
        }

        private bool AnnexPurchaseSpace(string a)
        {
            if ((a != "rack" && a != "tower" && a != "wall") || !Studio.GetBool("annex_floor", false)) return true;
            return FixtureSpace(new List<string> { a == "rack" ? "annex_rack2" : "annex_extra" });
        }

        private Dictionary<string, object> StudioOrder(Dictionary<string, object> order)
        {
            var a = order.Duplicate(true);
            a.Remove("charge");
            a.Remove("freeform");
            string op = a.GetString("op", "");
            string kind = a.GetString("kind", "");
            if (op == "template_save" || op == "template_batch") a["unified"] = true;
            if (op == "move") kind = Studio.GetDict("items").GetDict(a.GetString("id", "")).GetString("kind", "");
            if (op == "install") kind = Studio.GetDict("depot").GetDict(a.GetString("id", "")).GetString("kind", "");
            if (op == "room" || ((op == "put" || op == "move" || op == "install") && (kind == "rack" || kind == "ac")))
                a["freeform"] = 1;
            a.Remove("use");
            a.Remove("day");
            a.Remove("legacy_day");
            if (op == "put" || op == "template_batch" || op == "place_blueprint" || op == "store" || op == "install" || op == "upgrade" || op == "upgrade_desk" || op == "sell" || op == "stock")
                a["day"] = CompanyInventory.Day(State);
            if (op == "store" || op == "install" || op == "upgrade" || op == "upgrade_desk" || op == "sell")
                a["legacy_day"] = CompanyInventory.Epoch(State);
            if (op == "sell")
                a["use"] = CompanyInventory.Snapshot(State, a.GetString("id", ""));
            return a;
        }

        public int StudioAmount(Dictionary<string, object> order)
        {
            var data = Studio.IsEmpty() ? StudioLayout.Seed() : Studio;
            var a = StudioOrder(order);
            if (StudioLayout.Reason(data, a, 100000) != "") return 0;
            return StudioLayout.Amount(data, a);
        }

        public string StudioReason(Dictionary<string, object> order) => StudioReasonInternal(StudioOrder(order));

        private string StudioReasonInternal(Dictionary<string, object> a)
        {
            string op = a.GetString("op", "");
            if (op == "event_stock") return "unknown";
            if (op == "scope" || op == "own" || op == "annex_floor") return "owned_fixture";
            var data = Studio.IsEmpty() ? StudioLayout.Seed() : Studio;
            if ((op == "power" || op == "fault") && data.GetDict("items").GetDict(a.GetString("id", "")).GetString("kind", "") == "rack" && !(Phase == 8 && Product))
                return "unknown";

            bool activePlant = PhysicalPlant.Bound(Hosts, "annex") != "-" || PhysicalPlant.Bound(Hosts, "rack") != "-";
            if (activePlant && op == "room" && StudioLayout.IsShape(a.GetValueOrDefault("rect"), 4))
                if (!StudioLayout.Rect(a.GetList("rect")).Encloses(StudioLayout.Rect(data.GetList("room")))) return "plant_in_use";
            if (activePlant && op == "remove_room" && a.GetString("id", "") == "legacy") return "plant_in_use";
            if (activePlant && op == "resize_room" && a.GetString("id", "") == "legacy" && StudioLayout.IsRoomRectShape(a.GetValueOrDefault("rect")))
                if (!StudioLayout.Rect(a.GetList("rect")).Encloses(StudioLayout.Rect(data.GetList("room")))) return "plant_in_use";

            string why = StudioLayout.Reason(data, a, Cash);
            if (why != "") return why;
            if (op == "store" || op == "remove" || op == "sell" || op == "bulldoze")
            {
                var leaving = op == "bulldoze" ? a.GetList("items") : new List<object> { a.GetString("id", "") };
                if (leaving.Any(id => ModularRacks.FilledU(State, id.ToString()) > 0)) return "rack_filled";
            }

            if (activePlant && op == "move")
            {
                var device = data.GetDict("items").GetDict(a.GetString("id", ""));
                if (device.GetString("kind", "") == "ac" && StudioLayout.Rect(data.GetList("room")).Encloses(StudioLayout.Footprint(device)))
                {
                    var target = device.Duplicate(false);
                    target["pos"] = a["pos"];
                    target["rot"] = a["rot"];
                    if (!StudioLayout.Rect(data.GetList("room")).Encloses(StudioLayout.Footprint(target))) return "plant_in_use";
                }
            }
            if (op == HybridDesk.OP && Phase > 8 && a.GetString("worker", "") != "") return "hybrid_window";
            if ((op == "assign" || op == HybridDesk.OP) && a.GetString("worker", "") != "")
            {
                string wid = a.GetString("worker", "");
                if (!Employees().Any(e => e.GetString("id", "") == wid)) return "not_hired";
            }

            int cost = StudioLayout.Amount(data, a);
            if (cost > 0 && Office.GetString("job", "") == "product" && Cash - cost < 180) return "product_reserve";
            if (cost > 0 && Phase == 8 && Cash - cost < DailyWages()) return "wage_reserve";
            if (cost != 0 && Phase >= 20 && !OpenCompany.Eligible(Phase, Goal))
            {
                bool eqReceipt = (op == "put" && StudioLayout.StationPurchase(a.GetString("kind", "")))
                    || op == "template_batch" || op == "place_blueprint" || op == "sell" || op == "upgrade" || op == "upgrade_desk" || op == "stock";
                if (!BetweenBooks() || !eqReceipt) return "studio_busy_book";
            }

            bool isLayoutOp = op == "room" || op == "add_room" || op == "resize_room" || op == "remove_room"
                || op == "put" || op == "remove" || op == "move" || op == "power" || op == "fault"
                || op == "template_batch" || op == "place_blueprint" || op == "store" || op == "install"
                || op == "upgrade" || op == "upgrade_desk" || op == "sell" || op == "stock";

            if (HiringWindowClosed() && (op == "assign" || op == "move" || op == "put" || op == "remove" || op == "room" || op == "add_room" || op == "resize_room" || op == "remove_room" || op == "template_batch" || op == "place_blueprint" || op == "store" || op == "install" || op == "upgrade" || op == "upgrade_desk"))
            {
                int period = Hiring.Book(Phase);
                var before = StaffHistory.Snapshot(Employees(), Hires, period, data);
                var trial = StudioLayout.Draft(data);
                if (!StudioLayout.Apply(trial, a, Cash)) return "occupied";
                if (JsonHelper.Stringify(before) != JsonHelper.Stringify(StaffHistory.Snapshot(Employees(), Hires, period, trial))) return "booked_station";
            }

            var after = new Dictionary<string, object>();
            if (isLayoutOp)
            {
                after = StudioLayout.Draft(data);
                if (!StudioLayout.Apply(after, a, Cash)) return "occupied";
                string change = PlantChange(after);
                if (change == "plant_in_use") return change;
                if (change != "" && PlantHostActionReason(change) != "") return "plant_busy";
            }
            if (!Founder.IsEmpty() && Phase <= 8 && (op == "room" || op == "add_room" || op == "resize_room" || op == "put" || op == "remove" || op == "template_batch" || op == "place_blueprint" || op == "sell" || op == "store" || op == "install" || op == "upgrade" || op == "upgrade_desk" || op == "stock"))
            {
                bool haveDesk = false;
                bool havePc = false;
                foreach (var pool in new[] { after.GetDict("items"), after.GetDict("depot") })
                {
                    foreach (var obj in pool.Values)
                    {
                        if (obj is not Dictionary<string, object> item) continue;
                        string k = item.GetString("kind", "");
                        if (k == "desk") haveDesk = true;
                        if (k == "pc") havePc = true;
                    }
                }
                int reserve = (haveDesk ? 0 : StudioLayout.Price("desk")) + (havePc ? 0 : StudioLayout.Price("pc"));
                bool lostCore = (op == "remove" && (data.GetDict("items").GetDict(a.GetString("id", "")).GetString("kind", "") is "desk" or "pc"))
                    || (op == "sell" && (data.GetDict("depot").GetDict(a.GetString("id", "")).GetString("kind", "") is "desk" or "pc"));
                if (Cash - cost < reserve && (cost > 0 || lostCore)) return "desk_reserve";
            }
            if (op == "room" || op == "add_room" || op == "resize_room" || op == "remove_room" || op == "move" || op == "put" || op == "template_batch" || op == "place_blueprint" || op == "store" || op == "install" || op == "upgrade" || op == "upgrade_desk")
                return StudioNavigation.Certified(after);
            return "";
        }

        public bool StudioAction(Dictionary<string, object> order)
        {
            var a = StudioOrder(order);
            if (StudioReasonInternal(a) != "") return false;
            var data = Studio.IsEmpty() ? StudioLayout.Seed() : Studio;
            var trial = StudioLayout.Draft(data);
            int cost = StudioLayout.Amount(data, a);
            bool attach = cost != 0 && OpenCompany.Eligible(Phase, Goal);
            if (!StudioLayout.Apply(trial, a, Cash, attach)) return false;
            string change = Hosts.ContainsKey("plant") ? PlantChange(trial) : "";
            if (attach)
            {
                if (!OpenCompanyContinuation() || !CompanyPost($"studio|{data.GetList("log").Count}|{cost}")) return false;
            }
            Studio = trial;
            ModularRacks.DropMissing(State);
            if (!attach)
            {
                Cash -= cost;
                RecordCash(cost > 0 ? "equipment" : "resale", Math.Abs(cost));
                if (cost < 0)
                {
                    if (Phase <= 9 && Office.ContainsKey("wages_due"))
                        OfficeClock.SettleWages(State);
                    if (Phase > 20 && BetweenBooks()) RecordCollection(Cash + cost, Hiring.Book(Phase));
                    else CalendarLedger.Collect(State, -cost);
                }
                if (cost != 0 && Phase >= 21 && BetweenBooks())
                    StaffBuilds[(Studio.GetList("log").Count - 1).ToString()] = new List<object> { Hiring.Book(Phase), cost };
            }
            if (change != "") return HostAction(change);
            return true;
        }

        public bool OpenCompanyContinuation()
        {
            if (!Continued.IsEmpty()) return true;
            if (!OpenCompany.Eligible(Phase, Goal)) return false;
            Continued = OpenCompany.Begin(Goal, Site, Role, Staff > 0, CompanyPoint());
            OpenCompany.CarryStaff(Continued, Employees(), Hires);
            if (!Team.IsEmpty() && !Team.GetBool("continuing", false)) TeamAction("continue_operations");
            return true;
        }

        public List<object> CompanyPoint()
        {
            if (!Team.IsEmpty()) return new List<object> { 3, Team.GetList("log").Count };
            if (!Hosts.IsEmpty()) return new List<object> { 2, OpenCompanyReplay.CountHosts(Hosts.GetList("log")) };
            if (!Management.IsEmpty()) return new List<object> { 1, Management.GetList("log").Count };
            return new List<object> { 0, 0 };
        }

        public Dictionary<string, object> OperationsSite() => OpenCompany.ViewSite(Continued, Site);
        public Dictionary<string, object> OperatingGoal() => OpenCompany.ViewGoal(Continued, Goal);

        public string CompanyReason(string a)
        {
            if (a == "handoff" && !OperatingGoal().GetBool("inc", false)) return "customer_needed";
            if ((a == "work" || a == "idle") && !Management.IsEmpty() && !Management.GetBool("closed", false)) return "management_open";
            string action = a;
            if ((a == "work" || a == "idle") && Team.ContainsKey("market"))
            {
                action = "hybrid_" + a;
                string why = TeamShift.Reason(Team, Hosts, "consult_tick|" + a, Cash);
                if (why != "") return why;
            }
            return OpenCompany.Reason(Continued, action, Cash);
        }

        public bool CompanyAction(string a)
        {
            if (a.StartsWith("studio|") || a.StartsWith("hire_person|") || a.StartsWith("hr|")) return false;
            return CompanyPost(a);
        }

        private bool CompanyPost(string a)
        {
            if (CompanyReason(a) != "") return false;
            var busy = TeamShift.BusyPeople(Team);
            int workDate = TechnicalWorkday();
            string action = a;
            if ((a == "work" || a == "idle") && Team.ContainsKey("market"))
            {
                if (!TeamAction("consult_tick|" + a)) return false;
                action = "hybrid_" + a;
            }
            int startCash = Cash;
            int before = OpenCompany.Delta(Continued);
            var point = CompanyPoint();
            Action<string> recordWork = desk =>
            {
                CompanyInventory.RecordUse(State, desk, 60.0);
                HrContribute(Studio.GetDict("items").GetDict(desk).GetString("worker", ""), workDate, 60.0);
            };
            if (!OpenCompany.Apply(Continued, action, Cash, Convert.ToInt32(point[0]), Convert.ToInt32(point[1]), Employees(), Studio, Roster.Count > 0, busy, recordWork))
                return false;
            if (OpenCompany.Tick(action) && !action.StartsWith("hybrid_"))
                CompanyInventory.RecordUtilities(State, 60.0);
            if (a == "cancel" && Continued.GetDict("last").GetBool("unpaid", false))
                Trust = Math.Max(0, Trust - 5);
            Cash += OpenCompany.Delta(Continued) - before;
            if (a == "close") Cash -= OpenCompany.SettleTechnicalReceipt(Continued, Team, Cash);
            RecordCollection(startCash, 43);
            return true;
        }

        public int TechnicalWorkday()
        {
            int shared = Continued.GetInt("hybrid_hours", 0);
            int hours = Team.GetInt("hour", 0) + Continued.GetInt("period", 0) * 4 + Continued.GetInt("elapsed", 0) - shared;
            return Math.Max(Day, CalendarArchive.GetInt("last_day", 0)) + 100 + Math.Max(0, hours) / 8;
        }

        public bool TeamAction(string a)
        {
            int workDate = TechnicalWorkday();
            if (a.StartsWith("room|") && !AnnexPurchaseSpace(a.Substring("room|".Length))) return false;
            int startCash = Cash;
            int before = Team.GetInt("spent", 0) + Hosts.GetInt("spent", 0) - Team.GetDict("market").GetInt("revenue", 0);
            if (!TeamShift.ApplyLive(Team, Hosts, a, Cash, ManagedDb, OperatingGoal(), Employees(), Studio, Roster.Count > 0))
                return false;
            if (a == "tick" || a.StartsWith("consult_tick|"))
            {
                CompanyInventory.RecordTechnicalHour(State);
                var teamStaff = Team.GetDict("staff");
                foreach (var kv in Team.GetDict("last"))
                {
                    string who = teamStaff.GetDict(kv.Key).GetString("personal", "");
                    if (who != "" && kv.Value != null && Convert.ToDouble(kv.Value) > 0.0)
                        HrContribute(who, workDate, 60.0);
                }
            }
            Cash -= Team.GetInt("spent", 0) + Hosts.GetInt("spent", 0) - Team.GetDict("market").GetInt("revenue", 0) - before;
            RecordCollection(startCash, 43);
            return true;
        }

        public bool OpenHosts()
        {
            if (!Hosts.IsEmpty()) return true;
            Hosts = HostRoom.Seed(OperatingGoal(), Management);
            return !Hosts.IsEmpty();
        }

        public bool HostAction(string a)
        {
            if (!Team.IsEmpty()) return TeamAction("room|" + a);
            if (!AnnexPurchaseSpace(a) || !HostRoom.Apply(Hosts, a, Cash)) return false;
            if (a == "hour") CompanyInventory.RecordUtilities(State, 60.0);
            Cash -= HostRoom.PRICE.GetInt(a, 0);
            return true;
        }

        public Dictionary<string, object> LastSubscriptionReceipt()
        {
            int closed = Subscribers.GetInt("closed_day", 0);
            if (closed <= 0) return new Dictionary<string, object>();
            int amount = Subscribers.GetInt("last_gross", 0);
            var services = Subscribers.GetDict("managed").GetDict("last");
            if (services.GetInt("day", 0) == closed && services.GetBool("settled", false))
                amount += services.GetInt("managed_db", 0) + services.GetInt("booking_premium", 0);
            var products = Subscribers.GetDict("product_portfolio");
            if (products.GetInt("closed_day", 0) == closed)
            {
                foreach (var lObj in products.GetDict("lines").Values)
                    if (lObj is Dictionary<string, object> line) amount += line.GetInt("last_gross", 0);
            }
            if (VpsHostingBook.GetInt("closed_day", 0) == closed)
                amount += VpsHostingBook.GetInt("last_gross", 0);
            return new Dictionary<string, object> { ["day"] = closed, ["amount"] = amount };
        }

        public bool HasSubscriptionExtension() => SaasSubscribers.HasExtension(Subscribers);

        public void Offer(int index)
        {
            if (Phase != 0 || Office.GetString("job", "") != "" || index < 0 || index >= Offers.Count) return;
            Selected = index;
            Remaining = Offers[index].GetInt("hours", 0);
            Headline = "Teslim etmek için çalışma saati ayır.";
            Phase = 1;
            if (!Office.IsEmpty()) OfficeClock.BindContract(State, "client", index);
        }

        public void Work(bool clockManaged = false)
        {
            if (Phase != 1 || (!clockManaged && Time <= 0)) return;
            if (!clockManaged) Time -= 1;
            Remaining -= 1;
            if (Remaining == 0)
            {
                int fee = Offers[Selected].GetInt("fee", 0);
                Cash += fee;
                RecordCash("consulting", fee);
                Invoice = fee;
                Headline = $"Fatura tahsil edildi: +{fee} USD. Kalan saatlerini nasıl kullanacaksın?";
                Phase = 2;
            }
        }

        public void Branch(bool own, bool clockManaged = false)
        {
            if (Phase != 2 || Office.GetString("job", "") == "contract" || (!clockManaged && Time < 3) || (own && Cash < 180))
                return;
            if (!clockManaged) Time -= 3;
            Product = own;
            if (own)
            {
                Cash -= 180;
                RecordCash("product", 180);
                Capacity = 1;
                Headline = "Randevu prototipi hazır. İlk işletme 250 USD ödemeye hazır; ikinci işletme de sırada.";
                Phase = 5;
            }
            else
            {
                Cash += 340;
                RecordCash("consulting", 340);
                Headline = "Gündüz özeti: ikinci iş teslim edildi, 340 USD daha tahsil edildi. Canlı ürün yok.";
                Phase = 3;
            }
        }

        public void Activate(bool recordLaunch = false)
        {
            if (Phase != 5) return;
            Cash += 250;
            RecordCash("subscriptions", 250);
            if (!Office.IsEmpty()) OfficeClock.AfterReceipt(State, 250);
            Sales = 250;
            Load = 1;
            Phase = 6;
            SaasSubscribers.Ensure(State);
            if (recordLaunch) ProductPortfolio.ObserveBooking(State, -1, false);
            Headline = "İlk abone 250 USD ödedi. Sunucu %100 dolu; ikinci müşteri için kapasiteyi artır veya sırada tut.";
        }

        public void CapacityDecision(bool rent)
        {
            if (Phase != 6 || (rent && Cash < 120)) return;
            if (rent)
            {
                Cash -= 120;
                RecordCash("product", 120);
                Capacity += 1;
                Load += 1;
                Cash += 160;
                RecordCash("subscriptions", 160);
                if (!Office.IsEmpty()) OfficeClock.AfterReceipt(State, 160);
                Sales += 160;
                Headline = "Gündüz özeti: 120 USD kapasite kiraladın; ikinci aboneden 160 USD tahsil ettin.";
            }
            else
            {
                Headline = "Gündüz özeti: İkinci müşteri sırada. Ek masraf yok; ilk abonen hizmet alıyor.";
            }
            Phase = 3;
            SaasSubscribers.Ensure(State);
        }

        public bool Recruit(string key, int option = 0, int expected = -1)
        {
            if (HiringWindowClosed()) return false;
            if (!Hiring.Fees.ContainsKey(key) || (option != 0 && option != 1 && option != 2)) return false;
            int n = NextCandidateIndex(key);
            if (expected >= 0 && n != expected) return false;
            var person = Hiring.Candidate(key, n, option);
            int fee = Hiring.Fees[key];
            if (Cash < fee) return false;
            int period = Hiring.Book(Phase);
            if (OpenCompany.Eligible(Phase, Goal))
            {
                string action = CountRole(key) == 0 ? "hire_" + key : "extra_" + key;
                if (key == "network" || key == "support" || key == "sales" || !Hr.IsEmpty())
                    action = $"hire_person|{person.GetString("id", "")}|{person.GetInt("wage", 0)}";
                if (!OpenCompanyContinuation() || !CompanyPost(action)) return false;
            }
            else
            {
                if (period == 43) period = 41;
                Cash -= fee;
                RecordCash("staff", fee);
            }
            if (period > 0) Hires[person.GetString("id", "")] = period;
            if (Roster.IsEmpty())
            {
                if (Role) Roster.Add(new List<object> { "systems", 0 });
                if (Staff > 0) Roster.Add(new List<object> { "dev", 0 });
            }
            Roster.Add(new List<object> { key, option });
            if (key == "systems") Role = true;
            else if (key == "dev" && Staff == 0) Staff = 1;
            HrRevision += 1;
            return true;
        }

        public bool HasOnCallSpecialist() => Role || Employees().Any(p => p.GetString("role", "") == "network");

        private Dictionary<string, object> StaffRow(string id)
        {
            return Hr.ContainsKey(id)
                ? Hr.GetDict(id)
                : new Dictionary<string, object> { ["days"] = 0, ["last_day"] = 0, ["minutes"] = 0.0, ["level"] = 0, ["severance"] = 0 };
        }

        public void HrContribute(string id, int workDay, double minutes, bool mentored = false)
        {
            if (workDay < 1 || minutes <= 0.0 || !double.IsFinite(minutes)) return;
            var row = StaffRow(id);
            if (row.GetInt("severance", 0) > 0 || row.GetInt("last_day", 0) > workDay) return;
            if (!Hr.ContainsKey(id) && !Employees().Any(p => p.GetString("id", "") == id)) return;
            if (row.GetInt("last_day", 0) != workDay)
            {
                row["last_day"] = workDay;
                row["days"] = row.GetInt("days", 0) + 1;
            }
            if (mentored) minutes *= StaffTraits.Catalog.GetDict("mentor").GetDouble("experience", 1.0);
            int days = row.GetInt("days", 1);
            row["minutes"] = Math.Min(days * 1440.0, MathHelpers.Snapped(row.GetDouble("minutes", 0.0) + minutes, 0.000001));
            Hr[id] = row;
        }

        public Dictionary<string, object> HrPreview(string id)
        {
            if (string.IsNullOrEmpty(id)) return new Dictionary<string, object>();
            var people = Employees();
            foreach (var person in people)
            {
                if (person.GetString("id", "") != id) continue;
                var row = StaffRow(id);
                int level = row.GetInt("level", 0);
                bool live = Phase < 21 || (BetweenBooks() && !HiringWindowClosed()) || (OpenCompany.Eligible(Phase, Goal) && Continued.GetInt("elapsed", 0) == 0);
                string role = person.GetString("role", "");
                bool locked = PendingMode == 2 && (role == "network" || role == "systems") && people.Count(p => { var r = p.GetString("role", ""); return r == "network" || r == "systems"; }) == 1;
                bool can = live && level == 0 && row.GetInt("days", 0) >= Hiring.PromotionDays && row.GetDouble("minutes", 0.0) >= Hiring.PromotionMinutes;
                var next = person.Duplicate(false);
                next["promotion"] = 1;
                int wage = person.GetInt("wage", 0);
                double rate = person.GetDouble("rate", 1.0);
                return new Dictionary<string, object>
                {
                    ["can_promote"] = can,
                    ["can_dismiss"] = live && Cash >= wage && !locked,
                    ["level"] = level,
                    ["next_level"] = 1,
                    ["wage"] = wage,
                    ["next_wage"] = level != 0 ? wage : Hiring.PromotedWage(wage),
                    ["rate"] = rate,
                    ["next_rate"] = level != 0 ? rate : Hiring.PromotedRate(rate),
                    ["days"] = row.GetInt("days", 0),
                    ["minutes"] = row.GetDouble("minutes", 0.0),
                    ["required_days"] = Hiring.PromotionDays,
                    ["required_minutes"] = Hiring.PromotionMinutes,
                    ["severance"] = wage,
                    ["reason"] = !live ? "book" : (locked ? "on_call" : (Cash < wage ? "cash" : "")),
                    ["rank"] = StaffExpectations.Level(person),
                    ["next_rank"] = StaffExpectations.Level(next),
                };
            }
            return new Dictionary<string, object>();
        }

        public bool Promote(string id)
        {
            if (!HrPreview(id).GetBool("can_promote", false)) return false;
            if (OpenCompany.Eligible(Phase, Goal))
            {
                if (!OpenCompanyContinuation() || !CompanyPost("hr|promote|" + id)) return false;
            }
            var row = Hr.GetDict(id);
            row["level"] = 1;
            int period = Hiring.Book(Phase);
            if (period > 0) row["promotion_book"] = period;
            HrRevision += 1;
            return true;
        }

        public bool Dismiss(string id)
        {
            var preview = HrPreview(id);
            if (!preview.GetBool("can_dismiss", false)) return false;
            var emps = Employees();
            int slot = emps.FindIndex(p => p.GetString("id", "") == id);
            if (slot < 0) return false;
            var trial = Studio;
            if (!Studio.IsEmpty())
            {
                trial = StudioLayout.Draft(Studio);
                foreach (var order in HybridDesk.ReleaseOrders(Studio, id))
                    if (!StudioLayout.Apply(trial, order, Cash)) return false;
            }
            bool terminal = OpenCompany.Eligible(Phase, Goal);
            if (terminal)
            {
                if (!OpenCompanyContinuation() || !CompanyPost("hr|dismiss|" + id)) return false;
                TeamShift.ReleasePerson(Team, id);
            }
            Studio = trial;
            if (Roster.IsEmpty())
            {
                if (Role) Roster.Add(new List<object> { "systems", 0 });
                if (Staff > 0) Roster.Add(new List<object> { "dev", 0 });
            }
            var row = StaffRow(id);
            int sev = preview.GetInt("severance", 0);
            row["severance"] = sev;
            int period = Hiring.Book(Phase);
            if (period > 0) row["exit_book"] = period;
            if (Phase <= 8 && !Office.IsEmpty() && !CalendarLedger.IsWeekend(Office.GetInt("day", 1)))
                Office["wages_due"] = Office.GetInt("wages_due", 0) + preview.GetInt("wage", 0);
            Hr[id] = row;
            CeoPolicies.ClearOnDismiss(State, id);
            if (!terminal)
            {
                Cash -= sev;
                RecordCash("staff", sev);
            }
            var people = Employees();
            Role = people.Any(p => p.GetString("role", "") == "systems");
            if (!people.Any(p => p.GetString("role", "") == "dev")) Staff = 0;
            var workers = Office.GetDict("crew").GetList("workers");
            if (slot < workers.Count) workers[slot] = OfficeCrewVacantRecord();
            HrRevision += 1;
            return true;
        }

        public bool Resign(string id)
        {
            if (Phase > 8 || Office.IsEmpty()) return false;
            int slot = Employees().FindIndex(p => p.GetString("id", "") == id);
            if (slot < 0) return false;
            var trial = Studio;
            if (!Studio.IsEmpty())
            {
                trial = StudioLayout.Draft(Studio);
                foreach (var order in HybridDesk.ReleaseOrders(Studio, id))
                    if (!StudioLayout.Apply(trial, order, Math.Max(0, Cash))) return false;
            }
            Studio = trial;
            if (Roster.IsEmpty())
            {
                if (Role) Roster.Add(new List<object> { "systems", 0 });
                if (Staff > 0) Roster.Add(new List<object> { "dev", 0 });
            }
            var row = StaffRow(id);
            row["severance"] = 0;
            row["resigned"] = true;
            int period = Hiring.Book(Phase);
            if (period > 0) row["exit_book"] = period;
            Hr[id] = row;
            CeoPolicies.ClearOnDismiss(State, id);
            var people = Employees();
            Role = people.Any(p => p.GetString("role", "") == "systems");
            if (!people.Any(p => p.GetString("role", "") == "dev")) Staff = 0;
            var workers = Office.GetDict("crew").GetList("workers");
            if (slot < workers.Count) workers[slot] = OfficeCrewVacantRecord();
            HrRevision += 1;
            return true;
        }

        public bool HiringWindowClosed()
        {
            int[,] spans = { { 21, 21 }, { 23, 24 }, { 26, 28 }, { 31, 31 }, { 34, 34 }, { 37, 38 }, { 41, 42 } };
            for (int i = 0; i < spans.GetLength(0); i++)
                if (Phase >= spans[i, 0] && Phase <= spans[i, 1] && StaffBooks.ContainsKey(spans[i, 0].ToString())) return true;
            return false;
        }

        public int DailyWages()
        {
            int total = 0;
            foreach (var e in Employees()) total += e.GetInt("wage", 0);
            if (Phase <= 8 && !Office.IsEmpty()) total += CeoPolicies.LeadPremium(State);
            return total;
        }

        public void Hire()
        {
            if (!Recruit("systems")) return;
            Headline = "Sistemci alındı: −220 USD. Uzman nöbetinin ayrıca 90 USD bedeli var.";
        }

        public void BuyBackup(int level)
        {
            if (Phase != 3 || !Product || (level != 1 && level != 2) || level <= Backup) return;
            int[] costs = { 0, 80, 145 };
            int cost = costs[level] - costs[Backup];
            if (Cash < cost) return;
            Cash -= cost;
            RecordCash("product", cost);
            Backup = level;
            Headline = $"Kurtarma tercihin kaydedildi. Hazırlık bedeli: {cost} USD.";
        }

        public void Dispatch(int mode, bool fault = true)
        {
            if (Phase != 3 || mode < 0 || mode > 2 || (mode == 2 && (!HasOnCallSpecialist() || Cash < 90))) return;
            if (mode == 2) { Cash -= 90; RecordCash("cover", 90); }
            PendingMode = mode;
            PendingFault = fault;
            Headline = "Nöbet kaydedildi; sabah raporuna henüz geçilmedi.";
            Phase = 7;
        }

        public void ResolveNight()
        {
            if (Phase != 7 || Office.ContainsKey("night")) return;
            int mode = PendingMode;
            bool fault = PendingFault;
            PendingMode = -1;
            Time = 8;
            Day = 2;
            if (!Product || !fault)
            {
                Headline = Product
                    ? "Gece sorunsuz geçti. Hizmet için ek çağrı oluşmadı."
                    : "Teslimatlar tamamlandı. Canlı hizmet olmadığı için arıza etkisi yok.";
            }
            else
            {
                int[] resArr = { 9, 2, 1 };
                int[] recArr = { 2, 2, 1 };
                int[] lostArr = { 3, 1, 0 };
                Response = resArr[mode];
                Recovery = Response + recArr[Backup];
                Lost = lostArr[Backup];
                Queue = Response * 2;
                Trust = Math.Max(0, Trust - Recovery * 2 - Lost);
                if (mode == 1) Time -= 2;
                Headline = $"02.00 sunucu arızası: müdahale {Response} saatte, hizmet {Recovery} saatte döndü. Bekleyen talep {Queue}; kurtarılamayan örnek kayıt {Lost}.";
            }
            Phase = 4;
        }

        public void Night(int mode, bool fault = true) { Dispatch(mode, fault); ResolveNight(); }

        public void OpenTeamDay()
        {
            if ((Phase != 3 && Phase != 4) || !Product) return;
            bool addSupport = Phase == 3;
            if (addSupport) { Day = 2; Time = 8; }
            Phase = 8;
            SaasSubscribers.OpenDay(State);
            ProductPortfolio.OpenDay(State);
            if (addSupport) Queue += SaasSubscribers.SupportLoad(State);
            ManagedServices.StartDay(State);
            if (!addSupport && !Office.IsEmpty() && Office.GetInt("day", 1) >= Day) CeoPolicies.DayTick(State);
            Headline = "2. gün: müşteri talepleri ve yeni özellik aynı kurucu saatlerini istiyor.";
        }

        public void RecruitDeveloper()
        {
            if (!Recruit("dev")) return;
            Headline = "Yazılımcı işe alındı: 260 USD. Günlük ücreti 140 USD; işi vermezsen de ödenir.";
        }

        public string SelectedProduct() => ProductPortfolio.Selected(State);
        public int FeaturePoints() => ProductPortfolio.Feature(State, SelectedProduct());

        public void RetargetFeatureWork(string oldId, string newId)
        {
            if (oldId == newId || Office.IsEmpty()) return;
            if (Office.GetString("job", "") == "feature")
            {
                var bank = Office.GetDict("feature_bank");
                double partial = Office.GetDouble("done", 0.0) % 60.0;
                if (partial > 0.0) bank[oldId] = partial;
                Office["done"] = bank.GetDouble(newId, 0.0);
                bank.Remove(newId);
                if (bank.IsEmpty()) Office.Remove("feature_bank");
                else Office["feature_bank"] = bank;
            }
            foreach (var wObj in Office.GetDict("crew").GetList("workers"))
            {
                if (wObj is not Dictionary<string, object> w) continue;
                bool current = w.GetString("work_task", "") == "project";
                var tasks = w.GetDict("bank");
                double prior = current ? w.GetDouble("work", 0.0) : tasks.GetDouble("project", 0.0);
                var bank = w.GetDict("feature_bank");
                if (prior > 0.0) bank[oldId] = prior;
                double restored = bank.GetDouble(newId, 0.0);
                bank.Remove(newId);
                if (current) w["work"] = restored;
                else if (restored > 0.0) tasks["project"] = restored;
                else tasks.Remove("project");
                if (!tasks.IsEmpty()) w["bank"] = tasks;
                if (bank.IsEmpty()) w.Remove("feature_bank");
                else w["feature_bank"] = bank;
            }
        }

        public void TeamWork(int kind, bool employee = false, bool individual = false)
        {
            if (Phase != 8 || (kind == 0 && Queue == 0) || (kind == 1 && FeaturePoints() >= 6) || !ProductPortfolio.Pending(State).IsEmpty())
                return;
            if (employee)
            {
                if (!individual && !Office.GetDict("crew").GetList("workers").IsEmpty()) return;
                if (kind == 0 && !individual && (!Role || SupportDone % 2 == 1)) return;
                if (kind == 1 && !individual && Staff != 1) return;
            }
            else
            {
                if (Time <= 0) return;
                Time -= 1;
            }
            if (kind == 0)
            {
                int oldQueue = Queue;
                Queue = Math.Max(0, Queue - (employee ? 3 : 1));
                ResilienceOps.TrackQueue(State, oldQueue, Queue);
                if (employee) SupportDone += 1;
            }
            else
            {
                int points = employee ? 3 : 1;
                if (SelectedProduct() == "booking")
                {
                    int before = Feature;
                    Feature = Math.Min(6, Feature + points);
                    ProductPortfolio.ObserveBooking(State, before, true);
                }
                else
                {
                    ProductPortfolio.AdvanceFeature(State, SelectedProduct(), points);
                }
                if (employee && Staff > 0) Staff = 2;
            }
            Headline = $"Bugün: {Queue} bekleyen destek, yeni özellik {FeaturePoints()}/6.";
        }

        public void ContinueLiveSaasDay(bool deferDbDawn = false)
        {
            if (Phase == 8 && Product && Day >= 4) SettleTeamDay(1, deferDbDawn);
        }

        public void RefreshLiveSaasLeads()
        {
            if (Phase != 8 || !Product || Office.ContainsKey("night") || !Subscribers.GetBool("free_continue", false)) return;
            if (Subscribers.GetInt("opened_day", 0) != Day || Subscribers.GetInt("closed_day", 0) != Day - 1) return;
            foreach (var rObj in Subscribers.GetList("active"))
                if (rObj is Dictionary<string, object> row && row.GetInt("joined_day", 0) == Day) return;
            Subscribers["opened_day"] = Day - 1;
            SaasSubscribers.OpenDay(State);
        }

        public string ManagedHandoffBlock()
        {
            if (StartingScenarios.Active(State)) return "scenario";
            if (Subscribers.GetDict("datacenter").GetInt("due", 0) > 0) return "plant_due";
            if (PrepaidContractsBook.GetInt("refund_due", 0) > 0) return "prepaid_due";
            foreach (var lObj in Subscribers.GetDict("product_portfolio").GetDict("lines").Values)
            {
                if (lObj is not Dictionary<string, object> line) continue;
                foreach (var cObj in line.GetList("customers"))
                    if (cObj is Dictionary<string, object> c && c.GetInt("joined", 0) == Day) return "first_day";
            }
            foreach (var tObj in VpsHostingBook.GetList("tenants"))
                if (tObj is Dictionary<string, object> t && t.GetInt("joined", 0) == Day) return "first_day";
            var serviced = Subscribers.GetDict("managed");
            if (serviced.GetInt("credit_due", 0) > 0) return "credit";
            foreach (var rObj in serviced.GetList("customers"))
                if (rObj is Dictionary<string, object> r && r.GetInt("joined_day", 0) == Day) return "first_day";
            return "";
        }

        public void FinishTeamDayForHosting()
        {
            if (Phase == 8 && Day >= 4 && ManagedHandoffBlock() == "") SettleTeamDay(2);
        }

        public void FinishTeamDay() => SettleTeamDay(0);

        private void SettleTeamDay(int choice, bool deferDbDawn = false)
        {
            if (Phase != 8 || Subscribers.GetInt("closed_day", 0) >= Day || !ProductPortfolio.Pending(State).IsEmpty() || StartingScenarios.Pending(State))
                return;
            if (StartingScenarios.Active(State) && Day >= 4) choice = 1;
            SaasSubscribers.OpenDay(State);
            bool holiday = !Office.IsEmpty() && CalendarLedger.IsWeekend(Office.GetInt("day", Day));
            int wage = holiday ? 0 : DailyWages();
            bool livePayroll = !Roster.IsEmpty() && !Office.IsEmpty();
            if (!livePayroll && Cash < wage)
            {
                Headline = "Bordro için yeterli kasa yok; bu prototipte ek gün kapatılamıyor.";
                return;
            }
            if (!livePayroll)
            {
                if (!holiday && wage > 0 && !Office.IsEmpty()) CeoPolicies.RecordLeaderPay(State, Office.GetInt("day", Day));
                Cash -= wage;
                PayrollPaid += wage;
                RecordCash("payroll", wage);
            }
            ResilienceOps.ProcessDay(State, true);
            ResilienceOps.ProcessRegion(State, true);
            CloudDatacenter.PrepareClose(State);
            if (!ModularRacksBook.IsEmpty() && Queue > 3)
                Queue = Math.Max(0, Queue - ModularRacks.FleetSwitchBonus(State));

            var pressure = RivalDrama.Pressure(State);
            int before = Trust;
            Trust = Math.Max(0, Trust - Math.Min(Queue, 12));
            int backlogTrustLoss = before - Trust;
            ManagedServices.PrepareClose(State);
            int clientDay = SaasSubscribers.Settle(State, pressure);
            Cash += clientDay;
            RecordCash("subscriptions", clientDay);
            int beforeServices = Cash;
            ManagedServices.CloseDay(State, pressure.GetInt("sla_loss", 0));
            ProductPortfolio.CloseDay(State, pressure);
            VpsHosting.CloseDay(State);
            if (!PrepaidContractsBook.IsEmpty()) PrepaidContracts.CollectDue(State);
            CloudDatacenter.PayPower(State);
            ResilienceOps.RewardSla(State);
            int collectible = Math.Max(0, clientDay + Cash - beforeServices);
            int gross = LastSubscriptionReceipt().GetInt("amount", clientDay);
            if (livePayroll) OfficeClock.SettleWages(State, true);
            CalendarLedger.Collect(State, collectible);
            if (StartingScenarios.Active(State) && StartingScenarios.Identity(State) == "turnaround" && !holiday && Queue == 0 && clientDay > 0)
                Trust = Math.Min(100, Trust + StartingScenarios.Entry("turnaround").GetInt("clean_day_trust", 0));
            StartingScenarios.Evaluate(State, true);
            CompanyMilestones.Advance(State, !deferDbDawn);

            bool holdForServices = Day >= 4 && ManagedHandoffBlock() != "";
            if ((choice == 1 || (holdForServices && (Day >= 5 || !HasSubscriptionExtension())))
                || (!holdForServices && (choice == 2 || (choice == 0 && (Day >= 5 || (Day == 4 && !HasSubscriptionExtension()))))))
                Subscribers["free_continue"] = true;
            Day += 1;
            Time = 8;
            SaasSubscribers.OpenDay(State);
            Queue += SaasSubscribers.SupportLoad(State);
            if (!deferDbDawn)
            {
                ProductPortfolio.OpenDay(State);
                ManagedServices.StartDay(State);
            }
            if (Staff == 2) Staff = 1;
            if (SupportDone % 2 == 1) SupportDone += 1;
            Headline = $"Yeni gün: +{gross} USD, maaş −{wage} USD, birikmiş taleplerden güven −{backlogTrustLoss}.";
        }
    }
}
