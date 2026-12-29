using System;
using System.Collections.Generic;

namespace SaaSGame.Core.Sim
{
    public class GrowthHistory
    {
        public const int MaxPoints = 90;
        public const int MaxDay = 1000000;
        public const int MaxMoney = int.MaxValue;
        public const int MaxSubs = 100000;
        public static readonly List<string> Keys = new List<string> { "day", "cash", "income", "cost", "net", "subscribers", "trust" };
        public static readonly List<string> Ranges = new List<string> { "15d", "30d", "all" };

        private static bool Whole(object v, int lo, int hi)
        {
            if (v is int i) return i >= lo && i <= hi;
            if (v is long l) return l >= lo && l <= hi;
            if (v is double d) return double.IsFinite(d) && Math.Floor(d) == d && d >= lo && d <= hi;
            if (v is float f) return float.IsFinite(f) && MathF.Floor(f) == f && f >= lo && f <= hi;
            return false;
        }

        public static int ActiveSubscribers(Dictionary<string, object> s)
        {
            int total = 0;
            if (s.TryGetValue("subscribers", out var subsObj) && subsObj is Dictionary<string, object> subs && !subs.IsEmpty())
            {
                if (subs.TryGetValue("active", out var actObj) && actObj is List<object> booking)
                    total += booking.Count;
                if (subs.TryGetValue("managed", out var mgObj) && mgObj is Dictionary<string, object> managed
                    && managed.TryGetValue("customers", out var mcObj) && mcObj is List<object> mc)
                    total += mc.Count;
                if (subs.TryGetValue("product_portfolio", out var ppObj) && ppObj is Dictionary<string, object> portfolio
                    && portfolio.TryGetValue("lines", out var linesObj) && linesObj is Dictionary<string, object> lines)
                {
                    foreach (var lineObj in lines.Values)
                    {
                        if (lineObj is Dictionary<string, object> line
                            && line.TryGetValue("customers", out var lcObj) && lcObj is List<object> lc)
                            total += lc.Count;
                    }
                }
            }
            else if (s.GetBool("product", false))
            {
                total += Math.Max(0, s.GetInt("load", 0));
            }

            if (s.TryGetValue("vps_hosting", out var vpsObj) && vpsObj is Dictionary<string, object> vps
                && vps.TryGetValue("tenants", out var tObj) && tObj is List<object> tenants)
                total += tenants.Count;

            return MathHelpers.Clampi(total, 0, MaxSubs);
        }

        public static Dictionary<string, object> BuildPoint(Dictionary<string, object> s, int closedDay, Dictionary<string, object> entries)
        {
            var totals = FinanceSummary.DayTotals(entries);
            int income = Math.Max(0, totals.GetInt("income", 0));
            int cost = Math.Max(0, totals.GetInt("cost", 0));
            return new Dictionary<string, object>
            {
                ["day"] = closedDay,
                ["cash"] = MathHelpers.Clampi(s.GetInt("cash", 0), 0, MaxMoney),
                ["income"] = MathHelpers.Clampi(income, 0, MaxMoney),
                ["cost"] = MathHelpers.Clampi(cost, 0, MaxMoney),
                ["net"] = income - cost,
                ["subscribers"] = ActiveSubscribers(s),
                ["trust"] = MathHelpers.Clampi(s.GetInt("trust", 0), 0, 100),
            };
        }

        public static bool RecordClose(Dictionary<string, object> s, int closedDay, Dictionary<string, object> entries = null)
        {
            if (closedDay < 1 || s.GetDict("office").IsEmpty() || s.GetInt("phase", 0) > 9)
                return false;
            if (!s.TryGetValue("growth_history", out var histObj) || histObj is not List<object> hist)
            {
                hist = new List<object>();
                s["growth_history"] = hist;
            }
            if (hist.Count > 0 && hist[hist.Count - 1] is Dictionary<string, object> last && last.GetInt("day", 0) >= closedDay)
                return false;
            foreach (var itemObj in hist)
            {
                if (itemObj is Dictionary<string, object> item && item.GetInt("day", 0) == closedDay)
                    return false;
            }
            var source = (entries != null && entries.Count > 0)
                ? entries
                : s.GetDict("cash_days").GetDict("previous");
            hist.Add(BuildPoint(s, closedDay, source));
            while (hist.Count > MaxPoints)
                hist.RemoveAt(0);
            return true;
        }

        public static List<object> SliceRange(List<object> points, string rangeId = "all")
        {
            if (points == null || points.Count == 0) return new List<object>();
            int limit = points.Count;
            if (rangeId == "15d") limit = Math.Min(15, points.Count);
            else if (rangeId == "30d") limit = Math.Min(30, points.Count);
            return points.GetRange(points.Count - limit, limit);
        }

