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
        /// <summary>Folder that owns every save file. Unity points this at Application.persistentDataPath (Godot's user://).</summary>
        public static string SaveRoot = "";
        public static string DefaultPath => Path.Combine(SaveRoot ?? "", "chapter");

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
            "crisis_director", "insolvency", ProductIdentity.Key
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

        private static bool IsWholeInRange(object v, long lo, long hi)
        {
            if (!IsWhole(v)) return false;
            var d = Convert.ToDouble(v);
            return d >= lo && d <= hi;
        }

        private static List<object> BookMembers(Dictionary<string, object> books, int period)
        {
            if (books == null || !books.TryGetValue(period.ToString(), out var raw) || raw == null) return null;
            if (raw is List<object> list) return list;
            if (raw is IEnumerable<Dictionary<string, object>> typed)
            {
                var outList = new List<object>();
                foreach (var item in typed) outList.Add(item);
                return outList;
            }
            return null;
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
            if (outer == null || !outer.TryGetValue("version", out var vObj) || !IsWholeInRange(vObj, 1, 19)) return new Dictionary<string, object>();
            var version = Convert.ToInt32(vObj);
            if (!outer.TryGetValue("seq", out var seqObj) || !IsWholeInRange(seqObj, 1, 1000000)) return new Dictionary<string, object>();
            if (outer.GetOrDefault("state") is not Dictionary<string, object> s) return new Dictionary<string, object>();
            if (!s.TryGetValue("phase", out var phObj) || !IsWholeInRange(phObj, 0, 43)) return new Dictionary<string, object>();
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
            if (s.ContainsKey("rack_servers")) { extra++; if (s["rack_servers"] is not bool rs || !rs) return new Dictionary<string, object>(); }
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
                    if (!IsWholeInRange(kv.Value, 1, monthlyPaid)) return new Dictionary<string, object>();
                    total += Convert.ToInt32(kv.Value);
                }
                if (total > monthlyPaid) return new Dictionary<string, object>();
            }
            if (s.ContainsKey("asset_usage_archive")) { extra++; if (s.GetInt("phase") <= 9 || !InventoryValidMeter(s["asset_usage_archive"], true)) return new Dictionary<string, object>(); }
            foreach (var optKey in new[] { "staff_books", "staff_builds", "salary_bridge", "studio", "hires", "hr", "roster", "office" })
                if (s.ContainsKey(optKey)) extra++;
            if (s.ContainsKey("founder")) { extra++; if (!FounderSetupValid(s["founder"])) return new Dictionary<string, object>(); }
            if (s.ContainsKey(ProductIdentity.Key)) { extra++; if (!ProductIdentity.Valid(s[ProductIdentity.Key])) return new Dictionary<string, object>(); }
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

            var hires = s.GetDict("hires");
            var time = s.GetInt("time");
            var cash = s.GetInt("cash");
            var trust = s.GetInt("trust");
            var backup = s.GetInt("backup");
            var day = s.GetInt("day");
            if (time < 0 || time > 8 || cash < 0 || trust < 0 || trust > 100 || (backup != 0 && backup != 1 && backup != 2) || day < 1)
                return new Dictionary<string, object>();

            var load = s.GetInt("load");
            var capacity = s.GetInt("capacity");
            var queue = s.GetInt("queue");
            var remaining = s.GetInt("remaining");
            var feature = s.GetInt("feature");
            var supportDone = s.GetInt("support_done");
            var payrollPaid = s.GetInt("payroll_paid");
            var hasDatacenter = s.GetDict("subscribers").ContainsKey("datacenter");
            if (load < 0 || (load > capacity && !(hasDatacenter && phase >= 8)) || queue < 0 || remaining < 0 || feature < 0 || feature > 6 || supportDone < 0 || payrollPaid < 0)
                return new Dictionary<string, object>();

            var invoice = s.GetInt("invoice");
            var product = s.GetBool("product");
            var sales = s.GetInt("sales");
            if ((phase == 7) != (pendingMode >= 0)) return new Dictionary<string, object>();
            if (phase == 1)
            {
                var hasOwnerCredit = s.TryGetValue("office", out var offCreditObj) && offCreditObj is Dictionary<string, object> offCredit && offCredit.ContainsKey("owner_credit");
                if (selected < 0 || remaining < 1 || remaining > 3 + selected || (remaining > time && !hasOwnerCredit) || invoice != 0)
                    return new Dictionary<string, object>();
            }
            if (phase == 0 && (selected != -1 || invoice != 0)) return new Dictionary<string, object>();
            if (phase != 0 && phase != 1 && (selected < 0 || invoice <= 0)) return new Dictionary<string, object>();
            if (phase >= 5 && phase <= 9 && !product) return new Dictionary<string, object>();
            if (!ContractBoardValidInvoice(s)) return new Dictionary<string, object>();
            if (phase >= 2 && selected != 2 && invoice != (selected == 0 ? 480 : 720)) return new Dictionary<string, object>();
            if (!product && (capacity != 0 || load != 0 || sales != 0 || backup != 0)) return new Dictionary<string, object>();

            if (s.ContainsKey("cash_days"))
            {
                var cashDays = s.GetDict("cash_days");
                var subsDict = s.GetDict("subscribers");
                if (!subsDict.ContainsKey("datacenter"))
                {
                    foreach (var bucket in new[] { "today", "previous" })
                        foreach (var key in new[] { "cloud_burst", "plant_power" })
                            if (cashDays.GetDict(bucket).GetInt(key, 0) != 0) return new Dictionary<string, object>();
                }
                if (!(s.TryGetValue("subscribers", out var subRaw) && subRaw is Dictionary<string, object> subCheck && subCheck.ContainsKey("marketing")))
                {
                    foreach (var bucket in new[] { "today", "previous" })
                        if (cashDays.GetDict(bucket).GetInt("marketing_cost", 0) != 0) return new Dictionary<string, object>();
                }
                if (!s.ContainsKey("bank_loans"))
                {
                    foreach (var bucket in new[] { "today", "previous" })
                        foreach (var key in new[] { "loan_disbursement", "loan_payment", "loan_fee" })
                            if (cashDays.GetDict(bucket).GetInt(key, 0) != 0) return new Dictionary<string, object>();
                }
                if (!s.ContainsKey("vps_hosting"))
                {
                    foreach (var bucket in new[] { "today", "previous" })
                        if (cashDays.GetDict(bucket).GetInt("vps_income", 0) != 0) return new Dictionary<string, object>();
                }
                if (!s.ContainsKey("prepaid_contracts"))
                {
                    foreach (var bucket in new[] { "today", "previous" })
                        foreach (var key in new[] { "prepaid_income", "prepaid_refund" })
                            if (cashDays.GetDict(bucket).GetInt(key, 0) != 0) return new Dictionary<string, object>();
                }

                var officeDict = s.GetDict("office");
                var civilDay = officeDict.GetInt("day", 0);
                var maintObj = officeDict.GetOrDefault("maintenance");
                var maintDict = maintObj as Dictionary<string, object>;
                var mDays = maintDict?.GetDict("days");
                foreach (var bucket in new[] { "today", "previous" })
                {
                    var mSpent = cashDays.GetDict(bucket).GetInt("maintenance_cost", 0);
                    if (mSpent == 0) continue;
                    if (maintDict == null || maintDict.Count == 0) return new Dictionary<string, object>();
                    var dNum = bucket == "today" ? civilDay : civilDay - 1;
                    if (dNum < 1 || mSpent != (mDays?.GetInt(dNum.ToString(), 0) ?? 0)) return new Dictionary<string, object>();
                }

                var fairsObj = s.GetOrDefault("annual_fairs");
                var fairsDict = fairsObj as Dictionary<string, object>;
                var fDays = fairsDict?.GetDict("cost_days");
                foreach (var bucket in new[] { "today", "previous" })
                {
                    var fSpent = cashDays.GetDict(bucket).GetInt("fair_cost", 0);
                    if (fSpent == 0) continue;
                    if (fairsDict == null || fairsDict.Count == 0) return new Dictionary<string, object>();
                    var fdNum = bucket == "today" ? civilDay : civilDay - 1;
                    if (fdNum < 1 || fSpent != (fDays?.GetInt(fdNum.ToString(), 0) ?? 0)) return new Dictionary<string, object>();
                }

                var techObj = s.GetOrDefault("tech_evolution");
                var techDict = techObj as Dictionary<string, object>;
                var tDays = techDict?.GetDict("cost_days");
                foreach (var bucket in new[] { "today", "previous" })
                {
                    var tSpent = cashDays.GetDict(bucket).GetInt("tech_upgrade", 0);
                    if (tSpent == 0) continue;
                    if (techDict == null || techDict.Count == 0) return new Dictionary<string, object>();
                    var tdNum = bucket == "today" ? civilDay : civilDay - 1;
                    if (tdNum < 1 || tSpent != (tDays?.GetInt(tdNum.ToString(), 0) ?? 0)) return new Dictionary<string, object>();
                }

                var studioDataObj = s.GetOrDefault("product_studio");
                var studioDataDict = studioDataObj as Dictionary<string, object>;
                var stDays = studioDataDict?.GetDict("cost_days");
                foreach (var bucket in new[] { "today", "previous" })
                {
                    var stSpent = cashDays.GetDict(bucket).GetInt("studio_cost", 0);
                    if (stSpent == 0) continue;
                    if (studioDataDict == null || studioDataDict.Count == 0) return new Dictionary<string, object>();
                    var sdNum = bucket == "today" ? civilDay : civilDay - 1;
                    if (sdNum < 1 || stSpent != (stDays?.GetInt(sdNum.ToString(), 0) ?? 0)) return new Dictionary<string, object>();
                }

                var arObj = s.GetOrDefault("annual_report");
                var arDict = arObj as Dictionary<string, object>;
                var arDays = arDict?.GetDict("tax_days");
                foreach (var bucket in new[] { "today", "previous" })
                {
                    var arSpent = cashDays.GetDict(bucket).GetInt("tax_cost", 0);
                    if (arSpent == 0) continue;
                    if (arDict == null || arDict.Count == 0) return new Dictionary<string, object>();
                    var adNum = bucket == "today" ? civilDay : civilDay - 1;
                    if (adNum < 1 || arSpent != (arDays?.GetInt(adNum.ToString(), 0) ?? 0)) return new Dictionary<string, object>();
                }
            }

            if (s.ContainsKey("subscribers") && (!product || !SubscribersValidSave(s["subscribers"], s))) return new Dictionary<string, object>();
            var takeover = s.GetDict("scenario").GetString("id", "") == "turnaround";
            if (takeover && (phase < 8 || sales != 410)) return new Dictionary<string, object>();
            if (product)
            {
                if (phase == 5 && (capacity != 1 || load != 0 || sales != 0)) return new Dictionary<string, object>();
                if (phase == 6 && (capacity != 1 || load != 1 || sales != 250)) return new Dictionary<string, object>();
                if (phase != 5 && phase != 6)
                {
                    if (!s.ContainsKey("subscribers"))
                    {
                        if ((load != 1 && load != 2) || capacity != load || sales != (load == 1 ? 250 : 410))
                            return new Dictionary<string, object>();
                    }
                    else if ((sales != 250 && sales != 410) || s.GetDict("subscribers").GetInt("baseline_capacity", 0) != (takeover ? 3 : (sales == 250 ? 1 : 2)))
                    {
                        return new Dictionary<string, object>();
                    }
                }
            }
            if (pendingMode == 2 && !s.GetBool("role"))
            {
                var membersWithHr = Hiring.Members(s.GetList("roster"), s.GetBool("role"), staff > 0, s.GetDict("hr"));
                var hasNetwork = false;
                foreach (var p in membersWithHr)
                {
                    if (p.GetString("role", "") == "network") { hasNetwork = true; break; }
                }
                if (!hasNetwork) return new Dictionary<string, object>();
            }
            if ((phase == 8 || phase == 9) && day != 2 && day != 3 && day != 4 && !(takeover && day == 1))
            {
                if (!s.GetDict("subscribers").GetBool("free_continue", false))
                {
                    if (day != 5 || !SubscribersHasExtension(s.GetDict("subscribers")))
                        return new Dictionary<string, object>();
                }
            }

            if (s.ContainsKey("office"))
            {
                var office = s.GetDict("office");
                if (!OfficeClockValid(office, s)) return new Dictionary<string, object>();
                var crew = office.GetDict("crew");
                if (!OfficeCrewValid(crew, s.GetDict("studio"))) return new Dictionary<string, object>();
                if (crew.Count > 0 && crew.GetList("workers").Count > people.Count) return new Dictionary<string, object>();
            }

            var hostingOffer = s.GetInt("hosting_offer");
            var hostingServed = s.GetInt("hosting_served");
            var archiveProduct = s.GetBool("archive_product");
            var managedDb = s.GetBool("managed_db");
            var archiveRestored = s.GetInt("archive_restored");
            if (phase >= 11 && phase <= 43 && hostingOffer != 1 && hostingOffer != 2) return new Dictionary<string, object>();
            if (phase >= 12 && phase <= 43 && hostingServed != (hostingOffer == 1 ? 2 : 9)) return new Dictionary<string, object>();
            if (phase < 12 && hostingServed != 0) return new Dictionary<string, object>();
            if (phase < 13 && (archiveProduct || managedDb)) return new Dictionary<string, object>();
            if (phase < 14 && archiveRestored != 0) return new Dictionary<string, object>();
            if (phase >= 14 && archiveRestored != (archiveProduct ? 3 : 0)) return new Dictionary<string, object>();

            var unitTier = s.GetInt("unit_tier");
            var rackTier = s.GetInt("rack_tier");
            var coolerTier = s.GetInt("cooler_tier");
            var netTier = s.GetInt("net_tier");
            var gearEnabled = s.GetBool("gear_enabled");
            if (unitTier < -1 || unitTier > 2 || rackTier < -1 || rackTier > 1 || coolerTier < -1 || coolerTier > 1 || netTier < -1 || netTier > 1)
                return new Dictionary<string, object>();
            if ((unitTier >= 0 || rackTier >= 0 || coolerTier >= 0 || netTier >= 0) != gearEnabled)
                return new Dictionary<string, object>();
            if (gearEnabled && (phase < 11 || s.GetBool("rack_owned") || s.GetBool("uplink")))
                return new Dictionary<string, object>();

            var portfolio = s.GetDict("portfolio");
            var migration = s.GetDict("migration");
            if (!CustomerLifecycle.Valid(portfolio, Math.Min(17, phase))) return new Dictionary<string, object>();
            if (!OperationsCycle.MigrationValid(migration, portfolio, phase)) return new Dictionary<string, object>();

            var activeCap = 0;
            if (OperationsCycle.IsActive(portfolio))
                activeCap = migration.GetBool("done", false) ? migration.GetInt("target", 0) : portfolio.GetInt("cap", 0);

            var week = s.GetDict("week");
            if (phase > 22 && (!week.TryGetValue("cash", out var weekCashObj) || !IsWhole(weekCashObj)))
                return new Dictionary<string, object>();
            var staffBuilds = s.GetDict("staff_builds");
            var weekCash = phase > 22 ? week.GetInt("cash") : cash + (Fees(s, hires, 21) + StaffHistoryBuildCost(staffBuilds, 21));
            if (!OperationsCycle.WeekValid(week, Math.Min(22, phase), weekCash, activeCap,
                Hiring.Present(s, "systems", 21), Hiring.Present(s, "dev", 21),
                BookMembers(books, 21), s.GetDict("salary_bridge").GetInt("due", 0)))
                return new Dictionary<string, object>();

            var sustain = s.GetDict("sustain");
            if (phase > 22)
            {
                var terms = CustomerLifecycle.Offer(portfolio.GetInt("profile", 0), portfolio.GetBool("priority", false));
                var expected = SustainedCycle.Begin(
                    weekCash - (Fees(s, hires, 21) + StaffHistoryBuildCost(staffBuilds, 21)),
                    OperationsCycle.IsActive(portfolio) && week.GetInt("renewal_paid", 0) > 0,
                    week.GetInt("queue", 0),
                    week.GetInt("release", 0),
                    migration.GetBool("done", false) ? migration.GetInt("target", 0) : portfolio.GetInt("cap", 0),
                    Hiring.Present(s, "systems", 23),
                    Hiring.Present(s, "dev", 23),
                    terms.GetInt("price", 0),
                    terms.GetInt("limit", 0),
                    terms.GetInt("credit", 0));
                var b23 = BookMembers(books, 23);
                if (b23 != null) GuidedStaff.Attach(expected, b23, week.GetInt("salary_due", 0));
                if (phase > 25 && (!sustain.TryGetValue("cash", out var susCashObj) || !IsWhole(susCashObj)))
                    return new Dictionary<string, object>();
                var sustainCash = phase > 25 ? sustain.GetInt("cash") : cash + (Fees(s, hires, 23) + StaffHistoryBuildCost(staffBuilds, 23));
                if (!SustainedCycle.Valid(sustain, expected, Math.Min(25, phase), sustainCash))
                    return new Dictionary<string, object>();
            }
            else if (sustain.Count > 0) return new Dictionary<string, object>();

            var growth = s.GetDict("growth");
            if (phase > 25)
            {
                var growing = GrowthContracts.Begin(
                    sustain.GetInt("cash") - (Fees(s, hires, 23) + StaffHistoryBuildCost(staffBuilds, 23)),
                    sustain.GetInt("arrears"),
                    sustain.GetBool("active"),
                    sustain.GetInt("cap"),
                    sustain.GetInt("queue"),
                    sustain.GetInt("progress"),
                    Hiring.Present(s, "systems", 26),
                    Hiring.Present(s, "dev", 26),
                    sustain.GetInt("fee"),
                    sustain.GetInt("term"),
                    sustain.GetInt("credit"),
                    portfolio.GetInt("profile"));
                var b26 = BookMembers(books, 26);
                if (b26 != null) GuidedStaff.Attach(growing, b26);
                if (phase > 29 && (!growth.TryGetValue("cash", out var grCashObj) || !IsWhole(grCashObj)))
                    return new Dictionary<string, object>();
                var growthCash = phase > 29 ? growth.GetInt("cash") : cash + (Fees(s, hires, 26) + StaffHistoryBuildCost(staffBuilds, 26));
                if (!GrowthContracts.Valid(growth, growing, Math.Min(29, phase), growthCash))
                    return new Dictionary<string, object>();
            }
            else if (growth.Count > 0) return new Dictionary<string, object>();

            var opDict = s.GetDict("operator");
            if (phase > 30)
            {
                if (!opDict.TryGetValue("stress", out var stressObj) || !IsWholeInRange(stressObj, 0, 1)
                    || !growth.GetBool("existing") || growth.GetInt("prospect") != 1)
                    return new Dictionary<string, object>();
                var grRecords = growth.GetList("records");
                var grOldId = grRecords.Count > 1 && grRecords[1] is Dictionary<string, object> gr1 ? gr1.GetString("old_id", "") : "";
                var op = OperatorChoice.Begin(
                    growth.GetInt("cash") - (Fees(s, hires, 26) + StaffHistoryBuildCost(staffBuilds, 26)),
                    growth.GetInt("debt"),
                    growth.GetInt("queue"),
                    growth.GetInt("cap"),
                    growth.GetInt("amount"),
                    growth.GetInt("limit"),
                    growth.GetInt("credit"),
                    grOldId,
                    Hiring.Present(s, "systems", 31),
                    Hiring.Present(s, "dev", 31),
                    opDict.GetInt("stress"));
                var b31 = BookMembers(books, 31);
                if (b31 != null) GuidedStaff.Attach(op, b31);
                if (phase > 32 && (!opDict.TryGetValue("cash", out var opCashObj) || !IsWhole(opCashObj)))
                    return new Dictionary<string, object>();
                var operatorCash = phase > 32 ? opDict.GetInt("cash") : cash + (Fees(s, hires, 31) + StaffHistoryBuildCost(staffBuilds, 31));
                if (!OperatorChoice.Valid(opDict, op, Math.Min(32, phase), operatorCash))
                    return new Dictionary<string, object>();
            }
            else if (opDict.Count > 0) return new Dictionary<string, object>();

            var siteDict = s.GetDict("site");
            if (phase > 33)
            {
                var opBill = opDict.GetDict("bill");
                if (!siteDict.TryGetValue("days", out var siteDaysObj) || !IsWhole(siteDaysObj)
                    || (siteDict.GetInt("days") != 2 && siteDict.GetInt("days") != 14)
                    || !opBill.GetBool("old_retained") || !opBill.GetBool("new_retained"))
                    return new Dictionary<string, object>();
                var baselineSite = SecondSite.Begin(
                    opDict.GetInt("cash") - (Fees(s, hires, 31) + StaffHistoryBuildCost(staffBuilds, 31)),
                    opDict.GetInt("debt"),
                    opDict.GetInt("queue"),
                    siteDict.GetInt("days"));
                var b34 = BookMembers(books, 34);
                if (b34 != null) GuidedStaff.Attach(baselineSite, b34);
                if (phase > 35 && (!siteDict.TryGetValue("cash", out var siteCashObj) || !IsWhole(siteCashObj)))
                    return new Dictionary<string, object>();
                var siteCash = phase > 35 ? siteDict.GetInt("cash") : cash + (Fees(s, hires, 34) + StaffHistoryBuildCost(staffBuilds, 34));
                if (!SecondSite.Valid(siteDict, baselineSite, Math.Min(35, phase), siteCash))
                    return new Dictionary<string, object>();
            }
            else if (siteDict.Count > 0) return new Dictionary<string, object>();

            var rivalDict = s.GetDict("rival");
            if (phase > 36)
            {
                var opBill = opDict.GetDict("bill");
                var renewal = RivalRenewal.Begin(
                    siteDict.GetInt("cash") - (Fees(s, hires, 34) + StaffHistoryBuildCost(staffBuilds, 34)),
                    siteDict.GetInt("debt"),
                    backup,
                    siteDict.GetInt("room") == 2 && siteDict.GetString("location", "") == "annex",
                    Math.Min(opDict.GetInt("compute"), opDict.GetInt("link")),
                    siteDict.GetInt("queue"),
                    opBill.GetString("old_id", ""),
                    Hiring.Present(s, "systems", 37),
                    Hiring.Present(s, "dev", 37));
                var b37 = BookMembers(books, 37);
                if (b37 != null) GuidedStaff.Attach(renewal, b37);
                if (phase > 39 && (!rivalDict.TryGetValue("cash", out var rivalCashObj) || !IsWhole(rivalCashObj)))
                    return new Dictionary<string, object>();
                var rivalryCash = phase > 39 ? rivalDict.GetInt("cash") : cash + (Fees(s, hires, 37) + StaffHistoryBuildCost(staffBuilds, 37));
                if (!RivalRenewal.Valid(rivalDict, renewal, Math.Min(39, phase), rivalryCash))
                    return new Dictionary<string, object>();
            }
            else if (rivalDict.Count > 0) return new Dictionary<string, object>();

            var goalDict = s.GetDict("goal");
            if (phase > 40)
            {
                var rivalBill = rivalDict.GetDict("bill");
                var rivalWon = rivalBill.GetBool("won", false);
                var clinicBid = rivalDict.GetInt("buyer", -1) == 1;
                var opBill = opDict.GetDict("bill");
                var target = CompanyGoal.Seed(
                    rivalDict.GetInt("cash") - (Fees(s, hires, 37) + StaffHistoryBuildCost(staffBuilds, 37)),
                    rivalDict.GetInt("debt"),
                    rivalDict.GetInt("queue"),
                    rivalDict.GetInt("capacity"),
                    rivalDict.GetBool("spare"),
                    rivalWon || !clinicBid,
                    rivalWon || clinicBid,
                    clinicBid && rivalWon ? rivalBill.GetInt("invoice") : growth.GetInt("amount"),
                    !clinicBid && rivalWon ? rivalBill.GetInt("invoice") : 260,
                    opBill.GetString("old_id", ""),
                    clinicBid && rivalWon && rivalDict.GetDict("report").GetInt("downtime", 0) == 1,
                    Hiring.Present(s, "systems", 41),
                    Hiring.Present(s, "dev", 41));
                var b41 = BookMembers(books, 41);
                if (b41 != null) GuidedStaff.Attach(target, b41);
                var terminalCash = cash + s.GetDict("calendar_collections").GetInt("43", 0);
                if (version >= 12)
                {
                    foreach (var kv in target)
                    {
                        if (!goalDict.TryGetValue(kv.Key, out var actual)) return new Dictionary<string, object>();
                        var bothNumeric = IsWhole(kv.Value) && IsWhole(actual);
                        if (!bothNumeric && kv.Value?.GetType() != actual?.GetType()) return new Dictionary<string, object>();
                    }
                }
                var goalCash = version >= 12 ? goalDict.GetInt("cash", -1) : cash + (Fees(s, hires, 41) + StaffHistoryBuildCost(staffBuilds, 41));
                if (!CompanyGoal.Valid(goalDict, target, phase, goalCash)) return new Dictionary<string, object>();

                if (version >= 12 && version < 19)
                {
                    var mgmt = s.GetDict("management");
                    if (!ManagementShift.Eligible(phase, goalDict, siteDict) || s.GetOrDefault("management") is not Dictionary<string, object>)
                        return new Dictionary<string, object>();
                    var mgmtCash = (version >= 13 && mgmt.ContainsKey("closed") && mgmt.ContainsKey("affected") && mgmt.ContainsKey("fee"))
                        ? goalDict.GetInt("cash") - (Hiring.Cost(hires, 41) + Hiring.Severances(s.GetDict("hr"), 41) + StaffHistoryBuildCost(staffBuilds, 41)) + ManagementShift.Delta(mgmt)
                        : terminalCash + s.GetDict("calendar_collections").GetInt("41", 0);
                    if (!ManagementShift.Valid(mgmt, goalDict, s.GetBool("role"), mgmtCash))
                        return new Dictionary<string, object>();
                }
                if (version >= 13 && version < 19)
                {
                    if (s.GetOrDefault("hosts") is not Dictionary<string, object> hostsDict) return new Dictionary<string, object>();
                    var mgmt = s.GetDict("management");
                    var start = goalDict.GetInt("cash") - (Fees(s, hires, 41) + StaffHistoryBuildCost(staffBuilds, 41)) + ManagementShift.Delta(mgmt);
                    if (version == 13 && !HostRoomValid(hostsDict, goalDict, mgmt, start, terminalCash))
                        return new Dictionary<string, object>();
                    if (version >= 14 && (s.GetOrDefault("team") is not Dictionary<string, object> || !TeamShiftValid(s)))
                        return new Dictionary<string, object>();
                }
            }
            else if (goalDict.Count > 0) return new Dictionary<string, object>();

            if (version == 19 && !OpenCompanyReplayValid(s, studioCharges)) return new Dictionary<string, object>();
            if (!PhysicalPlant.ValidHistory(s.GetDict("hosts"), s.GetDict("studio"))) return new Dictionary<string, object>();
            if (version >= 14 && version < 19)
            {
                var teamDict = s.GetDict("team");
                if (teamDict.ContainsKey("continuing") || teamDict.ContainsKey("hybrid_ticks")) return new Dictionary<string, object>();
                if (teamDict.ContainsKey("lab") != (version >= 15)
                    || teamDict.ContainsKey("recovery") != (version >= 16)
                    || teamDict.ContainsKey("market") != (version >= 17)
                    || teamDict.ContainsKey("expo") != (version == 18))
                    return new Dictionary<string, object>();
            }
            if (version >= 12 && phase != 43) return new Dictionary<string, object>();

            if (s.GetDict("studio").GetInt("scope", 0) == 1)
            {
                var layout = s.GetDict("studio");
                var items = layout.GetDict("items");
                if (s.ContainsKey("founder"))
                {
                    foreach (var k in new[] { "legacy_desk", "legacy_pc", "legacy_coffee", "decor_plant", "decor_rug", "decor_cabinet" })
                        if (items.ContainsKey(k)) return new Dictionary<string, object>();
                    var fieldMap = new Dictionary<string, string>
                    {
                        { "office_unit", "unit_tier" }, { "office_rack", "rack_tier" }, { "office_cooler", "cooler_tier" }
                    };
                    foreach (var kv in fieldMap)
                    {
                        if (items.ContainsKey(kv.Key) && !s.GetBool("rack_owned") && s.GetInt(kv.Value) < 0)
                            return new Dictionary<string, object>();
                    }
                }
                var entitled = OpenCompanyViewSite(s.GetDict("continued"), siteDict).GetInt("room", 0) > 0;
                if (layout.GetBool("annex_floor", false) && !entitled) return new Dictionary<string, object>();
                if (items.ContainsKey("annex_rack2") && !s.GetDict("hosts").GetBool("rack", false)) return new Dictionary<string, object>();
                var hostsExtra = s.GetDict("hosts").GetString("extra", "");
                if (items.ContainsKey("annex_extra") && hostsExtra != "wall" && hostsExtra != "tower") return new Dictionary<string, object>();
            }
            return outer;
        }

        public static bool LoadInto(Dictionary<string, object> obj, string basePath = null, bool verifyManual = false)
        {
            basePath ??= DefaultPath;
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
            obj["growth_history"] = GrowthHistory.NormalizeArray(s.GetOrDefault("growth_history"));
            obj["annual_report"] = AnnualReport.Normalize(s.GetOrDefault("annual_report"));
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
            obj[ProductIdentity.Key] = s.ContainsKey(ProductIdentity.Key) ? s[ProductIdentity.Key] : new Dictionary<string, object>();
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
            if (s.ContainsKey("studio") || s.ContainsKey("office") || s.ContainsKey("founder"))
                new Shift(obj).EnsureLayoutScope();
            CompanyInventory.AdoptLegacy(obj);
            if (!s.ContainsKey("rack_servers")) ModularRacks.StockOldCabinets(obj);

            var ms = new Dictionary<string, object>();
            foreach (var kv in s.GetDict("milestones"))
                ms[kv.Key] = Convert.ToInt32(kv.Value);
            obj["milestones"] = ms;

            var last = obj.GetDict("subscribers").GetDict("managed").GetDict("last");
            var recentClose = !s.ContainsKey("milestones")
                && last.Count > 0
                && !obj.GetDict("office").ContainsKey("night")
                && (last.GetInt("day", 0) == obj.GetInt("day", 0)
                    || (last.GetBool("night_done", false) && Math.Abs(obj.GetDict("office").GetDouble("minute", -1.0) - 540.0) < 1e-6));
            CompanyMilestones.Advance(obj, recentClose);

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

        public static bool SaveFrom(Dictionary<string, object> state, string basePath = null, bool verifyManual = false, bool outcomeShown = false)
        {
            basePath ??= DefaultPath;
            var a = ReadSlot(basePath, 0, verifyManual);
            var b = ReadSlot(basePath, 1, verifyManual);
            var seq = Math.Max(a.GetInt("seq", 0), b.GetInt("seq", 0)) + 1;
            var slot = a.GetInt("seq", 0) <= b.GetInt("seq", 0) ? 0 : 1;
            var dest = $"{basePath}{slot}.json";
            var tmp = dest + ".tmp";

            var s = new Dictionary<string, object>();
            foreach (var k in Fields)
                s[k] = state.TryGetValue(k, out var fv) && fv != null ? fv : DefaultFieldValue(k);

            CompanyMilestones.Advance(state);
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
                "ceo_policies", "subscribers", "company_events",
                "board_log", "board_invoice", "management", "hosts", "team",
                "continued", "staff_builds", "staff_books", "salary_bridge",
                "hires", "roster", "hr", "studio", "founder", "calendar_collections", ProductIdentity.Key
            })
            {
                if (IsNonEmpty(state, optKey)) s[optKey] = state[optKey];
            }
            if (IsNonEmpty(state, "scenario") && state["scenario"] is Dictionary<string, object> scDict)
            {
                var scCopy = scDict.Duplicate(true);
                if (outcomeShown && scCopy.ContainsKey("result")) scCopy["acknowledged"] = true;
                s["scenario"] = scCopy;
            }
            // Written since customers are carried by servers; a save without it still has to be stocked on load.
            if (IsNonEmpty(state, "studio")) s["rack_servers"] = true;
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
                var dir = Path.GetDirectoryName(tmp);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(tmp, payload);
                // Never report success (or rotate out a good generation) for a file that cannot be loaded back.
                if (ReadPath(tmp, verifyManual).Count == 0) { File.Delete(tmp); return false; }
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
