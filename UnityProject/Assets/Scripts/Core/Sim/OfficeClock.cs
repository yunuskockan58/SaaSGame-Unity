using System;
using System.Collections.Generic;
using System.Linq;
using SaaSGame.Core.Office;
using CloudDatacenter = SaaSGame.Core.Sim.CloudDatacenter;

namespace SaaSGame.Core.Sim
{
    public class OfficeClock
    {
        public const double IncidentMinute = 1560.0; // 02:00, next civil date
        public const double Sunrise = 1980.0;
        public const double ExtraClose = 1200.0;
        public const double NeedLimit = 85.0;
        public const double Open = 540.0;
        public const double Close = 1080.0;
        public static readonly List<int> Speeds = new List<int> { 0, 1, 2, 4, 8 };

        public static readonly List<int> StageEnd = new List<int> { 10, 25, 55, 80, 95, 100 };
        public static readonly List<string> StageTr = new List<string> { "Analiz", "Tasarım", "Arayüz", "Uygulama mantığı", "Test", "Yayın" };
        public static readonly List<string> StageEn = new List<string> { "Analysis", "Design", "Interface", "Application logic", "Testing", "Release" };

        public static readonly double[][] FounderStage =
        {
            new[] { 1.30, 1.25, 1.0, 1.0, 1.0, 1.0 },  // consultant
            new[] { 1.0, 1.0, 1.25, 1.30, 1.0, 1.0 },  // developer
            new[] { 1.0, 1.0, 1.0, 1.0, 1.30, 1.35 },  // systems
        };

        public static readonly Dictionary<string, double[]> StaffStage = new Dictionary<string, double[]>
        {
            ["systems"] = new[] { 1.15, 0.85, 0.70, 0.80, 1.35, 1.45 },
            ["dev"] = new[] { 1.05, 1.25, 1.35, 1.40, 1.10, 1.05 },
            ["support"] = new[] { 0.95, 0.72, 0.62, 0.62, 0.90, 0.78 },
            ["network"] = new[] { 1.05, 0.90, 0.65, 0.78, 1.55, 1.65 },
        };

        public const int LateTrust = 5;
        public static readonly List<int> Phases = new List<int> { 0, 1, 2, 3, 5, 6, 8 };
        public const double EventMinute = 660.0;

        public static readonly List<string> MonthTr = new List<string> { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };
        public static readonly List<string> MonthEn = new List<string> { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

        // Hooks for unmigrated sim modules (starting_scenarios, resilience_ops, product_studio,
        // product_portfolio, modular_racks, prepaid_contracts, ceo_policies runtime, sim methods)
        public static Func<Dictionary<string, object>, bool> ScenariosPending = _ => false;
        public static Action<Dictionary<string, object>, bool> ScenariosEvaluate = (_, _) => { };
        public static Action<Dictionary<string, object>> ResilienceProcessDay = _ => { };
        public static Action<Dictionary<string, object>> ResilienceProcessRegion = _ => { };
        public static Func<Dictionary<string, object>, int, bool> ResilienceFailoverActive = (_, _) => false;
        public static Action<Dictionary<string, object>, int> ProductStudioAdvanceDay = (_, _) => { };
        public static Func<Dictionary<string, object>, int> PortfolioSavedFeature = s => s.GetInt("feature", 0);
        public static Action<Dictionary<string, object>, double> ModularRacksAdvance = (_, _) => { };
        public static Func<Dictionary<string, object>, double> ModularRacksOutageMitigation = _ => 0.0;
        public static Action<Dictionary<string, object>> PrepaidCollectDue = _ => { };
        public static Func<Dictionary<string, object>, List<object>> ProductsPending = _ => new List<object>();
        public static Action<Dictionary<string, object>, int, bool> ProductsCloseNight = (_, _, _) => { };
        public static Action<Dictionary<string, object>> ProductsOpenDay = _ => { };
        public static Action<Dictionary<string, object>> CeoDayTick = _ => { };
        public static Action<Dictionary<string, object>, int> CeoRecordLeaderPay = (_, _) => { };
        public static Action<Dictionary<string, object>> CeoRunMaintenance = _ => { };
        public static Func<Dictionary<string, object>, bool> CeoHasExpert = _ => false;
        public static Func<Dictionary<string, object>, int, int> CeoNightChoice = (_, req) => req;
        public static Action<Dictionary<string, object>, int, int, int, int, bool> CeoRecordNight = (_, _, _, _, _, _) => { };

        public static Func<Dictionary<string, object>, List<Dictionary<string, object>>> SimEmployees = _ => new List<Dictionary<string, object>>();
        public static Func<Dictionary<string, object>, int> SimDailyWages = _ => 0;
        public static Func<Dictionary<string, object>, int> SimFeaturePoints = s => s.GetInt("feature", 0);
        public static Func<Dictionary<string, object>, string> SimSelectedProduct = _ => "";
        public static Func<Dictionary<string, object>, int, int> SimOfferHours = (_, sel) => sel == 1 ? 4 : 3;
        public static Func<Dictionary<string, object>, int, int> SimOfferFee = (_, sel) => sel == 1 ? 720 : 480;
        public static Action<Dictionary<string, object>, bool> SimWork = (_, _) => { };
        public static Action<Dictionary<string, object>, bool, bool> SimBranch = (_, _, _) => { };
        public static Action<Dictionary<string, object>, int> SimTeamWork = (_, _) => { };
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };
        public static Func<Dictionary<string, object>, bool> SimHasOnCallSpecialist = _ => false;
        public static Action<Dictionary<string, object>, bool> SimContinueLiveSaasDay = (_, _) => { };
        public static Action<Dictionary<string, object>> SimFinishTeamDayForHosting = _ => { };
        public static Action<Dictionary<string, object>> SimFinishTeamDay = _ => { };
        public static Action<Dictionary<string, object>> SimCloseCashDay = _ => { };
        public static Action<Dictionary<string, object>, int, bool> SimDispatch = (_, _, _) => { };
        public static Action<Dictionary<string, object>> SimRefreshLiveSaasLeads = _ => { };
        public static Action<Dictionary<string, object>> SimResolveNight = _ => { };

        private static Dictionary<string, object> OfficeDict(Dictionary<string, object> s)
        {
            if (!s.TryGetValue("office", out var obj) || obj is not Dictionary<string, object> d)
            {
                d = new Dictionary<string, object>();
                s["office"] = d;
            }
            return d;
        }

        public static string DateText(int day, bool en)
        {
            var dt = DateTimeOffset.FromUnixTimeSeconds(1799020800L + (day - 1L) * 86400L).UtcDateTime;
            string month = (en ? MonthEn : MonthTr)[dt.Month - 1];
            return en ? $"{month} {dt.Day}, {dt.Year}" : $"{dt.Day} {month} {dt.Year}";
        }

        public static Dictionary<string, object> Seed(Dictionary<string, object> s) => Initial(s);

        private static Dictionary<string, object> Initial(Dictionary<string, object> s)
        {
            int spent = 8 - s.GetInt("time", 8);
            int phase = s.GetInt("phase", 0);
            bool product = s.GetBool("product", false);
            int extra = (phase >= 3 && !product) ? 1 : 0;
            bool active = phase == 1;
            int selected = s.GetInt("selected", 0);
            int invoice = s.GetInt("invoice", 0);
            return new Dictionary<string, object>
            {
                ["day"] = s.GetInt("day", 1),
                ["minute"] = Open + 60.0 * (spent + (spent > 3 ? 1 : 0)),
                ["speed"] = 1,
                ["job"] = active ? "client" : "",
                ["done"] = active ? 60.0 * (SimOfferHours(s, selected) - s.GetInt("remaining", 0)) : 0.0,
                ["crew"] = new Dictionary<string, object>(),
                ["owner_credit"] = 0.0,
                ["history"] = new Dictionary<string, object>
                {
                    ["clients"] = invoice > 0 ? 1 : 0,
                    ["custom"] = extra,
                    ["revenue"] = invoice + 340 * extra,
                },
            };
        }

