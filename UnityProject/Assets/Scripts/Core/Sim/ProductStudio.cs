using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    public class ProductStudio
    {
        public const string Source = "Data/product_studio_catalog.json";
        public static readonly List<string> Axes = new List<string> { "ux", "perf", "security", "efficiency" };
        public static readonly List<string> Products = new List<string> { "booking", "logpulse", "payshield", "cloudvault" };
        public static readonly List<string> Decisions = new List<string> { "ship_now", "polish" };
        public static readonly List<string> OrganicNames = new List<string> { "Zeytin Yazılım", "Lodos Klinik", "Kıyı Sağlık", "Mercan Stüdyo", "Poyraz Medikal", "Duru Diş" };

        private static readonly string[] NeededRules =
        {
            "base_fit_max", "fit_diff_scale", "feature_value_cap", "base_dev_days",
            "base_dev_cost", "base_dev_hours", "polish_cost_per_day", "polish_extra_hours", "version_decay_per_gen",
            "base_bugs", "bug_penalty_per_bug", "ship_now_extra_penalty",
            "polish_min_days", "polish_max_days", "polish_bug_threshold",
            "polish_score_bonus", "high_score_threshold", "low_score_threshold",
            "high_score_trust_bonus", "low_score_trust_penalty",
            "high_score_sat_bonus", "low_score_sat_penalty",
            "max_demand_bonus", "max_history",
        };

        // Hooks for unmigrated tech_evolution.gd and sim methods (wired at Kapı 2 #9)
        public static Func<Dictionary<string, object>, Dictionary<string, object>> TechStudioMods = _ => DefaultCloudMods();
        public static Func<string, Dictionary<string, object>> TechStudioModsForGen = _ => DefaultCloudMods();
        public static Func<Dictionary<string, object>, string, string> TechAdoptedGen = (_, _) => "gen1";
        public static Func<Dictionary<string, object>, string, string> TechAdoptedGenFromDict = (_, _) => "gen1";
        public static Func<string, string, int, int> TechStudioDecayPenalty = (_, _, _) => 0;
        public static Func<string, string, int, bool> TechReleasedBy = (_, _, _) => false;
        public static Func<string, int> TechGenIndex = _ => 0;
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static Dictionary<string, object> _cache = new Dictionary<string, object>();

        private static Dictionary<string, object> DefaultCloudMods() => new Dictionary<string, object>
        {
            ["gen"] = "gen1",
            ["score_bonus"] = 0,
            ["dev_time_mult"] = 1.0,
            ["bug_reduction"] = 0,
        };

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is int i) return i >= lo && i <= hi;
            if (v is long l) return l >= lo && l <= hi;
            if (v is double d) return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
            if (v is float f) return float.IsFinite(f) && MathF.Floor(f) == f && f >= lo && f <= hi;
            return false;
        }

        private static bool Num(object v, double lo, double hi)
        {
            double val;
            if (v is int i) val = i;
            else if (v is long l) val = l;
            else if (v is double d) val = d;
            else if (v is float f) val = f;
            else return false;
            return double.IsFinite(val) && val >= lo && val <= hi;
        }

        public static bool ValidWeights(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw || raw.Count != Axes.Count) return false;
            int total = 0;
            foreach (var axis in Axes)
            {
                if (!raw.TryGetValue(axis, out var val) || !Whole(val, 0, 100)) return false;
                total += Convert.ToInt32(val);
            }
            return total == 100;
        }

        public static bool ValidCatalog(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw || raw.GetInt("schema", -1) != 1) return false;
            var rawAxes = raw.GetList("axes");
            if (rawAxes.Count != Axes.Count) return false;
            for (int i = 0; i < Axes.Count; i++)
                if (rawAxes[i]?.ToString() != Axes[i]) return false;

            if (!raw.TryGetValue("axis_labels", out var lblObj) || lblObj is not Dictionary<string, object> labels || labels.Count != Axes.Count)
                return false;
            foreach (var axis in Axes)
            {
                if (!labels.TryGetValue(axis, out var lo) || lo is not Dictionary<string, object> lbl) return false;
                if (lbl.GetValueOrDefault("tr") is not string tr || tr.Length == 0 || lbl.GetValueOrDefault("en") is not string en || en.Length == 0)
                    return false;
            }

            if (!raw.TryGetValue("products", out var pObj) || pObj is not Dictionary<string, object> prods || prods.Count != Products.Count)
                return false;
            foreach (var pid in Products)
            {
                if (!prods.TryGetValue(pid, out var po) || po is not Dictionary<string, object> p || !ValidWeights(p.GetValueOrDefault("ideal")))
                    return false;
            }

            if (!raw.TryGetValue("features", out var fObj) || fObj is not List<object> feats || feats.Count != 6) return false;
            var seen = new HashSet<string>();
            foreach (var fo in feats)
            {
                if (fo is not Dictionary<string, object> f) return false;
                if (f.GetValueOrDefault("id") is not string fid || fid.Length == 0 || !seen.Add(fid)) return false;
                if (f.GetValueOrDefault("name_tr") is not string ntr || ntr.Length == 0 || f.GetValueOrDefault("name_en") is not string nen || nen.Length == 0)
                    return false;
                if (!Whole(f.GetValueOrDefault("value"), 1, 30) || !Whole(f.GetValueOrDefault("dev_days"), 1, 5)) return false;
                if (!Whole(f.GetValueOrDefault("dev_cost"), 1, 10000) || !Whole(f.GetValueOrDefault("dev_hours"), 1, 8)) return false;
                if (!Whole(f.GetValueOrDefault("cpu"), -3, 5) || !Whole(f.GetValueOrDefault("heat"), -2, 5)) return false;
                if (!Whole(f.GetValueOrDefault("bug_risk"), 0, 10) || !Whole(f.GetValueOrDefault("demand_bonus"), 0, 3)) return false;
            }

            if (!raw.TryGetValue("rules", out var rObj) || rObj is not Dictionary<string, object> rules) return false;
            foreach (var k in NeededRules)
                if (!Whole(rules.GetValueOrDefault(k), 0, 1000)) return false;
            if (!Num(rules.GetValueOrDefault("polish_bug_keep_ratio"), 0.0, 1.0)) return false;
            if (rules.GetInt("polish_min_days", 0) < 1 || rules.GetInt("polish_max_days", 0) < rules.GetInt("polish_min_days", 0)) return false;
            if (rules.GetInt("fit_diff_scale", 0) <= 0 || rules.GetInt("max_history", 0) < 1) return false;
            return true;
        }

        private static Dictionary<string, object> Cfg()
        {
            if (_cache.Count == 0)
            {
                var raw = JsonHelper.ParseDict(JsonHelper.ReadDataFile(Source));
                if (!ValidCatalog(raw))
                    throw new InvalidOperationException("Invalid Data/product_studio_catalog.json");
                _cache = raw;
            }
            return _cache;
        }

        public static Dictionary<string, object> Catalog() => Cfg().Duplicate(true);

        public static Dictionary<string, object> FeatureDef(string fid)
        {
            foreach (var fo in Cfg().GetList("features"))
                if (fo is Dictionary<string, object> f && f.GetString("id", "") == fid) return f;
            return new Dictionary<string, object>();
        }

        public static Dictionary<string, object> IdealWeights(string productId)
        {
            if (!Products.Contains(productId)) return new Dictionary<string, object>();
            return Cfg().GetDict("products").GetDict(productId).GetDict("ideal").Duplicate(true);
        }

        public static Dictionary<string, object> BalancedWeights() => new Dictionary<string, object>
        {
            ["ux"] = 25,
            ["perf"] = 25,
            ["security"] = 25,
            ["efficiency"] = 25,
        };

        /// <summary>Where a new plan starts: ten points, spread without knowing the customer.</summary>
        public static Dictionary<string, object> StartWeights() => new Dictionary<string, object>
        {
            ["ux"] = 30,
            ["perf"] = 30,
            ["security"] = 20,
            ["efficiency"] = 20,
        };

        public static int WeightsSum(Dictionary<string, object> w)
        {
            int total = 0;
            foreach (var axis in Axes) total += w.GetInt(axis, 0);
            return total;
        }

        public static List<string> NormalizeFeatures(List<object> rawFeatures)
        {
            var validSet = new HashSet<string>();
            foreach (var item in rawFeatures)
            {
                string fid = item?.ToString() ?? "";
                if (!FeatureDef(fid).IsEmpty()) validSet.Add(fid);
            }
            var outList = new List<string>();
            foreach (var fo in Cfg().GetList("features"))
            {
                if (fo is Dictionary<string, object> f)
                {
                    string fid = f.GetString("id", "");
                    if (validSet.Contains(fid)) outList.Add(fid);
                }
            }
            return outList;
        }

        public static bool ValidFeatures(object rawObj)
        {
            if (rawObj is not List<object> raw || raw.Count > 6) return false;
            var seen = new HashSet<string>();
            foreach (var item in raw)
            {
                if (item is not string fid || FeatureDef(fid).IsEmpty() || !seen.Add(fid)) return false;
            }
            return true;
        }

        public static int FitScore(string productId, Dictionary<string, object> weights, string market = "")
        {
            if (!Products.Contains(productId) || !ValidWeights(weights)) return 0;
            var ideal = Cfg().GetDict("products").GetDict(productId).GetDict("ideal");
            var rules = Cfg().GetDict("rules");
            int diff = 0;
            var wish = market == "" ? null : CustomerTaste.Points(productId, market);
            for (int i = 0; i < Axes.Count; i++)
                diff += Math.Abs(weights.GetInt(Axes[i], 0) - (wish == null ? ideal.GetInt(Axes[i], 0) : wish[i] * 10));
            double ratio = 1.0 - (double)diff / rules.GetInt("fit_diff_scale", 100);
            int maxFit = rules.GetInt("base_fit_max", 60);
            return MathHelpers.Clampi((int)Math.Round(maxFit * ratio), 0, maxFit);
        }

        public static Dictionary<string, object> CloudMods(Dictionary<string, object> s)
        {
            if (!s.TryGetValue("tech_evolution", out var teObj) || teObj is not Dictionary<string, object> te || te.IsEmpty())
                return DefaultCloudMods();
            return TechStudioMods(s);
        }

        private static Dictionary<string, object> CloudModsForGen(string genId)
        {
            if (string.IsNullOrEmpty(genId) || genId == "gen1") return DefaultCloudMods();
            return TechStudioModsForGen(genId);
        }

        public static Dictionary<string, object> Estimate(string productId, Dictionary<string, object> weights, List<object> features, string decision = "polish", Dictionary<string, object> cloudMods = null, string market = "", int days = -1)
        {
            if (!Products.Contains(productId) || !ValidWeights(weights) || !Decisions.Contains(decision))
                return new Dictionary<string, object>();
            cloudMods ??= new Dictionary<string, object>();
            var rules = Cfg().GetDict("rules");
            var chosen = NormalizeFeatures(features ?? new List<object>());
            int fit = FitScore(productId, weights, market);
            int rawValue = 0;
            int devDays = rules.GetInt("base_dev_days", 1);
            int baseCost = rules.GetInt("base_dev_cost", 0);
            int hours = rules.GetInt("base_dev_hours", 0);
            int bugsInitial = rules.GetInt("base_bugs", 0);
            int cpuLoad = 0;
            int heatLoad = 0;
            int rawDemand = 0;

            foreach (var fid in chosen)
            {
                var f = FeatureDef(fid);
                rawValue += f.GetInt("value", 0);
                devDays += f.GetInt("dev_days", 0);
                baseCost += f.GetInt("dev_cost", 0);
                hours += f.GetInt("dev_hours", 0);
                bugsInitial += f.GetInt("bug_risk", 0);
                cpuLoad += f.GetInt("cpu", 0);
                heatLoad += f.GetInt("heat", 0);
                rawDemand += f.GetInt("demand_bonus", 0);
            }

            int scoreBonus = cloudMods.GetInt("score_bonus", 0);
            double devTimeMult = cloudMods.GetDouble("dev_time_mult", 1.0);
            int bugReduction = cloudMods.GetInt("bug_reduction", 0);
            if (devTimeMult < 1.0)
            {
                devDays = Math.Max(1, (int)Math.Round(devDays * devTimeMult));
                hours = Math.Max(1, (int)Math.Round(hours * devTimeMult));
            }
            if (bugReduction > 0)
                bugsInitial = Math.Max(0, bugsInitial - bugReduction);

            if (market != "") rawValue = CustomerTaste.FeatureValue(productId, market, chosen);
            int featureValue = Math.Min(rawValue, rules.GetInt("feature_value_cap", 100));
            int polishDays = 0;
            int polishCost = 0;
            int polishHours = 0;
            int bugsRemaining = bugsInitial;
            int polishBonus = 0;
            int rushPenalty = 0;
            if (decision == "polish")
            {
                polishDays = bugsInitial <= rules.GetInt("polish_bug_threshold", 0)
                    ? rules.GetInt("polish_min_days", 1)
                    : rules.GetInt("polish_max_days", 2);
                polishCost = polishDays * rules.GetInt("polish_cost_per_day", 0);
                polishHours = rules.GetInt("polish_extra_hours", 0);
                bugsRemaining = (int)Math.Floor(bugsInitial * rules.GetDouble("polish_bug_keep_ratio", 0.0));
                polishBonus = rules.GetInt("polish_score_bonus", 0);
                if (days >= 1)
                {
                    polishDays = days;
                    polishCost = days * rules.GetInt("polish_cost_per_day", 0);
                    bugsRemaining = ReleasePlan.BugsLeft(bugsInitial, days);
                    polishBonus = ReleasePlan.CareBonus(polishBonus, days);
                }
            }
            else
            {
                rushPenalty = rules.GetInt("ship_now_extra_penalty", 0);
            }

            int totalCost = baseCost + polishCost;
            int totalHours = hours + polishHours;
            int bugsFixed = bugsInitial - bugsRemaining;
            int bugPenalty = bugsRemaining * (market == "" ? rules.GetInt("bug_penalty_per_bug", 0) : CustomerTaste.BugPenalty(market));
            int score = MathHelpers.Clampi(fit + featureValue + polishBonus + scoreBonus - bugPenalty - rushPenalty, 0, 100);
            bool high = score >= rules.GetInt("high_score_threshold", 85);
            bool low = score < rules.GetInt("low_score_threshold", 50);
            int demandBonus = high ? MathHelpers.Clampi(1 + rawDemand, 1, rules.GetInt("max_demand_bonus", 3)) : 0;
            int trustDelta = high ? rules.GetInt("high_score_trust_bonus", 0) : (low ? -rules.GetInt("low_score_trust_penalty", 0) : 0);
            int satDelta = high ? rules.GetInt("high_score_sat_bonus", 0) : (low ? -rules.GetInt("low_score_sat_penalty", 0) : 0);

            return new Dictionary<string, object>
            {
                ["product"] = productId,
                ["decision"] = decision,
                ["features"] = chosen.Cast<object>().ToList(),
                ["fit"] = fit,
                ["feature_value"] = featureValue,
                ["polish_bonus"] = polishBonus,
                ["score_bonus"] = scoreBonus,
                ["bug_penalty"] = bugPenalty,
                ["rush_penalty"] = rushPenalty,
                ["score"] = score,
                ["dev_days"] = devDays,
                ["polish_days"] = polishDays,
                ["total_days"] = devDays + polishDays,
                ["cost"] = totalCost,
                ["base_cost"] = baseCost,
                ["polish_cost"] = polishCost,
                ["hours"] = totalHours,
                ["bugs_initial"] = bugsInitial,
                ["bugs_fixed"] = bugsFixed,
                ["bugs_remaining"] = bugsRemaining,
                ["cpu_load"] = cpuLoad,
                ["heat_load"] = heatLoad,
                ["demand_bonus"] = demandBonus,
                ["trust_delta"] = trustDelta,
                ["sat_delta"] = satDelta,
                ["high_score"] = high,
                ["low_score"] = low,
                ["queue_added"] = bugsRemaining,
            };
        }

        public static Dictionary<string, object> Preview(string productId, Dictionary<string, object> weights, List<object> features, Dictionary<string, object> cloudMods = null, string market = "")
        {
            if (!Products.Contains(productId) || !ValidWeights(weights))
                return new Dictionary<string, object> { ["valid"] = false, ["sum"] = WeightsSum(weights) };
            return new Dictionary<string, object>
            {
                ["valid"] = true,
                ["sum"] = 100,
                ["ship_now"] = Estimate(productId, weights, features, "ship_now", cloudMods, market),
                ["polish"] = Estimate(productId, weights, features, "polish", cloudMods, market),
            };
        }

        private static int CivilDay(Dictionary<string, object> s) => Math.Max(1, s.GetDict("office").GetInt("day", s.GetInt("day", 1)));

        private static bool ProductLive(Dictionary<string, object> s, string productId)
        {
            if (!Products.Contains(productId) || !s.GetBool("product", false) || s.GetInt("phase", 0) != 8 || s.GetDict("office").ContainsKey("night"))
                return false;
            if (productId == "booking") return true;
            return s.GetDict("subscribers").GetDict("product_portfolio").GetDict("lines").ContainsKey(productId);
        }

        private static Dictionary<string, object> Ensure(Dictionary<string, object> s)
        {
            var cur = s.GetDict("product_studio");
            if (cur.IsEmpty())
            {
                const string pid = "booking";
                cur = new Dictionary<string, object>
                {
                    ["schema"] = 1,
                    ["seq"] = 0,
                    ["draft"] = new Dictionary<string, object>
                    {
                        ["product"] = pid,
                        ["weights"] = StartWeights(),
                        ["features"] = new List<object>(),
                    },
                    ["qa_pending"] = new Dictionary<string, object>(),
                    ["history"] = new List<object>(),
                    ["effects"] = new Dictionary<string, object>(),
                    ["cost_days"] = new Dictionary<string, object>(),
                };
                s["product_studio"] = cur;
            }
            return cur;
        }

        private static Dictionary<string, object> IntWeights(Dictionary<string, object> w)
        {
            var outDict = new Dictionary<string, object>();
            foreach (var axis in Axes) outDict[axis] = w.GetInt(axis, 0);
            return outDict;
        }

        private static Dictionary<string, object> Answer(bool ok, string reason = "", Dictionary<string, object> data = null)
        {
            return new Dictionary<string, object>
            {
                ["ok"] = ok,
                ["reason"] = reason,
                ["data"] = data ?? new Dictionary<string, object>(),
            };
        }

        public static bool HasPendingQa(Dictionary<string, object> s)
        {
            var ps = s.GetDict("product_studio");
            return !ps.IsEmpty() && !ps.GetDict("qa_pending").IsEmpty();
        }

        public static Dictionary<string, object> Configure(Dictionary<string, object> s, string productId, Dictionary<string, object> weights, List<object> features)
        {
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8 || s.GetDict("office").ContainsKey("night"))
                return Answer(false, "phase");
            if (!Products.Contains(productId)) return Answer(false, "product");
            if (!ValidWeights(weights)) return Answer(false, "weights_sum");
            if (!ValidFeatures(features)) return Answer(false, "features");
            if (features.Count > CustomerTaste.FeatureLimit) return Answer(false, "features_limit");
            var st = Ensure(s);
            var draft = new Dictionary<string, object>
            {
                ["product"] = productId,
                ["weights"] = IntWeights(weights),
                ["features"] = NormalizeFeatures(features).Cast<object>().ToList(),
            };
            st["draft"] = draft;
            return Answer(true, "", draft.Duplicate(true));
        }

        public static Dictionary<string, object> Launch(Dictionary<string, object> s, string decision, string productId = "", Dictionary<string, object> weights = null, List<object> features = null, int days = -1)
        {
            if (!Decisions.Contains(decision)) return Answer(false, "decision");
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8 || s.GetDict("office").ContainsKey("night"))
                return Answer(false, "phase");
            if (HasPendingQa(s)) return Answer(false, "qa_busy");
            if (decision == "polish" && days != -1 && (days < 1 || !ReleasePlan.Open(s, days))) return Answer(false, "weekend");
            if (decision != "polish") days = -1;

            string pid = productId;
            var w = weights ?? new Dictionary<string, object>();
            var feats = features ?? new List<object>();
            if (string.IsNullOrEmpty(pid))
            {
                var ps = s.GetDict("product_studio");
                if (ps.IsEmpty()) return Answer(false, "not_configured");
                var draft = ps.GetDict("draft");
                pid = draft.GetString("product", "");
                w = draft.GetDict("weights");
                feats = draft.GetList("features");
            }
            if (!Products.Contains(pid)) return Answer(false, "product");
            if (!ProductLive(s, pid)) return Answer(false, "inactive_product");
            if (!ValidWeights(w)) return Answer(false, "weights_sum");
            if (!ValidFeatures(feats)) return Answer(false, "features");
            if (feats.Count > CustomerTaste.FeatureLimit) return Answer(false, "features_limit");

            var cleanW = IntWeights(w);
            var cleanF = NormalizeFeatures(feats).Cast<object>().ToList();
            var mods = CloudMods(s);
            string cgen = mods.GetString("gen", "gen1");
            string market = CustomerTaste.Market(s, pid);
            var est = Estimate(pid, cleanW, cleanF, decision, mods, market, days);
            if (est.IsEmpty()) return Answer(false, "estimate_failed");

            int cost = est.GetInt("cost", 0);
            int hours = est.GetInt("hours", 0);
            if (s.GetInt("cash", 0) < cost)
                return Answer(false, "cash", new Dictionary<string, object> { ["cost"] = cost });
            if (s.GetInt("time", 0) < hours)
                return Answer(false, "time", new Dictionary<string, object> { ["hours"] = hours });

            var st = Ensure(s);
            st["draft"] = new Dictionary<string, object> { ["product"] = pid, ["weights"] = cleanW, ["features"] = cleanF };
            int cday = CivilDay(s);
            s["cash"] = s.GetInt("cash", 0) - cost;
            SimRecordCash(s, "studio_cost", cost);
            var costDays = st.GetDict("cost_days");
            string dk = cday.ToString();
            costDays[dk] = costDays.GetInt(dk, 0) + cost;
            s["time"] = s.GetInt("time", 0) - hours;

            if (decision == "ship_now")
            {
                var report = FinalizeRelease(s, st, pid, cleanW, cleanF, "ship_now", cday, cgen, cday, market);
                return Answer(true, "", report);
            }

            int nextSeq = st.GetInt("seq", 0) + 1;
            var qa = new Dictionary<string, object>
            {
                ["id"] = $"qa-{nextSeq}-{pid}",
                ["seq"] = nextSeq,
                ["product"] = pid,
                ["weights"] = cleanW,
                ["features"] = cleanF,
                ["days_total"] = est.GetInt("polish_days", 1),
                ["days_left"] = est.GetInt("polish_days", 1),
                ["started_day"] = cday,
                ["last_tick_day"] = cday,
                ["dev_days"] = est.GetInt("dev_days", 1),
                ["cost"] = cost,
                ["hours"] = hours,
                ["bugs_initial"] = est.GetInt("bugs_initial", 0),
                ["bugs_remaining"] = est.GetInt("bugs_remaining", 0),
                ["cpu_load"] = est.GetInt("cpu_load", 0),
                ["heat_load"] = est.GetInt("heat_load", 0),
                ["demand_bonus"] = est.GetInt("demand_bonus", 0),
                ["market"] = market,
            };
            if (cgen != "gen1") qa["cloud_gen"] = cgen;
            if (days != -1) qa["days"] = days;
            st["qa_pending"] = qa;
            return Answer(true, "", qa.Duplicate(true));
        }

        /// <summary>One hour with a customer uncovers the next clue about the coming release.</summary>
        /// <summary>After a bad launch the unhappy customers call themselves.</summary>
        public static int InterviewHours(Dictionary<string, object> s, string productId)
            => Comeback.Open(s, productId).HasValue ? 0 : CustomerTaste.InterviewHours;

        public static Dictionary<string, object> Interview(Dictionary<string, object> s, string productId)
        {
            if (!ProductLive(s, productId)) return Answer(false, "inactive_product");
            if (HasPendingQa(s)) return Answer(false, "qa_busy");
            int known = CustomerTaste.Clues(s, productId);
            if (known >= CustomerTaste.ClueCount) return Answer(false, "all_known");
            int talk = InterviewHours(s, productId);
            if (s.GetInt("time", 0) < talk) return Answer(false, "time");
            var st = Ensure(s);
            if (!st.ContainsKey("clues")) st["clues"] = new Dictionary<string, object>();
            st.GetDict("clues")[productId] = known + 1;
            s["time"] = s.GetInt("time", 0) - talk;
            return Answer(true);
        }

        public static Dictionary<string, object> AdvanceDay(Dictionary<string, object> s, int civilDay = -1)
        {
            var st = s.GetDict("product_studio");
            if (st.IsEmpty()) return new Dictionary<string, object>();
            var qa = st.GetDict("qa_pending");
            if (qa.IsEmpty()) return new Dictionary<string, object>();
            int today = civilDay >= 1 ? civilDay : CivilDay(s);
            if (qa.GetInt("last_tick_day", 0) >= today) return new Dictionary<string, object>();
            qa["last_tick_day"] = today;
            int left = Math.Max(0, qa.GetInt("days_left", 0) - 1);
            qa["days_left"] = left;
            if (!st.ContainsKey("waiting")) st["waiting"] = new Dictionary<string, object>();
            string wp = qa.GetString("product", "");
            st.GetDict("waiting")[wp] = Math.Min(ReleasePlan.MaxWaiting, ReleasePlan.Waiting(s, wp) + ReleasePlan.Interest(s).Sum(i => i.people));
            if (left > 0)
                return new Dictionary<string, object> { ["qa_pending"] = true, ["days_left"] = left };

            string pid = qa.GetString("product", "");
            var w = qa.GetDict("weights").Duplicate(true);
            var feats = new List<object>(qa.GetList("features"));
            string cgen = qa.GetString("cloud_gen", "gen1");
            int startedDay = qa.GetInt("started_day", today);
            st["qa_pending"] = new Dictionary<string, object>();
            return FinalizeRelease(s, st, pid, w, feats, "polish", today, cgen, startedDay, qa.GetString("market", ""), qa.GetInt("days", -1));
        }

        private static string OrganicLeadName(int seq, int slot)
        {
            return $"{OrganicNames[MathHelpers.PosMod(seq + slot - 1, OrganicNames.Count)]} · S{seq}";
        }

        private static Dictionary<string, object> FinalizeRelease(Dictionary<string, object> s, Dictionary<string, object> st, string pid, Dictionary<string, object> w, List<object> feats, string decision, int cday, string cloudGen = "gen1", int startedDay = -1, string market = "", int days = -1)
        {
            var est = Estimate(pid, w, feats, decision, CloudModsForGen(cloudGen), market, days);
            var comeback = Comeback.Open(s, pid);
            int sStarted = startedDay >= 1 ? startedDay : cday;
            int seq = st.GetInt("seq", 0) + 1;
            st["seq"] = seq;
            int sday = s.GetInt("day", 1);
            string rid = $"studio-{seq}-{pid}";
            int bugsRem = est.GetInt("bugs_remaining", 0);
            if (bugsRem > 0) s["queue"] = s.GetInt("queue", 0) + bugsRem;
            int tDelta = est.GetInt("trust_delta", 0);
            if (tDelta != 0) s["trust"] = MathHelpers.Clampi(s.GetInt("trust", 0) + tDelta, 0, 100);
            int satDelta = est.GetInt("sat_delta", 0);
            if (satDelta != 0) ApplySatisfaction(s, pid, satDelta);
            var recovered = Comeback.Settle(s, comeback, est.GetInt("score", 0));
            if (recovered != null) ApplySatisfaction(s, pid, Comeback.Satisfaction);
            int demandBonus = est.GetInt("demand_bonus", 0);
            int leadsAdded = 0;
            int waiting = ReleasePlan.Waiting(s, pid);
            int eager = ReleasePlan.Eager(waiting, est.GetInt("score", 0));
            int invited = Math.Max(0, Math.Min(eager, ReleasePlan.Room(s, pid) - demandBonus));
            if (demandBonus + invited > 0 && s.GetBool("product", false) && s.GetInt("phase", 0) == 8)
                leadsAdded = IssueOrganicLeads(s, pid, seq, sday, demandBonus + invited, est.GetInt("score", 0));
            int joined = Math.Max(0, leadsAdded - demandBonus);

            var report = new Dictionary<string, object>
            {
                ["id"] = rid,
                ["seq"] = seq,
                ["product"] = pid,
                ["day"] = sday,
                ["civil_day"] = cday,
                ["started_day"] = sStarted,
                ["decision"] = decision,
                ["weights"] = IntWeights(w),
                ["features"] = NormalizeFeatures(feats).Cast<object>().ToList(),
                ["score"] = est.GetInt("score", 0),
                ["cost"] = est.GetInt("cost", 0),
                ["hours"] = est.GetInt("hours", 0),
                ["breakdown"] = new Dictionary<string, object>
                {
                    ["fit"] = est.GetInt("fit", 0),
                    ["feature_value"] = est.GetInt("feature_value", 0),
                    ["polish_bonus"] = est.GetInt("polish_bonus", 0),
                    ["bug_penalty"] = est.GetInt("bug_penalty", 0),
                    ["rush_penalty"] = est.GetInt("rush_penalty", 0),
                    ["bugs_initial"] = est.GetInt("bugs_initial", 0),
                    ["bugs_fixed"] = est.GetInt("bugs_fixed", 0),
                    ["bugs_remaining"] = bugsRem,
                    ["dev_days"] = est.GetInt("dev_days", 0),
                    ["polish_days"] = est.GetInt("polish_days", 0),
                    ["cpu_load"] = est.GetInt("cpu_load", 0),
                    ["heat_load"] = est.GetInt("heat_load", 0),
                },
                ["demand_bonus"] = demandBonus,
                ["leads_added"] = leadsAdded,
                ["queue_added"] = bugsRem,
                ["trust_delta"] = tDelta,
                ["sat_delta"] = satDelta,
            };
            if (cloudGen != "gen1") report["cloud_gen"] = cloudGen;
            if (market != "") report["market"] = market;
            if (days != -1) report["days"] = days;
            if (recovered != null) report["recovered"] = recovered;
            if (waiting > 0)
            {
                report["waiting"] = waiting;
                report["wait_leads"] = joined;
                int stay = ReleasePlan.Stay(waiting, eager, joined);
                if (stay > 0) st.GetDict("waiting")[pid] = stay;
                else st.GetDict("waiting").Remove(pid);
            }
            if (st.GetDict("waiting").IsEmpty()) st.Remove("waiting");
            st.GetDict("clues").Remove(pid); // customers look ahead to the next version
            if (st.GetDict("clues").IsEmpty()) st.Remove("clues");

            var history = st.GetList("history");
            history.Add(report);
            int cap = Cfg().GetDict("rules").GetInt("max_history", 50);
            while (history.Count > cap) history.RemoveAt(0);

            st.GetDict("effects")[pid] = new Dictionary<string, object>
            {
                ["launch_id"] = rid,
                ["score"] = est.GetInt("score", 0),
                ["cpu"] = est.GetInt("cpu_load", 0),
                ["heat"] = est.GetInt("heat_load", 0),
                ["demand_bonus"] = demandBonus,
                ["sat_delta"] = satDelta,
                ["day"] = sday,
                ["cloud_gen"] = cloudGen,
            };
            return report.Duplicate(true);
        }

        private static void ApplySatisfaction(Dictionary<string, object> s, string pid, int delta)
        {
            if (pid == "booking")
            {
                foreach (var obj in s.GetDict("subscribers").GetList("active"))
                    if (obj is Dictionary<string, object> row)
                        row["satisfaction"] = MathHelpers.Clampi(row.GetInt("satisfaction", 70) + delta, 0, 100);
            }
            else
            {
                var line = s.GetDict("subscribers").GetDict("product_portfolio").GetDict("lines").GetDict(pid);
                foreach (var obj in line.GetList("customers"))
                    if (obj is Dictionary<string, object> row)
                        row["satisfaction"] = MathHelpers.Clampi(row.GetInt("satisfaction", 70) + delta, 0, 100);
            }
        }

        private static int IssueOrganicLeads(Dictionary<string, object> s, string pid, int seq, int sday, int count, int score)
        {
            var subs = s.GetDict("subscribers");
            if (sday >= 5 && !subs.GetBool("free_continue", false)) return 0;
            int added = 0;
            if (pid == "booking")
            {
                if (subs.IsEmpty() || subs.GetInt("opened_day", 0) < sday) return 0;
                int sat = MathHelpers.Clampi(70 + (score - 80) / 2, 70, 90);
                var leads = subs.GetList("leads");
                for (int i = 0; i < count; i++)
                {
                    int slot = seq * 10 + i + 1;
                    string lid = $"studio-booking-{sday}-{slot}";
                    bool exists = false;
                    foreach (var key in new[] { "active", "leads", "churn" })
                    {
                        foreach (var rObj in subs.GetList(key))
                            if (rObj is Dictionary<string, object> r && r.GetString("id", "") == lid) { exists = true; break; }
                    }
                    if (exists) continue;
                    leads.Add(new Dictionary<string, object>
                    {
                        ["id"] = lid,
                        ["name"] = OrganicLeadName(seq, i + 1),
                        ["plan"] = "starter",
                        ["daily_fee"] = 115,
                        ["support_load"] = 2,
                        ["min_version"] = "v1.0",
                        ["satisfaction"] = sat,
                        ["joined_day"] = sday,
                        ["risk_days"] = 0,
                        ["reason"] = "",
                        ["reasons"] = new List<object>(),
                        ["expanded"] = false,
                    });
                    added += 1;
                }
            }
            else
            {
                var lines = subs.GetDict("product_portfolio").GetDict("lines");
                if (!lines.ContainsKey(pid)) return 0;
                var line = lines.GetDict(pid);
                var lineLeads = line.GetList("leads");
                var lineCustomers = line.GetList("customers");
                for (int i = 0; i < count; i++)
                {
                    int slot = lineLeads.Count + 1;
                    if (slot < 2) slot = 2;
                    if (slot > 4) break;
                    var lead = ProductPortfolio.Lead(pid, sday, slot, true);
                    string leadId = lead.GetString("id", "");
                    bool exists = false;
                    foreach (var list in new[] { lineLeads, lineCustomers })
                    {
                        foreach (var rObj in list)
                            if (rObj is Dictionary<string, object> r && r.GetString("id", "") == leadId) { exists = true; break; }
                    }
                    if (exists) continue;
                    lineLeads.Add(lead);
                    added += 1;
                }
            }
            return added;
        }

        public static bool MatchesBookingLead(Dictionary<string, object> studio, Dictionary<string, object> row)
        {
            if (studio == null || studio.IsEmpty() || !studio.TryGetValue("history", out var hObj) || hObj is not List<object> history)
                return false;
            string id = row.GetString("id", "");
            if (!id.StartsWith("studio-booking-")) return false;
            var parts = id.Split('-');
            if (parts.Length != 4 || !int.TryParse(parts[2], out int lday) || !int.TryParse(parts[3], out int slot)) return false;
            if (lday.ToString() != parts[2] || slot.ToString() != parts[3] || row.GetInt("joined_day", -1) != lday) return false;
            int seq = slot / 10;
            int idx = slot % 10;
            if (seq < 1 || idx < 1) return false;
            if (row.GetString("plan", "") != "starter" || row.GetBool("expanded", true)) return false;
            foreach (var hItem in history)
            {
                if (hItem is not Dictionary<string, object> h) continue;
                if (h.GetInt("seq", -1) == seq && h.GetString("product", "") == "booking" && h.GetInt("day", -1) == lday)
                {
                    if (idx <= h.GetInt("demand_bonus", 0) + h.GetInt("wait_leads", 0) && row.GetString("name", "") == OrganicLeadName(seq, idx))
                        return true;
                }
            }
            return false;
        }

        public static int LoadBonus(Dictionary<string, object> s)
        {
            var ps = s.GetDict("product_studio");
            if (ps.IsEmpty()) return 0;
            int total = 0;
            foreach (var v in ps.GetDict("effects").Values)
                if (v is Dictionary<string, object> e) total += e.GetInt("cpu", 0);
            return total;
        }

        public static int HeatBonus(Dictionary<string, object> s)
        {
            var ps = s.GetDict("product_studio");
            if (ps.IsEmpty()) return 0;
            int total = 0;
            foreach (var v in ps.GetDict("effects").Values)
                if (v is Dictionary<string, object> e) total += e.GetInt("heat", 0);
            return total;
        }

        public static Dictionary<string, object> QualityProfile(Dictionary<string, object> s, string productId = "booking")
        {
            string currentGen = TechAdoptedGen(s, "cloud");
            var ps = s.GetDict("product_studio");
            var eff = ps.GetDict("effects").GetDict(productId);
            if (ps.IsEmpty() || eff.IsEmpty())
            {
                return new Dictionary<string, object>
                {
                    ["has_release"] = false,
                    ["base_score"] = 0,
                    ["effective_score"] = 0,
                    ["decay"] = 0,
                    ["release_gen"] = "gen1",
                    ["current_gen"] = currentGen,
                    ["revenue_mult"] = 1.0,
                    ["demand_delta"] = 0,
                    ["support_delta"] = 0,
                    ["tier"] = "none",
                };
            }
            int baseScore = eff.GetInt("score", 0);
            string releaseGen = eff.GetString("cloud_gen", "gen1");
            int perGen = Cfg().GetDict("rules").GetInt("version_decay_per_gen", 0);
            int decay = TechStudioDecayPenalty(currentGen, releaseGen, perGen);
            int effectiveScore = MathHelpers.Clampi(baseScore - decay, 0, 100);
            double revMult = 1.0;
            int demandDelta = 0;
            int supportDelta = 0;
            string tier = "average";
            if (effectiveScore >= 85) { revMult = 1.15; demandDelta = 1; tier = "high"; }
            else if (effectiveScore >= 70) { revMult = 1.06; tier = "good"; }
            else if (effectiveScore < 50) { revMult = 0.88; demandDelta = -1; supportDelta = 2; tier = "low"; }

            return new Dictionary<string, object>
            {
                ["has_release"] = true,
                ["base_score"] = baseScore,
                ["effective_score"] = effectiveScore,
                ["decay"] = decay,
                ["release_gen"] = releaseGen,
                ["current_gen"] = currentGen,
                ["revenue_mult"] = revMult,
                ["demand_delta"] = demandDelta,
                ["support_delta"] = supportDelta,
                ["tier"] = tier,
            };
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            var ps = s.GetDict("product_studio");
            bool active = !ps.IsEmpty();
            string pid = active ? ps.GetDict("draft").GetString("product", "booking") : "booking";
            var draftW = active ? ps.GetDict("draft").GetDict("weights").Duplicate(true) : StartWeights();
            var draftF = active ? new List<object>(ps.GetDict("draft").GetList("features")) : new List<object>();
            var history = new List<object>();
            if (active)
                foreach (var obj in ps.GetList("history"))
                    history.Add(obj is Dictionary<string, object> hd ? (object)hd.Duplicate(true) : obj);
            var latest = history.Count > 0 && history[history.Count - 1] is Dictionary<string, object> ld
                ? ld.Duplicate(true)
                : new Dictionary<string, object>();
            var qa = active ? ps.GetDict("qa_pending").Duplicate(true) : new Dictionary<string, object>();
            var effects = active ? ps.GetDict("effects").Duplicate(true) : new Dictionary<string, object>();
            var liveProducts = new Dictionary<string, object>();
            var quality = new Dictionary<string, object>();
            foreach (var p in Products)
            {
                liveProducts[p] = ProductLive(s, p);
                quality[p] = QualityProfile(s, p);
            }
            return new Dictionary<string, object>
            {
                ["active"] = active,
                ["draft"] = new Dictionary<string, object> { ["product"] = pid, ["weights"] = draftW, ["features"] = draftF },
                ["preview"] = Preview(pid, draftW, draftF, CloudMods(s), CustomerTaste.Market(s, pid)),
                ["qa_pending"] = qa,
                ["latest"] = latest,
                ["history"] = history,
                ["effects"] = effects,
                ["quality"] = quality,
                ["live_products"] = liveProducts,
            };
        }

        private static int Optional(Dictionary<string, object> d, params string[] keys) => keys.Count(d.ContainsKey);

        public static bool ValidSave(object rawObj, Dictionary<string, object> state = null)
        {
            state ??= new Dictionary<string, object>();
            if (rawObj is not Dictionary<string, object> raw || raw.IsEmpty() || raw.Count != 7 + Optional(raw, "clues", "waiting")) return false;
            if (raw.TryGetValue("waiting", out var wObj))
            {
                if (wObj is not Dictionary<string, object> lines || lines.IsEmpty()) return false;
                foreach (var kv in lines)
                    if (!Products.Contains(kv.Key) || !Whole(kv.Value, 1, ReleasePlan.MaxWaiting)) return false;
            }
            if (raw.TryGetValue("clues", out var cObj))
            {
                if (cObj is not Dictionary<string, object> clues || clues.IsEmpty()) return false;
                foreach (var kv in clues)
                    if (!Products.Contains(kv.Key) || !Whole(kv.Value, 1, CustomerTaste.ClueCount)) return false;
            }
            if (raw.GetInt("schema", -1) != 1 || !Whole(raw.GetValueOrDefault("seq"), 0, 1000000)) return false;
            int seq = raw.GetInt("seq");
            int todayCivil = state.GetDict("office").GetInt("day", state.GetInt("day", 1000000));
            int todayService = state.GetInt("day", 1000000);

            if (!raw.TryGetValue("draft", out var dObj) || dObj is not Dictionary<string, object> draft || draft.Count != 3) return false;
            if (!Products.Contains(draft.GetString("product", "")) || !ValidWeights(draft.GetValueOrDefault("weights")) || !ValidFeatures(draft.GetValueOrDefault("features")))
                return false;

            var expectedDays = new Dictionary<string, int>();
            if (!raw.TryGetValue("qa_pending", out var qaObj) || qaObj is not Dictionary<string, object> qa) return false;
            if (!qa.IsEmpty())
            {
                string[] qaKeys = { "id", "seq", "product", "weights", "features", "days_total", "days_left", "started_day", "last_tick_day", "dev_days", "cost", "hours", "bugs_initial", "bugs_remaining", "cpu_load", "heat_load", "demand_bonus" };
                bool hasCgen = qa.ContainsKey("cloud_gen");
                if (qa.Count != qaKeys.Length + Optional(qa, "cloud_gen", "market", "days")) return false;
                if (qa.ContainsKey("days") && !Whole(qa["days"], 1, ReleasePlan.MaxDays)) return false;
                foreach (var k in qaKeys) if (!qa.ContainsKey(k)) return false;
                string qaCgen = "gen1";
                if (hasCgen)
                {
                    if (qa["cloud_gen"] is not string cs || (cs != "gen2" && cs != "gen3")) return false;
                    qaCgen = cs;
                }
                string qaProd = qa.GetString("product", "");
                if (!Products.Contains(qaProd) || !ValidWeights(qa["weights"]) || !ValidFeatures(qa["features"])) return false;
                if (qa.ContainsKey("market") && !CustomerTaste.Valid(qaProd, qa["market"])) return false;
                if (!Whole(qa["seq"], seq + 1, 1000000)) return false;
                if (qa.GetString("id", "") != $"qa-{qa.GetInt("seq")}-{qaProd}") return false;
                if (!Whole(qa["started_day"], 1, todayCivil) || !Whole(qa["last_tick_day"], qa.GetInt("started_day"), todayCivil)) return false;
                if (qaCgen != "gen1")
                {
                    if (!TechReleasedBy("cloud", qaCgen, qa.GetInt("started_day"))) return false;
                    if (TechGenIndex(qaCgen) > TechGenIndex(TechAdoptedGenFromDict(state.GetDict("tech_evolution"), "cloud"))) return false;
                }
                var checkEst = Estimate(qaProd, (Dictionary<string, object>)qa["weights"], (List<object>)qa["features"], "polish", CloudModsForGen(qaCgen), qa.GetString("market", ""), qa.GetInt("days", -1));
                if (qa.GetInt("days_total") != checkEst.GetInt("polish_days") || !Whole(qa["days_left"], 1, qa.GetInt("days_total"))) return false;
                if (qa.GetInt("dev_days") != checkEst.GetInt("dev_days") || qa.GetInt("cost") != checkEst.GetInt("cost") || qa.GetInt("hours") != checkEst.GetInt("hours")) return false;
                if (qa.GetInt("bugs_initial") != checkEst.GetInt("bugs_initial") || qa.GetInt("bugs_remaining") != checkEst.GetInt("bugs_remaining")) return false;
                if (qa.GetInt("cpu_load") != checkEst.GetInt("cpu_load") || qa.GetInt("heat_load") != checkEst.GetInt("heat_load") || qa.GetInt("demand_bonus") != checkEst.GetInt("demand_bonus")) return false;
                string qdk = qa.GetInt("started_day").ToString();
                expectedDays[qdk] = expectedDays.GetValueOrDefault(qdk, 0) + qa.GetInt("cost");
            }

            int maxHist = Cfg().GetDict("rules").GetInt("max_history", 50);
            if (!raw.TryGetValue("history", out var histObj) || histObj is not List<object> history || history.Count > maxHist || seq < history.Count)
                return false;

            string[] hKeys = { "id", "seq", "product", "day", "civil_day", "started_day", "decision", "weights", "features", "score", "cost", "hours", "breakdown", "demand_bonus", "leads_added", "queue_added", "trust_delta", "sat_delta" };
            string[] bKeys = { "fit", "feature_value", "polish_bonus", "bug_penalty", "rush_penalty", "bugs_initial", "bugs_fixed", "bugs_remaining", "dev_days", "polish_days", "cpu_load", "heat_load" };
            var seenIds = new HashSet<string>();
            int lastSeq = 0;
            var lastByProd = new Dictionary<string, Dictionary<string, object>>();

            foreach (var itemObj in history)
            {
                if (itemObj is not Dictionary<string, object> item) return false;
                bool hasCgen = item.ContainsKey("cloud_gen");
                if (item.Count != hKeys.Length + Optional(item, "cloud_gen", "market", "days", "waiting", "wait_leads", "recovered")) return false;
                if (item.ContainsKey("days") && !Whole(item["days"], 1, ReleasePlan.MaxDays)) return false;
                foreach (var k in hKeys) if (!item.ContainsKey(k)) return false;
                string hCgen = "gen1";
                if (hasCgen)
                {
                    if (item["cloud_gen"] is not string cs || (cs != "gen2" && cs != "gen3")) return false;
                    hCgen = cs;
                }
                string hProd = item.GetString("product", "");
                string hDec = item.GetString("decision", "");
                if (!Products.Contains(hProd) || !Decisions.Contains(hDec)) return false;
                if (!ValidWeights(item["weights"]) || !ValidFeatures(item["features"])) return false;
                if (item.ContainsKey("market") && !CustomerTaste.Valid(hProd, item["market"])) return false;
                if (!Whole(item["seq"], lastSeq + 1, seq)) return false;
                lastSeq = item.GetInt("seq");
                string hid = item.GetString("id", "");
                if (hid != $"studio-{lastSeq}-{hProd}" || !seenIds.Add(hid)) return false;
                if (!Whole(item["day"], 1, todayService) || !Whole(item["civil_day"], 1, todayCivil) || !Whole(item["started_day"], 1, item.GetInt("civil_day")))
                    return false;
                if (hCgen != "gen1")
                {
                    if (!TechReleasedBy("cloud", hCgen, item.GetInt("civil_day"))) return false;
                    if (TechGenIndex(hCgen) > TechGenIndex(TechAdoptedGenFromDict(state.GetDict("tech_evolution"), "cloud"))) return false;
                }
                var exp = Estimate(hProd, (Dictionary<string, object>)item["weights"], (List<object>)item["features"], hDec, CloudModsForGen(hCgen), item.GetString("market", ""), item.GetInt("days", -1));
                if (exp.IsEmpty()) return false;
                if (item.GetInt("score") != exp.GetInt("score") || item.GetInt("cost") != exp.GetInt("cost") || item.GetInt("hours") != exp.GetInt("hours") || item.GetInt("demand_bonus") != exp.GetInt("demand_bonus"))
                    return false;
                if (item.ContainsKey("waiting") != item.ContainsKey("wait_leads")) return false;
                if (item.ContainsKey("waiting") && (!Whole(item["waiting"], 1, ReleasePlan.MaxWaiting)
                    || !Whole(item["wait_leads"], 0, ReleasePlan.Eager(item.GetInt("waiting"), exp.GetInt("score"))))) return false;
                if (!Whole(item["leads_added"], 0, exp.GetInt("demand_bonus") + item.GetInt("wait_leads", 0))) return false;
                if (item.GetInt("queue_added") != exp.GetInt("queue_added") || item.GetInt("trust_delta") != exp.GetInt("trust_delta") || item.GetInt("sat_delta") != exp.GetInt("sat_delta"))
                    return false;
                if (item["breakdown"] is not Dictionary<string, object> bd || bd.Count != bKeys.Length) return false;
                foreach (var bk in bKeys)
                    if (!bd.ContainsKey(bk) || !Whole(bd[bk], -100, 1000) || bd.GetInt(bk) != exp.GetInt(bk)) return false;

                string hdk = item.GetInt("started_day").ToString();
                expectedDays[hdk] = expectedDays.GetValueOrDefault(hdk, 0) + item.GetInt("cost");
                if (!Comeback.Valid(item, history, history.IndexOf(itemObj), seq <= maxHist, state)) return false;
                lastByProd[hProd] = item;
            }

            if (!raw.TryGetValue("cost_days", out var cdObj) || cdObj is not Dictionary<string, object> costDays) return false;
            foreach (var kv in costDays)
            {
                if (!int.TryParse(kv.Key, out int dVal) || !Whole(dVal, 1, todayCivil)) return false;
                if (!Whole(kv.Value, 1, 1000000)) return false;
            }
            if (seq <= maxHist)
            {
                if (costDays.Count != expectedDays.Count) return false;
                foreach (var kv in expectedDays)
                    if (costDays.GetInt(kv.Key, -1) != kv.Value) return false;
            }
            else
            {
                foreach (var kv in expectedDays)
                    if (costDays.GetInt(kv.Key, 0) < kv.Value) return false;
            }

            if (!raw.TryGetValue("effects", out var effObj) || effObj is not Dictionary<string, object> effects || effects.Count > Products.Count)
                return false;
            foreach (var kv in effects)
            {
                if (!Products.Contains(kv.Key) || !lastByProd.TryGetValue(kv.Key, out var src)) return false;
                if (kv.Value is not Dictionary<string, object> eff || eff.Count != 8) return false;
                if (eff.GetString("launch_id", "") != src.GetString("id", "")) return false;
                if (!Whole(eff.GetValueOrDefault("score"), 0, 100) || eff.GetInt("score", -1) != src.GetInt("score")) return false;
                var sbd = src.GetDict("breakdown");
                if (!Whole(eff.GetValueOrDefault("cpu"), -10, 50) || !Whole(eff.GetValueOrDefault("heat"), -10, 50)) return false;
                if (eff.GetInt("cpu", 999) != sbd.GetInt("cpu_load") || eff.GetInt("heat", 999) != sbd.GetInt("heat_load")) return false;
                if (!Whole(eff.GetValueOrDefault("demand_bonus"), 0, 10) || !Whole(eff.GetValueOrDefault("sat_delta"), -50, 50)) return false;
                if (eff.GetInt("demand_bonus", -1) != src.GetInt("demand_bonus") || eff.GetInt("sat_delta", 999) != src.GetInt("sat_delta")) return false;
                if (!Whole(eff.GetValueOrDefault("day"), 1, todayService) || eff.GetInt("day", -1) != src.GetInt("day")) return false;
                if (eff.GetString("cloud_gen", "") != src.GetString("cloud_gen", "gen1")) return false;
            }
            return true;
        }
    }
}
