using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using SaaSGame.Core;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class ChapterSave
    {
        public static readonly List<string> Fields = new List<string>
        {
            "cash", "time", "phase", "selected", "remaining", "role", "product", "trust", "sales",
            "capacity", "load", "invoice", "queue", "response", "recovery", "headline", "backup",
            "lost", "pending_mode", "pending_fault", "day", "staff", "feature", "support_done",
            "payroll_paid", "hosting_offer", "rack_owned", "uplink", "hosting_net", "hosting_served",
            "archive_product", "managed_db", "archive_restored", "unit_tier", "rack_tier", "cooler_tier",
            "net_tier", "gear_enabled", "portfolio", "migration", "week", "sustain", "growth",
            "operator", "site", "rival", "goal"
        };
        public const string DefaultPath = "chapter";

        // Hooks for unmigrated modules (wired in Issue #6-#8 / Kapı 2)
        public static Func<object, Dictionary<string, object>, bool> MilestonesValid = (_, _) => true;
        public static HashSet<string> GuideModes = new HashSet<string> { "expanded", "compact", "minimal" };
        public static Func<object, Dictionary<string, object>, bool> ScenarioValid = (_, _) => true;
        public static Func<object, Dictionary<string, object>, bool> CompanyEventsValid = (_, _) => true;
        public static Func<object, bool> FinanceSummaryValid = _ => true;
        public static Func<object, Dictionary<string, object>, bool> ProductStudioValid = (_, _) => true;
        public static Func<object, Dictionary<string, object>, bool> VpsHostingValid = (_, _) => true;
        public static Func<object, Dictionary<string, object>, bool> PrepaidContractsValid = (_, _) => true;
        public static Func<object, Dictionary<string, object>, bool> ModularRacksValid = (_, _) => true;
        public static Func<object, Dictionary<string, object>, bool> TechEvolutionValid = (_, _) => true;
        public static Func<object, Dictionary<string, object>, bool> GrowthHistoryValid = (_, _) => true;
        public static Func<object, bool> OfficeStyleValid = _ => true;
        public static Func<object, Dictionary<string, object>, bool> CrisisDirectorValid = (_, _) => true;
        public static Func<object, Dictionary<string, object>, bool> InsolvencyValid = (_, _) => true;
        public static Func<object, Dictionary<string, object>> ContractBoardAudit = _ => new Dictionary<string, object> { { "ok", true } };
        public static Func<Dictionary<string, object>, bool> ContractBoardValidInvoice = _ => true;
        public static Func<object, bool> FounderSetupValid = _ => true;
        public static Func<object, bool, bool> InventoryValidMeter = (_, _) => true;
        public static Func<Dictionary<string, object>, Dictionary<string, object>> StaffHistoryBooks = _ => new Dictionary<string, object>();
        public static Func<Dictionary<string, object>, Dictionary<string, object>, bool> StaffHistoryValidBuilds = (_, _) => true;
        public static Func<Dictionary<string, object>, Dictionary<string, object>, bool> StaffHistoryValidBridge = (_, _) => true;
        public static Func<Dictionary<string, object>, int, int> StaffHistoryBuildCost = (_, _) => 0;
        public static Func<object, Dictionary<string, object>, bool> SubscribersValidSave = (_, _) => true;
        public static Func<object, bool> SubscribersHasExtension = _ => false;
        public static Func<object, Dictionary<string, object>, bool> OfficeClockValid = (_, _) => true;
        public static Func<object, object, bool> OfficeCrewValid = (_, _) => true;
        public static Func<Dictionary<string, object>, Dictionary<string, object>, bool> OpenCompanyReplayValid = (_, _) => true;
        public static Func<Dictionary<string, object>, Dictionary<string, object>, Dictionary<string, object>> OpenCompanyViewSite = (_, site) => site;
        public static Func<object, object, object, int, int, bool> HostRoomValid = (_, _, _, _, _) => true;
        public static Func<Dictionary<string, object>, bool> TeamShiftValid = _ => true;

        private static readonly HashSet<string> DictFields = new HashSet<string>
        {
            "portfolio", "migration", "week", "sustain", "growth", "operator", "site", "rival", "goal"
        };
        private static readonly HashSet<string> BoolFields = new HashSet<string>
        {
            "role", "product", "pending_fault", "rack_owned", "uplink", "archive_product", "managed_db", "gear_enabled"
        };
        private static readonly HashSet<string> DictKeys = new HashSet<string>
        {
            "studio", "office", "hires", "hr", "calendar", "calendar_collections", "continued",
            "team", "hosts", "management", "staff_builds", "staff_books", "salary_bridge",
            "subscribers", "company_events", "board_log", "cash_days", "asset_usage_archive",
            "bank_loans", "product_studio", "vps_hosting", "prepaid_contracts", "modular_racks",
            "annual_fairs", "tech_evolution", "annual_report", "office_style", "macro_economy",
            "crisis_director", "insolvency"
        };
        private static readonly HashSet<string> ValidPhases = BuildValidPhases();
        private static HashSet<string> BuildValidPhases()
        {
            var set = new HashSet<string>();
            for (int i = 0; i <= 43; i++) set.Add(i.ToString());
            return set;
        }
        private static readonly HashSet<string> ValidCollectionKeys = new HashSet<string>
        {
            "21", "23", "26", "31", "34", "37", "41", "43"
        };

        private static int Fees(Dictionary<string, object> s, Dictionary<string, object> hires, int period)
            => Hiring.Cost(hires, period) + Hiring.Severances(s.GetDict("hr"), period)
                + s.GetDict("calendar_collections").GetInt(period.ToString(), 0);

        private static bool IsWhole(object v)
        {
            if (v is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(v);
            return double.IsFinite(d) && Math.Floor(d) == d;
        }

        private static string Sha256Hex(string input)
        {
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        public static Dictionary<string, object> ReadSlot(string basePath, int i, bool verifyManual = false)
            => ReadPath($"{basePath}{i}.json", verifyManual);

        public static Dictionary<string, object> ReadPath(string path, bool verifyManual = false)
        {
            if (!File.Exists(path)) return new Dictionary<string, object>();
            var info = new FileInfo(path);
            if (info.Length > 7000000) return new Dictionary<string, object>();
            Dictionary<string, object> outer;
            try
            {
                outer = JsonHelper.ParseDict(File.ReadAllText(path));
            }
            catch
            {
                return new Dictionary<string, object>();
            }
            if (outer == null || !outer.TryGetValue("version", out var vObj) || !IsWhole(vObj)) return new Dictionary<string, object>();
            var version = Convert.ToInt32(vObj);
            if (version < 1 || version > 19) return new Dictionary<string, object>();
            if (!outer.TryGetValue("seq", out var seqObj) || !IsWhole(seqObj)) return new Dictionary<string, object>();
            var seq = Convert.ToDouble(seqObj);
            if (seq < 1 || seq > 1000000) return new Dictionary<string, object>();
            if (outer.GetOrDefault("state") is not Dictionary<string, object> s) return new Dictionary<string, object>();
            if (!s.TryGetValue("phase", out var phObj) || !IsWhole(phObj)) return new Dictionary<string, object>();
            if (verifyManual && !outer.ContainsKey("content_digest")) return new Dictionary<string, object>();
            if (outer.TryGetValue("content_digest", out var digObj) && (digObj is not string dig || Sha256Hex(JsonHelper.Stringify(s)) != dig))
                return new Dictionary<string, object>();

            foreach (var key in DictKeys)
                if (s.ContainsKey(key) && s[key] is not Dictionary<string, object>) return new Dictionary<string, object>();
            if (s.ContainsKey("roster") && s["roster"] is not List<object>) return new Dictionary<string, object>();
            if (s.ContainsKey("growth_history") && s["growth_history"] is not List<object>) return new Dictionary<string, object>();
            if (version != 19 && !s.ContainsKey("studio") && !s.ContainsKey("roster") && info.Length > 40000) return new Dictionary<string, object>();

            void MergeMissing(Dictionary<string, object> defaults)
            {
                foreach (var kv in defaults) if (!s.ContainsKey(kv.Key)) s[kv.Key] = kv.Value;
            }
            if (version == 1) MergeMissing(new Dictionary<string, object> { { "hosting_offer", 0 }, { "rack_owned", false }, { "uplink", false }, { "hosting_net", 0 }, { "hosting_served", 0 }, { "archive_product", false }, { "managed_db", false }, { "archive_restored", 0 } });
            if (version <= 2) MergeMissing(new Dictionary<string, object> { { "unit_tier", -1 }, { "rack_tier", -1 }, { "cooler_tier", -1 }, { "net_tier", -1 }, { "gear_enabled", false } });
            if (version <= 3) MergeMissing(new Dictionary<string, object> { { "portfolio", new Dictionary<string, object>() } });
            if (version <= 4) MergeMissing(new Dictionary<string, object> { { "migration", new Dictionary<string, object>() }, { "week", new Dictionary<string, object>() } });
            if (version <= 5) MergeMissing(new Dictionary<string, object> { { "sustain", new Dictionary<string, object>() } });
            if (version <= 6) MergeMissing(new Dictionary<string, object> { { "growth", new Dictionary<string, object>() } });
            if (version <= 7) MergeMissing(new Dictionary<string, object> { { "operator", new Dictionary<string, object>() } });
            if (version <= 8) MergeMissing(new Dictionary<string, object> { { "site", new Dictionary<string, object>() } });
            if (version <= 9) MergeMissing(new Dictionary<string, object> { { "rival", new Dictionary<string, object>() } });
            if (version <= 10) MergeMissing(new Dictionary<string, object> { { "goal", new Dictionary<string, object>() } });

            var extra = (version >= 12 ? 1 : 0) + (version >= 13 ? 1 : 0) + (version >= 14 ? 1 : 0);
            if (version == 19) extra = 1 + (s.ContainsKey("management") ? 1 : 0) + (s.ContainsKey("hosts") ? 1 : 0) + (s.ContainsKey("team") ? 1 : 0);

            if (s.ContainsKey("milestones")) { extra++; if (!MilestonesValid(s["milestones"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("guide_mode")) { extra++; if (s["guide_mode"] is not string gm || !GuideModes.Contains(gm)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("scenario")) { extra++; if (!ScenarioValid(s["scenario"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("ceo_policies")) extra++;
            if (s.ContainsKey("cash_days") && !s.ContainsKey("crisis_director"))
            {
                foreach (var bucket in new[] { "today", "previous" })
                    if (s.GetDict("cash_days").GetDict(bucket).GetInt("crisis_mitigation", 0) != 0) return new Dictionary<string, object>();
            }
            if (s.ContainsKey("subscribers")) extra++;
            if (s.ContainsKey("company_events")) { extra++; if (!CompanyEventsValid(s["company_events"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("cash_days")) { extra++; if (!FinanceSummaryValid(s["cash_days"])) return new Dictionary<string, object>(); }
            if (s.ContainsKey("bank_loans")) { extra++; if (!BankLoans.ValidSave(s["bank_loans"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("product_studio")) { extra++; if (!ProductStudioValid(s["product_studio"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("vps_hosting")) { extra++; if (!VpsHostingValid(s["vps_hosting"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("prepaid_contracts")) { extra++; if (!PrepaidContractsValid(s["prepaid_contracts"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("modular_racks")) { extra++; if (!ModularRacksValid(s["modular_racks"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("annual_fairs")) { extra++; if (!AnnualFairs.ValidSave(s["annual_fairs"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("tech_evolution")) { extra++; if (!TechEvolutionValid(s["tech_evolution"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("growth_history")) { extra++; if (!GrowthHistoryValid(s["growth_history"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("annual_report")) { extra++; if (!AnnualReport.ValidSave(s["annual_report"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("office_style")) { extra++; if (!OfficeStyleValid(s["office_style"])) return new Dictionary<string, object>(); }
            if (s.ContainsKey("macro_economy")) { extra++; if (!MacroEconomy.ValidSave(s["macro_economy"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("crisis_director")) { extra++; if (!CrisisDirectorValid(s["crisis_director"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("insolvency")) { extra++; if (!InsolvencyValid(s["insolvency"], s)) return new Dictionary<string, object>(); }
            if (s.ContainsKey("board_log")) { extra++; if (ContractBoardAudit(s["board_log"]).Count == 0) return new Dictionary<string, object>(); }
            if (s.ContainsKey("board_invoice")) extra++;
            if (s.ContainsKey("calendar"))
            {
                extra++;
                var cal = s.GetDict("calendar");
                if (!cal.TryGetValue("last_day", out var ld) || !IsWhole(ld) || s.GetInt("phase") <= 9 || s.ContainsKey("office")) return new Dictionary<string, object>();
                if (!CalendarLedger.Valid(cal, cal.GetInt("last_day"), s.GetDict("studio"), s.GetDict("scenario"))) return new Dictionary<string, object>();
            }
            if (s.ContainsKey("calendar_collections"))
            {
                extra++;
                if (!s.ContainsKey("calendar")) return new Dictionary<string, object>();
                var cc = s.GetDict("calendar_collections");
                var total = 0;
                var monthlyPaid = s.GetDict("calendar").GetInt("monthly_paid");
                foreach (var kv in cc)
                {
                    if (!ValidCollectionKeys.Contains(kv.Key) || int.Parse(kv.Key) > s.GetInt("phase")) return new Dictionary<string, object>();
                    if (!IsWhole(kv.Value) || Convert.ToInt32(kv.Value) <= 0 || Convert.ToInt32(kv.Value) > monthlyPaid) return new Dictionary<string, object>();
                    total += Convert.ToInt32(kv.Value);
                }
                if (total > monthlyPaid) return new Dictionary<string, object>();
            }
            if (s.ContainsKey("asset_usage_archive")) { extra++; if (s.GetInt("phase") <= 9 || !InventoryValidMeter(s["asset_usage_archive"], true)) return new Dictionary<string, object>(); }
            foreach (var optKey in new[] { "staff_books", "staff_builds", "salary_bridge", "studio", "hires", "hr", "roster", "office" })
                if (s.ContainsKey(optKey)) extra++;
            if (s.ContainsKey("founder")) { extra++; if (!FounderSetupValid(s["founder"])) return new Dictionary<string, object>(); }
            if (s.Count != Fields.Count + extra) return new Dictionary<string, object>();

            var studioCharges = new Dictionary<string, object>();
            var studioAmounts = new Dictionary<string, object>();
            if (s.ContainsKey("studio"))
            {
                var inspection = StudioLayout.Validate(s.GetDict("studio"));
                if (inspection.Count == 0) return new Dictionary<string, object>();
                studioCharges = inspection.GetDict("charges");
                studioAmounts = inspection.GetDict("amounts");
                if (version != 19 && studioCharges.Count > 0) return new Dictionary<string, object>();
            }

            foreach (var k in Fields)
            {
                if (!s.ContainsKey(k)) return new Dictionary<string, object>();
                var val = s[k];
                if (DictFields.Contains(k)) { if (val is not Dictionary<string, object>) return new Dictionary<string, object>(); }
                else if (k == "headline") { if (val is not string hs || hs.Length > 420) return new Dictionary<string, object>(); }
                else if (BoolFields.Contains(k)) { if (val is not bool) return new Dictionary<string, object>(); }
                else if (!IsWhole(val) || Math.Abs(Convert.ToDouble(val)) > 1000000) return new Dictionary<string, object>();
            }

            var phase = s.GetInt("phase");
            var selected = s.GetInt("selected");
            var pendingMode = s.GetInt("pending_mode");
            var staff = s.GetInt("staff");
            if (!ValidPhases.Contains(phase.ToString()) || selected < -1 || selected > 2 || pendingMode < -1 || pendingMode > 2 || staff < 0 || staff > 2)
                return new Dictionary<string, object>();
            if (!Hiring.Valid(s)) return new Dictionary<string, object>();
            if (s.ContainsKey("ceo_policies") && !CeoPolicies.Valid(s["ceo_policies"], s)) return new Dictionary<string, object>();
            var people = Hiring.Members(s.GetList("roster"), s.GetBool("role"), staff > 0);
            if (!HybridDesk.ValidPeople(s.GetDict("studio"), people)) return new Dictionary<string, object>();
            var books = StaffHistoryBooks(s);
            if (books == null || !StaffHistoryValidBuilds(s, studioAmounts) || !StaffHistoryValidBridge(s.GetDict("salary_bridge"), s)) return new Dictionary<string, object>();
            if (s.ContainsKey("subscribers") && (!s.GetBool("product") || !SubscribersValidSave(s["subscribers"], s))) return new Dictionary<string, object>();
            if (!ContractBoardValidInvoice(s)) return new Dictionary<string, object>();

            if (s.ContainsKey("office"))
            {
                var office = s.GetDict("office");
                if (!OfficeClockValid(office, s)) return new Dictionary<string, object>();
                if (!OfficeCrewValid(office.GetDict("crew"), s.GetDict("studio"))) return new Dictionary<string, object>();
            }
            if (!CustomerLifecycle.Valid(s.GetDict("portfolio"), Math.Min(17, phase))) return new Dictionary<string, object>();
            if (!OperationsCycle.MigrationValid(s.GetDict("migration"), s.GetDict("portfolio"), phase)) return new Dictionary<string, object>();
            if (version == 19 && !OpenCompanyReplayValid(s, studioCharges)) return new Dictionary<string, object>();
            if (!PhysicalPlant.ValidHistory(s.GetDict("hosts"), s.GetDict("studio"))) return new Dictionary<string, object>();
            if (version >= 12 && phase != 43) return new Dictionary<string, object>();
            return outer;
        }

        public static bool LoadInto(Dictionary<string, object> obj, string basePath = DefaultPath, bool verifyManual = false)
        {
            if (obj == null) return false;
            var a = ReadSlot(basePath, 0, verifyManual);
            var b = ReadSlot(basePath, 1, verifyManual);
            var best = a.GetInt("seq", 0) >= b.GetInt("seq", 0) ? a : b;
            if (best.Count == 0) return false;
            var s = best.GetDict("state");
            if (s.Count == 0) return false;

            FounderGuide.SetMode(obj, s.GetString("guide_mode", "expanded"));
            obj["scenario"] = s.ContainsKey("scenario") ? s["scenario"] : new Dictionary<string, object>();
            obj["ceo_policies"] = s.ContainsKey("ceo_policies") ? s["ceo_policies"] : new Dictionary<string, object>();
            obj["subscribers"] = s.ContainsKey("subscribers") ? s["subscribers"] : new Dictionary<string, object>();
            obj["company_events"] = s.ContainsKey("company_events") ? s["company_events"] : new Dictionary<string, object>();
            obj["cash_days"] = s.ContainsKey("cash_days") ? s["cash_days"] : new Dictionary<string, object> { ["today"] = new Dictionary<string, object> { ["partial"] = true } };
            obj["bank_loans"] = s.ContainsKey("bank_loans") ? s["bank_loans"] : new Dictionary<string, object>();
            obj["product_studio"] = s.ContainsKey("product_studio") ? s["product_studio"] : new Dictionary<string, object>();
            obj["vps_hosting"] = s.ContainsKey("vps_hosting") ? s["vps_hosting"] : new Dictionary<string, object>();
            obj["modular_racks"] = s.ContainsKey("modular_racks") ? s["modular_racks"] : new Dictionary<string, object>();
            obj["prepaid_contracts"] = s.ContainsKey("prepaid_contracts") ? s["prepaid_contracts"] : new Dictionary<string, object>();
            obj["annual_fairs"] = s.ContainsKey("annual_fairs") ? s["annual_fairs"] : new Dictionary<string, object>();
            obj["tech_evolution"] = s.ContainsKey("tech_evolution") ? s["tech_evolution"] : new Dictionary<string, object>();
            obj["growth_history"] = s.ContainsKey("growth_history") ? s["growth_history"] : new List<object>();
            obj["annual_report"] = s.ContainsKey("annual_report") ? s["annual_report"] : new Dictionary<string, object>();
            obj["office_style"] = s.ContainsKey("office_style") ? s["office_style"] : new Dictionary<string, object>();
            obj["macro_economy"] = s.ContainsKey("macro_economy") ? s["macro_economy"] : new Dictionary<string, object>();
            obj["crisis_director"] = s.ContainsKey("crisis_director") ? s["crisis_director"] : new Dictionary<string, object>();
            obj["insolvency"] = s.ContainsKey("insolvency") ? s["insolvency"] : new Dictionary<string, object>();
            obj["staff_builds"] = s.ContainsKey("staff_builds") ? s["staff_builds"] : new Dictionary<string, object>();
            obj["staff_books"] = s.ContainsKey("staff_books") ? s["staff_books"] : new Dictionary<string, object>();
            obj["salary_bridge"] = s.ContainsKey("salary_bridge") ? s["salary_bridge"] : new Dictionary<string, object>();
            obj["hires"] = s.ContainsKey("hires") ? s["hires"] : new Dictionary<string, object>();
            obj["roster"] = s.ContainsKey("roster") ? s["roster"] : new List<object>();
            obj["hr"] = s.ContainsKey("hr") ? s["hr"] : new Dictionary<string, object>();
            obj["hr_revision"] = obj.GetInt("hr_revision", 0) + 1;
            obj["studio"] = s.ContainsKey("studio") ? s["studio"] : new Dictionary<string, object>();
            obj["board_log"] = s.ContainsKey("board_log") ? s["board_log"] : new Dictionary<string, object>();
            obj["board_invoice"] = s.ContainsKey("board_invoice") ? s["board_invoice"] : "";
            obj["office"] = s.ContainsKey("office") ? s["office"] : new Dictionary<string, object>();
            obj["calendar_archive"] = s.ContainsKey("calendar") ? s["calendar"] : new Dictionary<string, object>();
            obj["asset_usage_archive"] = s.ContainsKey("asset_usage_archive") ? s["asset_usage_archive"] : new Dictionary<string, object>();
            obj["calendar_collections"] = s.ContainsKey("calendar_collections") ? s["calendar_collections"] : new Dictionary<string, object>();
            obj["founder"] = s.ContainsKey("founder") ? s["founder"] : new Dictionary<string, object>();
            obj["continued"] = s.ContainsKey("continued") ? s["continued"] : new Dictionary<string, object>();
            obj["team"] = s.ContainsKey("team") ? s["team"] : new Dictionary<string, object>();
            obj["hosts"] = s.ContainsKey("hosts") ? s["hosts"] : new Dictionary<string, object>();
            obj["management"] = s.ContainsKey("management") ? s["management"] : new Dictionary<string, object>();

            foreach (var k in Fields)
            {
                if (!s.ContainsKey(k)) continue;
                var val = s[k];
                if (val is double d && Math.Floor(d) == d && !double.IsInfinity(d) && Math.Abs(d) <= int.MaxValue)
                    obj[k] = (int)d;
                else
                    obj[k] = val;
            }

            if (obj.GetBool("product", false) && obj.GetDict("subscribers").Count == 0 && obj.GetInt("load", 0) > 0)
            {
                SaasSubscribers.Ensure(obj);
                if (obj.GetInt("phase", 0) == 8) SaasSubscribers.OpenDay(obj);
            }
            CompanyInventory.AdoptLegacy(obj);

            var ms = new Dictionary<string, object>();
            foreach (var kv in s.GetDict("milestones"))
                ms[kv.Key] = Convert.ToInt32(kv.Value);
            obj["milestones"] = ms;

            return true;
        }

        private static object DefaultFieldValue(string k)
        {
            if (DictFields.Contains(k)) return new Dictionary<string, object>();
            if (k == "headline") return "";
            if (BoolFields.Contains(k)) return false;
            return 0;
        }

        private static bool IsNonEmpty(Dictionary<string, object> state, string key)
        {
            if (!state.TryGetValue(key, out var v) || v == null) return false;
            if (v is Dictionary<string, object> d) return d.Count > 0;
            if (v is List<object> l) return l.Count > 0;
            if (v is string str) return str.Length > 0;
            return true;
        }

        public static bool SaveFrom(Dictionary<string, object> state, string basePath = DefaultPath, bool verifyManual = false)
        {
            var a = ReadSlot(basePath, 0, verifyManual);
            var b = ReadSlot(basePath, 1, verifyManual);
            var seq = Math.Max(a.GetInt("seq", 0), b.GetInt("seq", 0)) + 1;
            var slot = a.GetInt("seq", 0) <= b.GetInt("seq", 0) ? 0 : 1;
            var dest = $"{basePath}{slot}.json";
            var tmp = dest + ".tmp";

            var s = new Dictionary<string, object>();
            foreach (var k in Fields)
                s[k] = state.TryGetValue(k, out var fv) && fv != null ? fv : DefaultFieldValue(k);

            if (IsNonEmpty(state, "milestones")) s["milestones"] = state["milestones"];
            var gm = FounderGuide.Mode(state);
            if (!string.IsNullOrEmpty(gm) && gm != "expanded") s["guide_mode"] = gm;
            var phase = s.GetInt("phase", 0);
            if (phase <= 9 && IsNonEmpty(state, "office"))
                s["cash_days"] = state.TryGetValue("cash_days", out var cd) && cd is Dictionary<string, object> cdd ? cdd : new Dictionary<string, object> { ["today"] = new Dictionary<string, object>() };

            foreach (var optKey in new[]
            {
                "bank_loans", "product_studio", "vps_hosting", "modular_racks",
                "prepaid_contracts", "annual_fairs", "tech_evolution", "growth_history",
                "annual_report", "macro_economy", "crisis_director", "insolvency",
                "scenario", "ceo_policies", "subscribers", "company_events",
                "board_log", "board_invoice", "management", "hosts", "team",
                "continued", "staff_builds", "staff_books", "salary_bridge",
                "hires", "roster", "hr", "studio", "founder", "calendar_collections"
            })
            {
                if (IsNonEmpty(state, optKey)) s[optKey] = state[optKey];
            }
            if (IsNonEmpty(state, "office_style"))
                s["office_style"] = state["office_style"];
            if (phase > 9 && IsNonEmpty(state, "calendar_archive"))
                s["calendar"] = state["calendar_archive"];
            if (phase > 9 && IsNonEmpty(state, "asset_usage_archive"))
                s["asset_usage_archive"] = state["asset_usage_archive"];
            if (phase <= 9 && IsNonEmpty(state, "office"))
                s["office"] = state["office"];

            var teamDict = s.GetDict("team");
            var version = s.ContainsKey("continued") ? 19
                : (teamDict.ContainsKey("expo") ? 18
                : (teamDict.ContainsKey("market") ? 17
                : (teamDict.ContainsKey("recovery") ? 16
                : (teamDict.ContainsKey("lab") ? 15
                : (s.ContainsKey("team") ? 14
                : (s.ContainsKey("hosts") ? 13
                : (s.ContainsKey("management") ? 12 : 11)))))));

            var envelope = new Dictionary<string, object> { { "version", version }, { "seq", seq }, { "state", s } };
            var payload = JsonHelper.Stringify(envelope, true);
            if (verifyManual)
            {
                var normalized = JsonHelper.ParseDict(payload);
                normalized["content_digest"] = Sha256Hex(JsonHelper.Stringify(normalized["state"]));
                payload = JsonHelper.Stringify(normalized, true);
            }
            var maxBytes = (s.ContainsKey("continued") || s.ContainsKey("studio") || s.ContainsKey("roster")) ? 7000000 : 40000;
            if (Encoding.UTF8.GetByteCount(payload) > maxBytes) return false;
            try
            {
                File.WriteAllText(tmp, payload);
                if (verifyManual && ReadPath(tmp, true).Count == 0) { File.Delete(tmp); return false; }
                if (File.Exists(dest)) File.Delete(dest);
                File.Move(tmp, dest);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