        public static void Ensure(Dictionary<string, object> s)
        {
            var office = OfficeDict(s);
            if (office.IsEmpty())
            {
                office = Initial(s);
                s["office"] = office;
                CompanyInventory.AdoptLegacy(s);
            }
            if (s.GetInt("phase", 0) == 7 && !office.ContainsKey("night"))
            {
                office["minute"] = Close;
                office["night"] = new Dictionary<string, object>
                {
                    ["status"] = "running",
                    ["resume"] = Math.Max(1, office.GetInt("speed", 1)),
                };
            }
            CalendarLedger.Ensure(s, office.GetInt("day", 1));
            if (!office.ContainsKey("owner_credit"))
            {
                double pending = 0.0;
                string job = office.GetString("job", "");
                if (job == "client") pending = office.GetDouble("done", 0.0) % 60.0;
                else if (job == "custom" || job == "product") pending = office.GetDouble("done", 0.0);
                office["owner_credit"] = 0.0;
                ChargeOwner(s, Math.Min(60.0 * s.GetInt("time", 0), pending));
            }
        }

        public static double OwnerMinutes(Dictionary<string, object> s)
        {
            Ensure(s);
            return 60.0 * s.GetInt("time", 0) + s.GetDict("office").GetDouble("owner_credit", 0.0);
        }

        public static void ChargeOwner(Dictionary<string, object> s, double amount)
        {
            if (amount <= 0.0) return;
            var office = OfficeDict(s);
            double left = amount - office.GetDouble("owner_credit", 0.0);
            int hours = Math.Max(0, (int)Math.Ceiling((left - 1e-8) / 60.0));
            s["time"] = s.GetInt("time", 0) - hours;
            office["owner_credit"] = Math.Max(0.0, hours * 60.0 - left);
        }

        public static bool FounderStationFree(Dictionary<string, object> s, string deskId, double minute = -1.0)
        {
            var studio = s.GetDict("studio");
            if (studio.GetDict("items").GetDict(deskId).GetString("kind", "") != "desk") return false;
            var office = s.GetDict("office");
            double at = minute >= 0.0 ? minute : office.GetDouble("minute", Open);
            return HybridDesk.ActiveWorker(studio, deskId, office.GetInt("day", s.GetInt("day", 1)), at) == "";
        }

        public static bool SeatedProjectStaff(Dictionary<string, object> s)
        {
            var people = SimEmployees(s);
            var office = s.GetDict("office");
            var workers = office.GetDict("crew").GetList("workers");
            var studio = s.GetDict("studio");
            int day = office.GetInt("day", 1);
            double minute = office.GetDouble("minute", Open);
            for (int i = 0; i < people.Count; i++)
            {
                var e = people[i];
                if (e == null || e.Count == 0) continue;
                if (i < workers.Count && workers[i] is Dictionary<string, object> w)
                {
                    string duty = w.GetString("duty", "auto");
                    if (duty == "support" || duty == "off") continue;
                }
                string desk = HybridDesk.StationFor(studio, e.GetString("id", ""), day, minute);
                if (desk != "" && !StudioLayout.Computer(studio, desk).IsEmpty()) return true;
            }
            return false;
        }

        private static bool Number(object n, double limit, bool whole = true)
        {
            double val;
            if (n is int i) val = i;
            else if (n is long l) val = l;
            else if (n is double d) val = d;
            else if (n is float f) val = f;
            else return false;
            return double.IsFinite(val) && val >= 0.0 && val <= limit && (!whole || val == Math.Floor(val));
        }

        public static Dictionary<string, object> Terms(Dictionary<string, object> s, string job, int selected = -1)
        {
            double effort = 180.0;
            int window;
            if (job == "client")
            {
                if (selected != 0 && selected != 1) return new Dictionary<string, object>();
                effort = SimOfferHours(s, selected) * 60.0;
                window = selected;
            }
            else if (job == "custom") window = 1;
            else if (job == "product") window = 2;
            else return new Dictionary<string, object>();

            var office = s.GetDict("office");
            var first = FinishTime(office.GetDouble("minute", Open), effort);
            return new Dictionary<string, object>
            {
                ["day"] = office.GetInt("day", s.GetInt("day", 1)) + Math.Max(window, first.X),
                ["minute"] = (int)Close,
                ["trust_cost"] = LateTrust,
            };
        }

        public static void BindContract(Dictionary<string, object> s, string job, int selected = -1)
        {
            var quote = Terms(s, job, selected);
            if (quote.IsEmpty()) return;
            quote["late"] = false;
            var office = OfficeDict(s);
            office["deadline"] = quote;
            office["job"] = job;
            office["done"] = 0.0;
        }

        private static bool Late(Dictionary<string, object> d)
        {
            var end = d.GetDict("deadline");
            int day = d.GetInt("day", 1);
            int endDay = end.GetInt("day", 1);
            return day > endDay || (day == endDay && d.GetDouble("minute", Open) > end.GetDouble("minute", Close));
        }

        private static void AssessLate(Dictionary<string, object> s)
        {
            var d = OfficeDict(s);
            if (d.ContainsKey("deadline"))
            {
                var dl = d.GetDict("deadline");
                if (!dl.GetBool("late", false) && Late(d))
                {
                    s["trust"] = Math.Max(0, s.GetInt("trust", 0) - dl.GetInt("trust_cost", LateTrust));
                    dl["late"] = true;
                }
            }
        }

        private static bool ValidDeadline(Dictionary<string, object> d)
        {
            if (!d.ContainsKey("deadline")) return true;
            if (d["deadline"] is not Dictionary<string, object> q || q.Count != 4) return false;
            string job = d.GetString("job", "");
            if (job != "client" && job != "custom" && job != "product" && job != "contract") return false;
            if (!Number(q.GetValueOrDefault("day"), 1000002) || q.GetInt("day", 0) < 1) return false;
            if (!Number(q.GetValueOrDefault("minute"), Close) || q.GetInt("minute", -1) != (int)Close) return false;
            if (!Number(q.GetValueOrDefault("trust_cost"), LateTrust) || q.GetInt("trust_cost", -1) != LateTrust) return false;
            if (!q.TryGetValue("late", out var lateObj) || lateObj is not bool late) return false;
            return late == Late(d);
        }

        private static double ProjectSize(Dictionary<string, object> s)
        {
            string job = s.GetDict("office").GetString("job", "");
            return job switch
            {
                "contract" => 60.0 * ContractBoard.Active(s).GetDouble("hours", 0.0),
                "client" => 60.0 * SimOfferHours(s, s.GetInt("selected", 0)),
                "product" or "custom" => 180.0,
                _ => 0.0,
            };
        }

        private static List<int> Edges(Dictionary<string, object> s)
        {
            return s.GetDict("office").GetString("job", "") == "contract"
                ? ContractBoard.Edges(ContractBoard.Active(s).GetString("profile", ""))
                : StageEnd;
        }

        private static int Stage(double done, double size, List<int> ends = null)
        {
            ends ??= StageEnd;
            for (int i = 0; i < ends.Count - 1; i++)
                if (done < size * ends[i] / 100.0 - 1e-8) return i;
            return StageEnd.Count - 1;
        }

        public static string StageName(Dictionary<string, object> s, bool en)
        {
            double size = ProjectSize(s);
            if (size <= 0.0) return "";
            return (en ? StageEn : StageTr)[Stage(s.GetDict("office").GetDouble("done", 0.0), size, Edges(s))];
        }