        public static Dictionary<string, object> MetricStats(List<object> points, string field)
        {
            if (points == null || points.Count == 0)
            {
                return new Dictionary<string, object>
                {
                    ["count"] = 0,
                    ["values"] = new List<int>(),
                    ["days"] = new List<int>(),
                    ["min"] = 0,
                    ["max"] = 0,
                    ["first"] = 0,
                    ["last"] = 0,
                    ["delta"] = 0,
                };
            }
            var values = new List<int>(points.Count);
            var days = new List<int>(points.Count);
            int mn = (points[0] as Dictionary<string, object>)?.GetInt(field, 0) ?? 0;
            int mx = mn;
            foreach (var ptObj in points)
            {
                var pt = ptObj as Dictionary<string, object>;
                int v = pt?.GetInt(field, 0) ?? 0;
                values.Add(v);
                days.Add(pt?.GetInt("day", 0) ?? 0);
                if (v < mn) mn = v;
                if (v > mx) mx = v;
            }
            int first = values[0];
            int last = values[values.Count - 1];
            return new Dictionary<string, object>
            {
                ["count"] = values.Count,
                ["values"] = values,
                ["days"] = days,
                ["min"] = mn,
                ["max"] = mx,
                ["first"] = first,
                ["last"] = last,
                ["delta"] = last - first,
            };
        }

        public static Dictionary<string, object> Summary(Dictionary<string, object> s, string rangeId = "all")
        {
            string normalizedRange = Ranges.Contains(rangeId) ? rangeId : "all";
            var raw = (s.TryGetValue("growth_history", out var rawObj) && rawObj is List<object> list) ? list : new List<object>();
            var pts = SliceRange(raw, normalizedRange);
            return new Dictionary<string, object>
            {
                ["range"] = normalizedRange,
                ["total_days"] = raw.Count,
                ["shown_days"] = pts.Count,
                ["points"] = pts,
                ["cash"] = MetricStats(pts, "cash"),
                ["net"] = MetricStats(pts, "net"),
                ["subscribers"] = MetricStats(pts, "subscribers"),
                ["trust"] = MetricStats(pts, "trust"),
            };
        }

        public static List<object> NormalizeArray(object rawObj)
        {
            var outList = new List<object>();
            if (rawObj is not List<object> raw) return outList;
            foreach (var ptObj in raw)
            {
                if (ptObj is not Dictionary<string, object> pt) continue;
                outList.Add(new Dictionary<string, object>
                {
                    ["day"] = pt.GetInt("day", 0),
                    ["cash"] = pt.GetInt("cash", 0),
                    ["income"] = pt.GetInt("income", 0),
                    ["cost"] = pt.GetInt("cost", 0),
                    ["net"] = pt.GetInt("net", 0),
                    ["subscribers"] = pt.GetInt("subscribers", 0),
                    ["trust"] = pt.GetInt("trust", 0),
                });
            }
            return outList;
        }

        public static bool ValidSave(object rawObj, Dictionary<string, object> state = null)
        {
            if (rawObj is not List<object> raw || raw.Count == 0 || raw.Count > MaxPoints)
                return false;
            int ceiling = MaxDay;
            if (state != null && state.TryGetValue("office", out var offObj) && offObj is Dictionary<string, object> office
                && Whole(office.GetValueOrDefault("day"), 1, MaxDay))
                ceiling = Math.Max(1, office.GetInt("day"));

            int prevDay = 0;
            foreach (var itemObj in raw)
            {
                if (itemObj is not Dictionary<string, object> item || item.Count != Keys.Count) return false;
                foreach (var k in Keys)
                    if (!item.ContainsKey(k)) return false;
                if (!Whole(item["day"], 1, ceiling)) return false;
                int d = item.GetInt("day");
                if (d <= prevDay) return false;
                prevDay = d;
                if (!Whole(item["cash"], 0, MaxMoney)) return false;
                if (!Whole(item["income"], 0, MaxMoney)) return false;
                if (!Whole(item["cost"], 0, MaxMoney)) return false;
                if (!Whole(item["net"], -MaxMoney, MaxMoney)) return false;
                if (item.GetInt("net") != item.GetInt("income") - item.GetInt("cost")) return false;
                if (!Whole(item["subscribers"], 0, MaxSubs)) return false;
                if (!Whole(item["trust"], 0, 100)) return false;
            }
            return true;
        }
    }
}