        private static double Factor(Dictionary<string, object> s, int stage, bool employee, string role)
        {
            double planning = ((stage == 0 || stage == 1) && WorkstationConditions.MeetingAccess(s.GetDict("studio")))
                ? WorkstationConditions.MEETING_SPEED
                : 1.0;
            var office = s.GetDict("office");
            if (employee && (role == "support" || role == "network"))
            {
                if (office.GetString("job", "") == "contract")
                {
                    string profile = ContractBoard.Active(s).GetString("profile", "");
                    if (role == "support" && profile == "urgent") return planning * 1.65;
                    if (role == "network" && (profile == "migration" || profile == "cloud_setup")) return planning * 1.75;
                }
                return planning * StaffStage[role][stage];
            }
            if (!office.ContainsKey("deadline"))
                return planning * ((employee && role == "systems") ? 0.2 : 1.0);
            if (employee)
                return planning * (StaffStage.TryGetValue(role, out var arr) ? arr[stage] : 1.0);
            var founder = s.GetDict("founder");
            if (founder.IsEmpty()) return planning;
            return planning * FounderStage[MathHelpers.Clampi(founder.GetInt("skill", 0), 0, 2)][stage];
        }

        public static Vector2Int EstimatedFinish(Dictionary<string, object> s, double baseRate, List<Dictionary<string, object>> team = null, bool withOwner = true)
        {
            baseRate *= CompanyEvents.SpeedFactor(s) * CrisisDirector.ProductivityMultiplier(s, "founder");
            double size = ProjectSize(s);
            var office = s.GetDict("office");
            double curMin = office.GetDouble("minute", Open);
            if (size <= 0.0)
                return FinishTime(curMin, Left(s) / Math.Max(0.01, baseRate), CloseFor(s));

            double spent = office.GetDouble("done", 0.0);
            double minutes = 0.0;
            var ends = Edges(s);
            for (int i = 0; i < ends.Count; i++)
            {
                double edge = size * ends[i] / 100.0;
                if (edge > spent)
                {
                    double combined = withOwner ? baseRate * Factor(s, i, false, "") : 0.0;
                    if (team != null)
                    {
                        foreach (var worker in team)
                        {
                            combined += worker.GetDouble("rate", 1.0)
                                * Factor(s, i, true, worker.GetString("role", ""))
                                * StaffTraits.TaskRate(worker.GetString("trait", ""), "project", i);
                        }
                    }
                    minutes += (edge - spent) / Math.Max(0.01, combined);
                    spent = edge;
                }
            }
            return FinishTime(curMin, minutes, CloseFor(s));
        }

        public static bool ValidFeatureBank(object bankObj)
        {
            if (bankObj is not Dictionary<string, object> bank || bank.Count > 4) return false;
            foreach (var kv in bank)
            {
                string id = kv.Key;
                if (id != "booking" && id != "logpulse" && id != "payshield" && id != "cloudvault") return false;
                if (!Number(kv.Value, 60.0, false) || Convert.ToDouble(kv.Value) >= 60.0) return false;
            }
            return true;
        }

        public static bool Valid(Dictionary<string, object> d, Dictionary<string, object> s)
        {
            if (d.ContainsKey("feature_bank") && !ValidFeatureBank(d["feature_bank"])) return false;
            if (d.ContainsKey("owner_credit") && (!Number(d["owner_credit"], 60.0, false) || Convert.ToDouble(d["owner_credit"]) >= 60.0)) return false;
            if (!Number(d.GetValueOrDefault("founder_need", 0.0), 100.0, false)) return false;
            bool hasNight = d.ContainsKey("night");
            double minVal = d.GetDouble("minute", -1.0);
            int dayVal = d.GetInt("day", 0);
            if (d.ContainsKey("calendar") && !CalendarLedger.Valid(d["calendar"], dayVal + ((hasNight && minVal >= 1440.0) ? 1 : 0), s.GetValueOrDefault("studio"), s.GetDict("scenario")))
                return false;
            if (!ValidNight(d, s)) return false;
            if (d.ContainsKey("part_epoch") && !CompanyInventory.IntOk(d["part_epoch"], 1, CompanyInventory.MaxDay)) return false;
            if (d.ContainsKey("part_minutes") && !CompanyInventory.ValidMeter(d["part_minutes"])) return false;
            if (d.ContainsKey("maintenance") && !EquipmentMaintenance.ValidLedger(d["maintenance"])) return false;

            int expectedSize = 7
                + (d.ContainsKey("feature_bank") ? 1 : 0)
                + (d.ContainsKey("board_id") ? 1 : 0)
                + (d.ContainsKey("part_epoch") ? 1 : 0)
                + (d.ContainsKey("part_minutes") ? 1 : 0)
                + (d.ContainsKey("maintenance") ? 1 : 0)
                + (d.ContainsKey("calendar") ? 1 : 0)
                + (hasNight ? 1 : 0)
                + (d.ContainsKey("night_report") ? 1 : 0)
                + (d.ContainsKey("founder_need") ? 1 : 0)
                + (d.ContainsKey("deadline") ? 1 : 0)
                + (d.ContainsKey("wages_due") ? 1 : 0)
                + (d.ContainsKey("owner_credit") ? 1 : 0);

            if (d.Count != expectedSize || !Number(d.GetValueOrDefault("wages_due", 0), 245000000.0)) return false;
            if (!d.TryGetValue("crew", out var crewObj) || crewObj is not Dictionary<string, object>) return false;
            if (!d.TryGetValue("history", out var histObj) || histObj is not Dictionary<string, object> h) return false;

            int sPhase = s.GetInt("phase", 0);
            int sDay = s.GetInt("day", 1);
            if (!Number(d.GetValueOrDefault("day"), 1000000.0) || dayVal < (sPhase == 4 ? 1 : sDay - ((sPhase == 8 && hasNight) ? 1 : 0))) return false;
            double latest = hasNight ? Sunrise : (d.ContainsKey("calendar") ? ExtraClose : Close);
            if (!Number(d.GetValueOrDefault("minute"), latest, false) || minVal < Open) return false;
            if (!Number(d.GetValueOrDefault("speed"), 8.0) || !Speeds.Contains(d.GetInt("speed", -1))) return false;
            if (!Number(d.GetValueOrDefault("done"), 1000000000.0, false) || !d.TryGetValue("job", out var jobObj) || jobObj is not string job) return false;
            if (!ValidDeadline(d)) return false;

            var ledger = ContractBoard.Audit(s.GetDict("board_log"), dayVal);
            if (ledger.IsEmpty()) return false;
            int lPaid = ledger.GetInt("paid", 0);
            int lTotal = ledger.GetInt("total", 0);
            int lSide = ledger.GetInt("side", 0);

            if (h.Count != 3 || !Number(h.GetValueOrDefault("clients"), dayVal + lPaid) || !Number(h.GetValueOrDefault("custom"), dayVal)) return false;
            if (!Number(h.GetValueOrDefault("revenue"), 1060.0 * dayVal + lTotal)) return false;
            int hClients = h.GetInt("clients", 0);
            int hCustom = h.GetInt("custom", 0);
            double hRevenue = h.GetDouble("revenue", 0.0);
            int fixedClients = hClients - lPaid;
            if (fixedClients < 0) return false;
            double premium = hRevenue - lTotal - 340.0 * hCustom - 480.0 * fixedClients;
            if (premium < 0.0 || premium > 240.0 * fixedClients || ((int)premium) % 240 != 0) return false;
            int invoice = s.GetInt("invoice", 0);
            bool product = s.GetBool("product", false);
            int selected = s.GetInt("selected", -1);
            if (hClients - lSide != hCustom + ((invoice > 0 && (sPhase == 2 || product)) ? 1 : 0)) return false;
            if (invoice > 0 && (hClients == 0 || (selected == 1 && premium == 0.0) || (selected == 0 && premium == 240.0 * fixedClients))) return false;

            double done = d.GetDouble("done", 0.0);
            if (d.ContainsKey("board_id") || job == "contract")
            {
                if (!d.TryGetValue("board_id", out var bidObj) || bidObj is not string boardId || job != "contract") return false;
                if ((sPhase != 0 && sPhase != 2 && sPhase != 8) || !d.ContainsKey("deadline")) return false;
                var q = ContractBoard.ById(boardId);
                bool isV2 = boardId.StartsWith("v2:");
                if (!isV2 && ((sPhase != 0 && sPhase != 2) || hClients < 1)) return false;
                if (isV2 && !(product || hClients >= 2)) return false;
                var dl = d.GetDict("deadline");
                return !q.IsEmpty()
                    && ContractBoard.IdDay(boardId) <= dayVal
                    && !s.GetDict("board_log").ContainsKey(boardId)
                    && done < q.GetDouble("hours", 0.0) * 60.0
                    && dl.GetInt("day", -1) == q.GetInt("deadline_day", -2)
                    && dl.GetInt("minute", -1) == q.GetInt("deadline_minute", -2);
            }
            if (sPhase == 1)
            {
                if (selected != 0 && selected != 1) return false;
                int hours = 3 + selected;
                int rem = s.GetInt("remaining", 0);
                return job == "client" && rem >= 1 && (int)Math.Floor(done / 60.0) == hours - rem;
            }
            return job switch
            {
                "" => done == 0.0,
                "custom" or "product" => sPhase == 2 && (d.ContainsKey("owner_credit") || s.GetInt("time", 0) >= 3) && done < 180.0,
                "feature" => sPhase == 8 && PortfolioSavedFeature(s) < 6 && done < (PortfolioSavedFeature(s) + 1) * 60.0,
                "support" => sPhase == 8 && s.GetInt("queue", 0) > 0,
                _ => false,
            };
        }

        public static bool Available(Dictionary<string, object> s, string job)
        {
            Ensure(s);
            var office = s.GetDict("office");
            if (office.GetString("job", "") != "" || office.GetDouble("minute", Open) >= CloseFor(s)) return false;
            int phase = s.GetInt("phase", 0);
            int time = s.GetInt("time", 0);
            return job switch
            {
                "client" => phase == 0 || (phase == 1 && (OwnerMinutes(s) > 0.0 || SeatedProjectStaff(s))),
                "custom" or "product" => phase == 2 && (OwnerMinutes(s) >= 180.0 || SeatedProjectStaff(s)) && (job == "custom" || s.GetInt("cash", 0) >= 180),
                "support" => phase == 8 && s.GetInt("queue", 0) > 0 && time > 0,
                "feature" => phase == 8 && SimFeaturePoints(s) < 6 && time > 0,
                _ => false,
            };
        }

        public static bool Start(Dictionary<string, object> s, string job)
        {
            Ensure(s);
            var office = OfficeDict(s);
            string curJob = office.GetString("job", "");
            if (job == "contract" && curJob == "contract") return office.GetDouble("minute", Open) < CloseFor(s);
            if (job == "client" && s.GetInt("phase", 0) == 1 && curJob == "client") return office.GetDouble("minute", Open) < CloseFor(s);
            if (!Available(s, job) || s.GetInt("phase", 0) == 0) return false;
            office["job"] = job;
            office["done"] = 0.0;
            if (job == "feature" && office.ContainsKey("feature_bank"))
            {
                var bank = office.GetDict("feature_bank");
                string id = SimSelectedProduct(s);
                office["done"] = bank.GetDouble(id, 0.0);
                bank.Remove(id);
                if (bank.IsEmpty()) office.Remove("feature_bank");
            }
            if (job == "custom" || job == "product") BindContract(s, job);
            return true;
        }

        private static void Clear(Dictionary<string, object> d)
        {
            d.Remove("deadline");
            d.Remove("board_id");
            d["job"] = "";
            d["done"] = 0.0;
        }

        public static void Sync(Dictionary<string, object> s)
        {
            Ensure(s);
            var office = OfficeDict(s);
            string job = office.GetString("job", "");
            if ((job == "support" && s.GetInt("queue", 0) == 0) || (job == "feature" && SimFeaturePoints(s) == 6))
                Clear(office);
        }

        public static double Left(Dictionary<string, object> s)
        {
            Ensure(s);
            var office = s.GetDict("office");
            double done = office.GetDouble("done", 0.0);
            double part = done % 60.0;
            return office.GetString("job", "") switch
            {
                "contract" => ProjectSize(s) - done,
                "client" => s.GetInt("remaining", 0) * 60.0 - part,
                "custom" or "product" => 180.0 - done,
                "support" => Math.Max(0.0, s.GetInt("queue", 0) * 60.0 - part),
                "feature" => Math.Max(0.0, (6 - SimFeaturePoints(s)) * 60.0 - part),
                _ => 0.0,
            };
        }

        public static double Progress(Dictionary<string, object> s)
        {
            double remaining = Left(s);
            double done = s.GetDict("office").GetDouble("done", 0.0);
            return remaining > 0.0 ? done / (done + remaining) : 0.0;
        }

        public static Vector2Int FinishTime(double minute, double effort, double firstClose = Close)
        {
            int dayOffset = 0;
            while (effort > 0.0)
            {
                if (minute >= firstClose)
                {
                    firstClose = Close;
                    minute = Open;
                    dayOffset += 1;
                }
                if (minute >= 720.0 && minute < 780.0) minute = 780.0;
                double avail = Math.Min(effort, (minute < 720.0 ? 720.0 : firstClose) - minute);
                minute += avail;
                effort -= avail;
            }
            return new Vector2Int(dayOffset, (int)Math.Ceiling(minute - 0.000001));
        }

        public static double Produce(Dictionary<string, object> s, double minutes, bool employee = false, double rate = 1.0, string role = "", string personality = "")
        {
            Ensure(s);
            double elapsed = 0.0;
            if (!double.IsFinite(minutes) || !double.IsFinite(rate) || rate <= 0.0) return elapsed;
            var d = OfficeDict(s);
            while (minutes > 1e-8 && d.GetString("job", "") != "" && ProductsPending(s).Count == 0)
            {
                string job = d.GetString("job", "");
                bool project = job == "client" || job == "custom" || job == "product" || job == "contract";
                if (employee && !project) return elapsed;
                if (job == "product" && s.GetInt("cash", 0) < 180) return elapsed;
                if (!employee)
                {
                    if (project)
                    {
                        minutes = Math.Min(minutes, OwnerMinutes(s) * rate);
                        if (minutes <= 1e-8) return elapsed;
                    }
                    else if (s.GetInt("time", 0) <= 0) return elapsed;
                }
                double done = d.GetDouble("done", 0.0);
                double hourEdge = 60.0 * (Math.Floor(done / 60.0) + 1.0);
                double edge = hourEdge;
                double factor = 1.0;
                if (project)
                {
                    double size = ProjectSize(s);
                    var ends = Edges(s);
                    int stage = Stage(done, size, ends);
                    edge = Math.Min(edge, size * ends[stage] / 100.0);
                    factor = Factor(s, stage, employee, role) * StaffTraits.TaskRate(personality, "project", stage);
                }
                double used = Math.Min(minutes, (edge - done) / factor);
                elapsed += used / rate;
                if (project && !employee) ChargeOwner(s, used / rate);
                done += used * factor;
                d["done"] = done;
                minutes -= used;
                if (done < edge - 1e-8) break;
                d["done"] = edge;
                if (edge < hourEdge - 1e-8) continue;

                var hist = d.GetDict("history");
                if (!d.ContainsKey("history")) d["history"] = hist;
                switch (job)
                {
                    case "contract":
                        if (edge >= ProjectSize(s))
                        {
                            ContractBoard.Complete(s);
                            Clear(d);
                        }
                        break;
                    case "client":
                        SimWork(s, true);
                        if (s.GetInt("phase", 0) == 2)
                        {
                            hist["clients"] = hist.GetInt("clients", 0) + 1;
                            hist["revenue"] = hist.GetInt("revenue", 0) + s.GetInt("invoice", 0);
                            Clear(d);
                        }
                        break;
                    case "custom":
                    case "product":
                        if (edge == 180.0)
                        {
                            SimBranch(s, job == "product", true);
                            if (s.GetInt("phase", 0) == 3)
                            {
                                hist["custom"] = hist.GetInt("custom", 0) + 1;
                                hist["revenue"] = hist.GetInt("revenue", 0) + 340;
                            }
                            Clear(d);
                        }
                        break;
                    case "support":
                    case "feature":
                        SimTeamWork(s, job == "feature" ? 1 : 0);
                        Sync(s);
                        break;
                }
            }
            return elapsed;
        }

        public static int Penalty(Dictionary<string, object> s)
        {
            string job = s.GetDict("office").GetString("job", "");
            if (job == "contract") return ContractBoard.Active(s).GetInt("cancel_fee", 0);
            int phase = s.GetInt("phase", 0);
            int selected = s.GetInt("selected", -1);
            if (job == "client" && phase == 1 && (selected == 0 || selected == 1))
                return (int)Math.Ceiling(SimOfferFee(s, selected) / 5.0);
            if (job == "custom" && phase == 2) return 68;
            return 0;
        }

        public static bool Cancel(Dictionary<string, object> s)
        {
            int charge = Penalty(s);
            if (charge == 0) return false;
            var office = OfficeDict(s);
            if (office.GetString("job", "") == "contract") ContractBoard.MarkCancelled(s);
            int cash = s.GetInt("cash", 0);
            if (cash < charge) s["trust"] = Math.Max(0, s.GetInt("trust", 0) - 5);
            int paid = Math.Min(cash, charge);
            s["cash"] = cash - paid;
            SimRecordCash(s, "cancel", paid);
            if (s.GetInt("phase", 0) == 1)
            {
                s["phase"] = 0;
                s["remaining"] = 0;
                s["selected"] = -1;
                s["time"] = 8;
                office["owner_credit"] = 0.0;
            }
            Clear(office);
            s["headline"] = "İş iptal edildi.";
            return true;
        }

        public static double FounderFocus(Dictionary<string, object> s)
        {
            return s.GetDict("office").GetDouble("founder_need", 0.0) >= NeedLimit - 1e-8 ? 0.92 : 1.0;
        }

        public static void FounderRest(Dictionary<string, object> s)
        {
            OfficeDict(s).Remove("founder_need");
        }

        private static void AtStation(Dictionary<string, object> s, double start, double end, double baseRate, string desk)
        {
            var office = OfficeDict(s);
            double clock = start;
            while (clock < end - 1e-8 && office.GetString("job", "") != "")
            {
                if (!FounderStationFree(s, desk, clock))
                {
                    if (clock >= 780.0 && clock < Close && end > Close)
                    {
                        clock = Close;
                        continue;
                    }
                    return;
                }
                var c = WorkstationConditions.Measure(s, desk, clock);
                double boundary = c.GetDouble("next_change", end);
                double span = Math.Min(end, boundary > clock ? boundary : end) - clock;
                double need = office.GetDouble("founder_need", 0.0);
                double gain = c.GetDouble("need_rate", 0.0);
                bool reachesLimit = need < NeedLimit - 1e-8 && gain > 0.0 && (NeedLimit - need) / gain <= span;
                if (reachesLimit) span = (NeedLimit - need) / gain;
                double actualRate = baseRate * c.GetDouble("net_speed", 1.0) * FounderFocus(s);
                double used = Produce(s, span * actualRate, false, actualRate);
                if (used <= 0.0) return;
                CompanyInventory.RecordUse(s, desk, used);
                office["founder_need"] = (reachesLimit && Math.Abs(used - span) < 1e-8)
                    ? NeedLimit
                    : Math.Min(100.0, need + used * gain);
                if (used < span - 1e-8) return;
                clock += span;
            }
        }

        public static double Advance(Dictionary<string, object> s, double delta, bool producing, double rate = 1.0, string deskId = "")
        {
            if (ScenariosPending(s)) return 0.0;
            var office = s.GetDict("office");
            var ceo = s.GetDict("ceo_policies");
            bool anyAuto = ceo.GetBool("auto_burst", false)
                || ceo.GetBool("auto_accept_leads", false)
                || ceo.GetBool("auto_support_routing", false)
                || ceo.GetBool("auto_maintenance", false);
            if (s.GetInt("phase", 0) == 8 && !office.IsEmpty() && !office.ContainsKey("night") && anyAuto)
            {
                if (delta <= 0.0 || !double.IsFinite(delta)) return 0.0;
                double elapsed = 0.0;
                while (delta > 1e-9 && office.GetInt("speed", 0) > 0 && !office.ContainsKey("night"))
                {
                    double at = office.GetDouble("minute", Open);
                    double next = Math.Floor(at + 1e-8) + 1.0;
                    double slice = Math.Min(delta, (next - at) * 1.5 / office.GetInt("speed", 1));
                    double used = AdvanceWork(s, slice, producing, rate, deskId);
                    elapsed += used;
                    if (used <= 1e-10 || CompanyEvents.Pending(s) || ProductsPending(s).Count > 0) break;
                    delta -= slice;
                }
                return elapsed;
            }
            return AdvanceWork(s, delta, producing, rate, deskId);
        }

        private static double AdvanceWork(Dictionary<string, object> s, double delta, bool producing, double rate, string deskId)
        {
            var office = s.GetDict("office");
            bool splitPortfolio = producing
                && s.GetInt("phase", 0) == 8
                && office.GetString("job", "") == "feature"
                && s.GetDict("subscribers").ContainsKey("product_portfolio");
            if (!splitPortfolio)
                return AdvanceSlice(s, delta, producing, rate, deskId);
            if (delta <= 0.0 || !double.IsFinite(delta)) return 0.0;

            double moved = 0.0;
            while (delta > 1e-9)
            {
                double speed = office.GetInt("speed", 0);
                if (speed <= 0.0 || ProductsPending(s).Count > 0) break;
                double available = delta * speed / 1.5;
                double at = office.GetDouble("minute", Open);
                double span = available;
                double workRate = rate * CompanyEvents.SpeedFactor(s) * CrisisDirector.ProductivityMultiplier(s, "founder");
                if (office.GetString("job", "") == "feature" && at < CloseFor(s))
                {
                    if (at < 720.0) span = Math.Min(span, 720.0 - at);
                    else if (at < 780.0) span = Math.Min(span, 780.0 - at);
                    if (deskId != "")
                    {
                        var cond = WorkstationConditions.Measure(s, deskId, at);
                        double nc = cond.GetDouble("next_change", at);
                        if (nc > at) span = Math.Min(span, nc - at);
                        double need = office.GetDouble("founder_need", 0.0);
                        double nr = cond.GetDouble("need_rate", 0.0);
                        if (need < NeedLimit - 1e-8 && nr > 0.0)
                            span = Math.Min(span, (NeedLimit - need) / nr);
                        workRate *= cond.GetDouble("net_speed", 1.0) * FounderFocus(s);
                    }
                    if (workRate > 0.0 && s.GetInt("time", 0) > 0 && (at < 720.0 || at >= 780.0) && (deskId == "" || FounderStationFree(s, deskId, at)))
                        span = Math.Min(span, (60.0 - (office.GetDouble("done", 0.0) % 60.0)) / workRate);
                }
                double slice = Math.Min(delta, Math.Max(span * 1.5 / speed, 1e-8));
                double used = AdvanceSlice(s, slice, producing, rate, deskId);
                moved += used;
                if (used <= 1e-10) break;
                delta -= slice;
            }
            return moved;
        }

        private static double AdvanceSlice(Dictionary<string, object> s, double delta, bool producing, double rate = 1.0, string deskId = "")
        {
            Sync(s);
            var d = OfficeDict(s);
            int speed = d.GetInt("speed", 0);
            if (delta <= 0.0 || !double.IsFinite(delta) || speed == 0 || CompanyEvents.Pending(s) || ProductsPending(s).Count > 0)
                return 0.0;
            int phase = s.GetInt("phase", 0);
            if (phase == 7 || d.ContainsKey("night")) return AdvanceNight(s, delta);
            if (!Phases.Contains(phase)) return 0.0;

            double before = d.GetDouble("minute", Open);
            if (phase == 8 && Math.Abs(before - Math.Round(before)) < 1e-8) CeoDayTick(s);
            bool eventDue = CompanyEvents.Due(s);
            if (eventDue && before >= EventMinute)
            {
                CompanyEvents.Trigger(s);
                return 0.0;
            }
            if (phase == 8 && s.GetDict("subscribers").ContainsKey("resilience"))
            {
                foreach (var boundary in new[] { 570.0, 900.0 })
                {
                    if (before < boundary && before + delta * speed / 1.5 > boundary + 1e-7 && (!eventDue || boundary < EventMinute))
                    {
                        double elapsed = (boundary - before) * 1.5 / speed;
                        return Advance(s, elapsed, producing, rate, deskId) + Advance(s, delta - elapsed, producing, rate, deskId);
                    }
                }
            }
            if (d.GetString("job", "") == "contract" && d.GetDict("deadline").GetInt("day", -1) == d.GetInt("day", 1)
                && before < Close && before + delta * speed / 1.5 > Close && CloseFor(s) > Close)
            {
                double split = (Close - before) * 1.5 / speed;
                return Advance(s, split, producing, rate, deskId) + Advance(s, delta - split, producing, rate, deskId);
            }

            double end = CloseFor(s);
            double targetEnd = eventDue ? Math.Min(end, EventMinute) : end;
            double now = Math.Min(targetEnd, before + delta * speed / 1.5);
            if (end - now < 1e-8) now = end;
            d["minute"] = now;

            ResilienceProcessDay(s);
            CloudDatacenter.Advance(s, now - before);
            if (!s.GetDict("modular_racks").IsEmpty())
                ModularRacksAdvance(s, now - before);
            if (phase == 8 && Math.Floor(before + 1e-8) < Math.Floor(now + 1e-8)) CeoDayTick(s);
            CompanyInventory.RecordUtilities(s, now - before);
            if (now > Close) AssessLate(s);

            double lunch = Math.Max(0.0, Math.Min(now, 780.0) - Math.Max(before, 720.0));
            rate *= CompanyEvents.SpeedFactor(s) * CrisisDirector.ProductivityMultiplier(s, "founder");
            if (producing && double.IsFinite(rate) && rate > 0.0)
            {
                int cashBefore = s.GetInt("cash", 0);
                if (deskId == "")
                {
                    Produce(s, (now - before - lunch) * rate, false, rate);
                }
                else
                {
                    AtStation(s, before, Math.Min(720.0, now), rate, deskId);
                    if (before < 780.0 && now >= 780.0) FounderRest(s);
                    AtStation(s, Math.Max(780.0, before), now, rate, deskId);
                }
                int cashAfter = s.GetInt("cash", 0);
                if (cashAfter > cashBefore) AfterReceipt(s, cashAfter - cashBefore);
            }
            else if (before < 780.0 && now >= 780.0)
            {
                FounderRest(s);
            }

            ResilienceProcessRegion(s);
            if (eventDue && now >= EventMinute) CompanyEvents.Trigger(s);
            if ((int)before != (int)now) CompanyMilestones.Advance(s);
            return now - before;
        }

        public static void SettleWages(Dictionary<string, object> s, bool chargeDay = false)
        {
            var office = OfficeDict(s);
            int day = office.GetInt("day", 1);
            bool payday = chargeDay && !CalendarLedger.IsWeekend(day);
            int due = office.GetInt("wages_due", 0) + (payday ? SimDailyWages(s) : 0);
            if (payday) CeoRecordLeaderPay(s, day);
            if (due <= 0) return;
            int reserve = office.GetString("job", "") == "product" ? 180 : 0;
            int cash = s.GetInt("cash", 0);
            int paid = Math.Min(due, Math.Max(0, cash - reserve));
            s["cash"] = cash - paid;
            s["payroll_paid"] = s.GetInt("payroll_paid", 0) + paid;
            SimRecordCash(s, "payroll", paid);
            if (paid < due) office["wages_due"] = due - paid;
            else office.Remove("wages_due");
        }

        public static bool NextDay(Dictionary<string, object> s, string choice = "", int policy = 0)
        {
            Sync(s);
            var d = OfficeDict(s);
            int phase = s.GetInt("phase", 0);
            int sDay = s.GetInt("day", 1);
            if (ScenariosPending(s) || CompanyEvents.Pending(s) || ProductsPending(s).Count > 0 || d.ContainsKey("night") || (choice != "" && (phase != 8 || sDay < 4)))
                return false;
            if (choice == "saas_continue" && policy != 0 && policy != 1 && policy != 2) return false;

            switch (phase)
            {
                case 0:
                case 1:
                case 2:
                    SettleWages(s, true);
                    break;
                case 3:
                    if (s.GetBool("product", false)) return false;
                    SettleWages(s, true);
                    s["phase"] = 0;
                    s["time"] = 8;
                    d["owner_credit"] = 0.0;
                    s["selected"] = -1;
                    s["invoice"] = 0;
                    s["headline"] = "İlk faturayı kesmek için bir müşteri işi seç.";
                    break;
                case 8:
                {
                    int oldDay = sDay;
                    switch (choice)
                    {
                        case "saas_continue":
                        {
                            if (!s.GetBool("product", false) || s.GetDict("subscribers").GetInt("closed_day", 0) >= oldDay)
                                return false;
                            if (s.GetDict("ceo_policies").GetBool("auto_maintenance", false)) CeoRunMaintenance(s);
                            int cashBefore = s.GetInt("cash", 0);
                            bool expertBefore = CeoHasExpert(s);
                            int requested = policy;
                            policy = CeoNightChoice(s, requested);
                            if (policy == 2)
                            {
                                bool wageBlock = s.GetList("roster").IsEmpty()
                                    && !CalendarLedger.IsWeekend(d.GetInt("day", 1))
                                    && s.GetInt("cash", 0) - 90 < SimDailyWages(s);
                                if (!SimHasOnCallSpecialist(s) || s.GetInt("cash", 0) < 90 || wageBlock)
                                {
                                    if (requested == 2) return false;
                                    policy = requested;
                                }
                            }
                            if (policy == 2)
                            {
                                s["cash"] = s.GetInt("cash", 0) - 90;
                                SimRecordCash(s, "cover", 90);
                            }
                            SimContinueLiveSaasDay(s, true);
                            if (s.GetInt("day", 1) != oldDay)
                                CeoRecordNight(s, d.GetInt("day", 1), Math.Max(1080, (int)Math.Round(d.GetDouble("minute", Open))), policy, cashBefore, expertBefore);
                            break;
                        }
                        case "saas_host":
                            SimFinishTeamDayForHosting(s);
                            break;
                        case "":
                            SimFinishTeamDay(s);
                            break;
                        default:
                            return false;
                    }
                    if (oldDay == s.GetInt("day", 1) && s.GetInt("phase", 0) == 8) return false;
                    if (choice == "saas_continue")
                    {
                        d["minute"] = Math.Max(Close, d.GetDouble("minute", Open));
                        d["speed"] = Math.Max(1, d.GetInt("speed", 1));
                        d["night"] = new Dictionary<string, object>
                        {
                            ["status"] = "running",
                            ["resume"] = d.GetInt("speed", 1),
                            ["policy"] = policy,
                            ["fault"] = MathHelpers.PosMod(oldDay, 3) == 1 || ManagedServices.AdditionalFault(s, oldDay),
                        };
                        return true;
                    }
                    if (s.GetInt("phase", 0) != 8) Clear(d);
                    break;
                }
                default:
                    return false;
            }

            phase = s.GetInt("phase", 0);
            if (d.GetString("job", "") == "contract" || ((phase == 0 || phase == 2) && !s.GetDict("board_log").IsEmpty()))
            {
                s["time"] = 8;
                d["owner_credit"] = 0.0;
            }
            if (phase == 0) s["board_invoice"] = "";

            int closingDay = d.GetInt("day", 1);
            BankLoans.SettleDay(s, closingDay);
            ScenariosEvaluate(s, true);
            int nextDay = closingDay + 1;
            d["day"] = nextDay;
            ProductStudioAdvanceDay(s, nextDay);
            if (!s.GetDict("annual_fairs").IsEmpty()) AnnualFairs.AdvanceDay(s);
            CalendarLedger.EnterDay(s, nextDay);
            MacroEconomy.SyncDay(s, nextDay);
            CrisisDirector.SyncDay(s, nextDay);
            InsolvencyTracker.SyncDay(s, nextDay);
            SimCloseCashDay(s);
            GrowthHistory.RecordClose(s, nextDay - 1);
            AnnualReport.RecordDayClose(s, nextDay - 1, nextDay);
            FounderRest(s);
            d["minute"] = Open;
            if (s.GetInt("phase", 0) == 8) CeoDayTick(s);
            AssessLate(s);
            return true;
        }

        public static double CloseFor(Dictionary<string, object> s)
        {
            return CalendarLedger.Approved(s, s.GetDict("office").GetInt("day", s.GetInt("day", 1)), "afterhours") ? ExtraClose : Close;
        }

        public static void AfterReceipt(Dictionary<string, object> s, int amount)
        {
            SettleWages(s);
            CalendarLedger.Collect(s, amount);
            AnnualReport.CollectDue(s, amount);
        }

        public static Dictionary<string, object> NightInfo(Dictionary<string, object> s)
        {
            var office = s.GetDict("office");
            if (!office.ContainsKey("night") && s.GetInt("phase", 0) != 7)
                return office.GetDict("night_report");

            var night = office.GetDict("night");
            string status = night.GetString("status", "running");
            int mode = night.GetInt("policy", s.GetInt("pending_mode", 0));
            bool faultRaw = night.ContainsKey("fault") ? night.GetBool("fault", false) : s.GetBool("pending_fault", false);
            bool ev = faultRaw && s.GetBool("product", false) && status != "running";
            int[] delays = { 9, 2, 1 };
            int[] restores = { 2, 2, 1 };
            int[] losts = { 3, 1, 0 };
            int backup = MathHelpers.Clampi(s.GetInt("backup", 0), 0, 2);
            int delay = (ev && mode >= 0 && mode <= 2) ? delays[mode] : 0;
            var report = new Dictionary<string, object>
            {
                ["waiting"] = status == "waiting",
                ["acknowledged"] = status == "ack",
                ["policy"] = mode,
                ["fault"] = ev,
                ["response"] = delay,
                ["recovery"] = ev ? delay + restores[backup] : 0,
                ["fee"] = mode == 2 ? 90 : 0,
                ["queue"] = delay * 2,
                ["lost"] = ev ? losts[backup] : 0,
            };
            if (ev && s.GetInt("phase", 0) == 8)
            {
                int baseRestore = report.GetInt("recovery", 0) - delay;
                int restore = ManagedServices.RestoreHours(s, baseRestore, s.GetInt("day", 1) - 1);
                if (restore < baseRestore)
                {
                    report["recovery"] = delay + restore;
                    report["licensed_restore"] = true;
                }
                if (ResilienceFailoverActive(s, s.GetInt("day", 1) - 1))
                {
                    report["queue"] = (int)Math.Ceiling(report.GetInt("queue", 0) / 2.0);
                    report["failover"] = true;
                    report["backup_at_fault"] = backup;
                }
            }
            return report;
        }

        private static bool ValidNight(Dictionary<string, object> d, Dictionary<string, object> s)
        {
            int sPhase = s.GetInt("phase", 0);
            bool sProduct = s.GetBool("product", false);
            int sBackup = s.GetInt("backup", 0);
            bool sPendingFault = s.GetBool("pending_fault", false);

            if (d.ContainsKey("night_report"))
            {
                if (d["night_report"] is not Dictionary<string, object> r) return false;
                bool hasLic = r.ContainsKey("licensed_restore");
                bool hasFo = r.ContainsKey("failover");
                if (r.Count != 9 + (hasLic ? 1 : 0) + 2 * (hasFo ? 1 : 0) || sPhase < 4) return false;
                foreach (var field in new[] { "waiting", "acknowledged", "fault" })
                    if (!r.TryGetValue(field, out var bv) || bv is not bool) return false;
                bool rFault = r.GetBool("fault", false);
                if (r.GetBool("waiting", false) || r.GetBool("acknowledged", false) != rFault) return false;
                foreach (var field in new[] { "policy", "response", "recovery", "fee", "queue", "lost" })
                    if (!Number(r.GetValueOrDefault(field), 90.0)) return false;
                int rPolicy = r.GetInt("policy", -1);
                if ((rPolicy != 0 && rPolicy != 1 && rPolicy != 2) || r.GetInt("fee", -1) != (rPolicy == 2 ? 90 : 0)) return false;
                int[] delays = { 9, 2, 1 };
                int[] restores = { 2, 2, 1 };
                int[] losts = { 3, 1, 0 };
                int delay = rFault ? delays[rPolicy] : 0;
                int historicalBackup = sBackup;
                if (hasFo)
                {
                    if (!Number(r.GetValueOrDefault("backup_at_fault"), 2.0)) return false;
                    historicalBackup = r.GetInt("backup_at_fault", 0);
                }
                int restore = restores[MathHelpers.Clampi(historicalBackup, 0, 2)];
                if (hasLic)
                {
                    if (!r.GetBool("licensed_restore", false) || !rFault || sPhase < 8 || !s.GetDict("subscribers").ContainsKey("managed"))
                        return false;
                    restore = ManagedServices.LicensedRestoreHours(restore);
                }
                int incidentQueue = 2 * delay;
                if (hasFo)
                {
                    if (!r.GetBool("failover", false) || !rFault || sPhase < 8 || s.GetDict("subscribers").GetDict("resilience").GetInt("installed_day", 0) <= 0)
                        return false;
                    incidentQueue = delay;
                }
                if (r.GetInt("response", -1) != delay
                    || r.GetInt("queue", -1) != incidentQueue
                    || r.GetInt("lost", -1) != (rFault ? losts[MathHelpers.Clampi(historicalBackup, 0, 2)] : 0)
                    || r.GetInt("recovery", -1) != (rFault ? delay + restore : 0))
                    return false;
            }
            if (!d.ContainsKey("night")) return true;
            if (d["night"] is not Dictionary<string, object> n) return false;
            bool live = sPhase == 8 && n.ContainsKey("policy") && n.ContainsKey("fault");
            if (live && (!Number(n["policy"], 2.0) || n["fault"] is not bool || !sProduct)) return false;
            string status = n.GetString("status", "");
            if ((!live && sPhase != 7) || n.Count != (live ? 4 : 2) || (status != "running" && status != "waiting" && status != "ack")) return false;
            if (!Number(n.GetValueOrDefault("resume"), 8.0) || !Speeds.Contains(n.GetInt("resume", -1)) || n.GetInt("resume", 0) == 0) return false;
            double m = d.GetDouble("minute", -1.0);
            if (m < Close || m >= Sunrise) return false;
            bool fault = n.ContainsKey("fault") ? n.GetBool("fault", false) : sPendingFault;
            if (status == "waiting") return m == IncidentMinute && d.GetInt("speed", -1) == 0 && fault && sProduct;
            if (status == "ack") return m >= IncidentMinute && fault && sProduct;
            return !fault || !sProduct || m < IncidentMinute;
        }

        public static bool StartNight(Dictionary<string, object> s, int mode, bool fault = true)
        {
            if (ScenariosPending(s) || CompanyEvents.Pending(s)) return false;
            Ensure(s);
            if (s.GetInt("phase", 0) != 3 || !s.GetBool("product", false) || (mode != 0 && mode != 1 && mode != 2)) return false;
            int before = s.GetInt("cash", 0);
            bool expert = CeoHasExpert(s);
            mode = CeoNightChoice(s, mode);
            SimDispatch(s, mode, fault);
            if (s.GetInt("phase", 0) != 7) return false;
            ScenariosEvaluate(s, true);
            var d = OfficeDict(s);
            d["minute"] = Math.Max(Close, d.GetDouble("minute", Open));
            int speed = Math.Max(1, d.GetInt("speed", 1));
            d["speed"] = speed;
            d["night"] = new Dictionary<string, object> { ["status"] = "running", ["resume"] = speed };
            CeoRecordNight(s, d.GetInt("day", 1), (int)Math.Round(d.GetDouble("minute", Close)), mode, before, expert);
            return true;
        }

        public static bool AcknowledgeNight(Dictionary<string, object> s)
        {
            var office = OfficeDict(s);
            var night = office.GetDict("night");
            if (night.GetString("status", "") != "waiting") return false;
            night["status"] = "ack";
            office["speed"] = night.GetInt("resume", 1);
            return true;
        }

        private static double AdvanceNight(Dictionary<string, object> s, double delta)
        {
            var d = OfficeDict(s);
            var night = d.GetDict("night");
            string status = night.GetString("status", "running");
            if (status == "waiting") return 0.0;
            double start = d.GetDouble("minute", Close);
            bool fault = night.ContainsKey("fault") ? night.GetBool("fault", false) : s.GetBool("pending_fault", false);
            bool product = s.GetBool("product", false);
            double stop = (status == "running" && product && fault) ? IncidentMinute : Sunrise;
            double end = Math.Min(stop, start + delta * d.GetInt("speed", 1) / 1.5);
            if (stop - end < 1e-8) end = stop;
            CompanyInventory.RecordUtilities(s, end - start);
            if (start < 1440.0 && end >= 1440.0) CalendarLedger.EnterDay(s, d.GetInt("day", 1) + 1);
            d["minute"] = end;

            if (end == IncidentMinute && stop == IncidentMinute)
            {
                if (night.GetInt("policy", s.GetInt("pending_mode", 0)) == 2)
                {
                    var workers = d.GetDict("crew").GetList("workers");
                    var people = SimEmployees(s);
                    int count = Math.Min(workers.Count, people.Count);
                    for (int i = 0; i < count; i++)
                    {
                        string role = people[i].GetString("role", "");
                        if (role != "systems" && role != "network") continue;
                        if (workers[i] is not Dictionary<string, object> w) continue;
                        if (!w.TryGetValue("needs", out var nObj) || nObj is not Dictionary<string, object> needs)
                        {
                            needs = CrewNeeds.Seed();
                            w["needs"] = needs;
                        }
                        StaffTraits.Penalty(needs, people[i].GetString("trait", ""), CalendarLedger.EnergyCost, CalendarLedger.StressCost, true);
                        break;
                    }
                }
                night["status"] = "waiting";
                night["resume"] = d.GetInt("speed", 1);
                d["speed"] = 0;
            }
            else if (end == Sunrise)
            {
                var report = NightInfo(s);
                d.Remove("night");
                if (s.GetInt("phase", 0) == 8)
                {
                    if (report.GetBool("fault", false))
                    {
                        int qAdd = report.GetInt("queue", 0);
                        int trustDrop = report.GetInt("lost", 0) + (report.GetBool("failover", false) ? 0 : report.GetInt("recovery", 0) * 2);
                        if (!s.GetDict("modular_racks").IsEmpty())
                        {
                            double mit = ModularRacksOutageMitigation(s);
                            if (mit > 0.0)
                            {
                                qAdd = Math.Max(1, (int)Math.Round(qAdd * (1.0 - mit)));
                                trustDrop = Math.Max(0, (int)Math.Round(trustDrop * (1.0 - mit)));
                            }
                        }
                        s["queue"] = s.GetInt("queue", 0) + qAdd;
                        s["trust"] = Math.Max(0, s.GetInt("trust", 0) - trustDrop);
                        if (report.GetInt("policy", 0) == 1)
                            s["time"] = Math.Max(0, s.GetInt("time", 0) - 2);
                    }
                    ManagedServices.CloseNight(s, s.GetInt("day", 1) - 1, report.GetBool("fault", false), report.GetInt("policy", 0) == 0 && report.GetBool("fault", false), report.GetInt("queue", 0));
                    if (!s.GetDict("prepaid_contracts").IsEmpty()) PrepaidCollectDue(s);
                    ProductsCloseNight(s, s.GetInt("day", 1) - 1, report.GetBool("fault", false));
                    CompanyMilestones.Advance(s, true);
                    SimRefreshLiveSaasLeads(s);
                    ProductsOpenDay(s);
                    ManagedServices.StartDay(s);
                }
                else
                {
                    SettleWages(s, true);
                    SimResolveNight(s);
                }
                d["night_report"] = report;
                int closingDay = d.GetInt("day", 1);
                BankLoans.SettleDay(s, closingDay);
                int nextDay = closingDay + 1;
                d["day"] = nextDay;
                ProductStudioAdvanceDay(s, nextDay);
                CalendarLedger.EnterDay(s, nextDay);
                MacroEconomy.SyncDay(s, nextDay);
                CrisisDirector.SyncDay(s, nextDay);
                InsolvencyTracker.SyncDay(s, nextDay);
                SimCloseCashDay(s);
                GrowthHistory.RecordClose(s, nextDay - 1);
                AnnualReport.RecordDayClose(s, nextDay - 1, nextDay);
                d["minute"] = Open;
                if (s.GetInt("phase", 0) == 8) CeoDayTick(s);
                FounderRest(s);
            }
            return end - start;
        }

        public static Dictionary<string, object> OvertimeQuote(Dictionary<string, object> s)
        {
            var d = s.GetDict("office");
            int day = d.GetInt("day", s.GetInt("day", 1));
            bool weekend = CalendarLedger.IsWeekend(day);
            string kind = weekend ? "weekend" : "afterhours";
            var q = CalendarLedger.QuoteOvertime(s, day, kind);
            q["kind"] = kind;
            double minute = d.GetDouble("minute", Open);
            int phase = s.GetInt("phase", 0);
            q["available"] = q.GetBool("available", false) && Phases.Contains(phase) && (weekend ? minute < Close : MathHelpers.IsEqualApprox(minute, Close));
            return q;
        }

        public static bool AuthorizeOvertime(Dictionary<string, object> s)
        {
            var q = OvertimeQuote(s);
            if (!q.GetBool("available", false) || !CalendarLedger.ApproveOvertime(s, q.GetInt("day", 1), q.GetString("kind", "weekend")))
                return false;
            var people = SimEmployees(s);
            var office = s.GetDict("office");
            var crew = office.GetDict("crew");
            if (crew.GetInt("day", -1) == office.GetInt("day", 1))
            {
                var workers = crew.GetList("workers");
                for (int i = 0; i < workers.Count; i++)
                {
                    if (i < people.Count && people[i] != null && people[i].Count > 0 && workers[i] is Dictionary<string, object> w)
                        ApplyOvertimeCost(s, w, people[i]);
                }
            }
            return true;
        }

        public static bool OnOvertime(Dictionary<string, object> s, string id, string kind)
        {
            var office = s.GetDict("office");
            if (!CalendarLedger.Approved(s, office.GetInt("day", 1), kind)) return false;
            var members = office.GetDict("calendar").GetDict("last_ot").GetDict(kind).GetList("members");
            foreach (var m in members)
                if (m?.ToString() == id) return true;
            return false;
        }

        public static void ApplyOvertimeCost(Dictionary<string, object> s, Dictionary<string, object> w, Dictionary<string, object> person)
        {
            string id = person.GetString("id", "");
            string kind = CalendarLedger.IsWeekend(s.GetDict("office").GetInt("day", 1)) ? "weekend" : "afterhours";
            if (w.GetString("ot", "") == kind || !OnOvertime(s, id, kind)) return;
            if (!w.TryGetValue("needs", out var nObj) || nObj is not Dictionary<string, object> needs)
            {
                needs = CrewNeeds.Seed();
                w["needs"] = needs;
            }
            StaffTraits.Penalty(needs, person.GetString("trait", ""), CalendarLedger.EnergyCost, CalendarLedger.StressCost, false);
            w["ot"] = kind;
            if (w.GetString("mode", "") == "away" && w.GetString("goal", "") == "exit")
            {
                w["goal"] = "entry";
                w.Remove("nav");
            }
        }
    }
}
