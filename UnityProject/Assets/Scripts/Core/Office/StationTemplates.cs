using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Office
{
    public class StationTemplates
    {
        public static readonly List<string> Parts = new List<string> { "monitor", "headset", "lamp" };
        public static readonly int MaxTemplates = 40;
        public static readonly int MaxBatch = 64;
        public static readonly int TestBudget = 100000;

        public static bool IsOp(string op)
        {
            return op == "template_save" || op == "template_delete" || op == "template_batch" || op == "place_blueprint";
        }

        public static Dictionary<string, object> Capture(Dictionary<string, object> d, string id, bool legacy = false)
        {
            var l = JsonHelper.LoadFromFile<StudioLayout>("Data/studio_layout.json");
            var desk = d.GetDict("items").GetDict(id);
            if (desk.GetString("kind") != "desk") return new Dictionary<string, object>();
            var pc = l.Computer(d, id);
            if (pc.Count == 0) return new Dictionary<string, object>();
            var mounts = l.Parts(d, id);
            if (!legacy) mounts.Remove("chair");
            return new Dictionary<string, object>
            {
                { "tier", desk.GetInt("tier", 0) },
                { "pc_tier", pc.GetInt("tier", 0) },
                { "parts", mounts }
            };
        }

        private static bool _ValidName(object n)
        {
            if (!(n is string str) || string.IsNullOrEmpty(str) || str.Length > 32 || str != str.Trim())
                return false;
            for (int i = 0; i < str.Length; i++)
            {
                int u = char.ConvertToUtf32(str, i);
                if (u < 32 || u == 127 || (u >= 0x2028 && u <= 0x202E) || (u >= 0x2066 && u <= 0x2069))
                    return false;
            }
            return true;
        }

        private static Dictionary<string, object> _Spec(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            if (a.ContainsKey("spec") == a.ContainsKey("name"))
                return new Dictionary<string, object>();
            var raw = a.ContainsKey("spec") ? a.GetDict("spec") : d.GetDict("templates").GetDict(a.GetString("name"));
            if (raw.Count != 3 || !(raw["parts"] is Dictionary<string, object> parts))
                return new Dictionary<string, object>();
            var l = JsonHelper.LoadFromFile<StudioLayout>("Data/studio_layout.json");
            if (!l.Integer(raw, "tier", 2) || !l.Integer(raw, "pc_tier", 2))
                return new Dictionary<string, object>();
            foreach (var k in parts.Keys)
            {
                if ((k != "chair" && !Parts.Contains(k)) || !l.Integer(parts, k, l.C.Assets.GetDict(k).GetList("upgrades").Count))
                    return new Dictionary<string, object>();
            }
            var mounts = new Dictionary<string, object>(parts);
            if (a.GetBool("unified", false))
                mounts.Remove("chair");
            return new Dictionary<string, object>
            {
                { "tier", raw.GetInt("tier") },
                { "pc_tier", raw.GetInt("pc_tier") },
                { "parts", mounts }
            };
        }

        private static bool _Point(object p)
        {
            if (!(p is List<object> list) || list.Count != 2)
                return false;
            foreach (var v in list)
            {
                if (!(v is double || v is int) || !double.IsFinite(Convert.ToDouble(v)) || Math.Abs(Convert.ToDouble(v)) > 64.0 || Convert.ToInt32(v) != Convert.ToDouble(v))
                    return false;
            }
            return true;
        }

        private static Dictionary<string, object> _Unit(Dictionary<string, object> spec, List<object> p, int r)
        {
            return new Dictionary<string, object>
            {
                { "op", "put" },
                { "kind", "desk" },
                { "pos", new List<object> { p[0], p[1] } },
                { "rot", r },
                { "tier", spec.GetInt("tier") },
                { "pc_tier", spec.GetInt("pc_tier") },
                { "parts", spec.GetDict("parts") }
            };
        }

        private static Dictionary<string, object> _Plan(Dictionary<string, object> d, Dictionary<string, object> a, int cash)
        {
            var m = new Dictionary<string, object>
            {
                { "count", 0 },
                { "total", 0 },
                { "balance", cash },
                { "reason", "" },
                { "candidates", new List<object>() },
                { "spec", new Dictionary<string, object>() }
            };
            var l = JsonHelper.LoadFromFile<StudioLayout>("Data/studio_layout.json");
            var s = _Spec(d, a);
            if (s.Count == 0)
            {
                m["reason"] = "template_missing";
                return m;
            }
            m["spec"] = s;
            if (!_Point(a.GetOrDefault("from")) || !_Point(a.GetOrDefault("to")) || !l.Integer(a, "rot", 3))
            {
                m["reason"] = "bounds";
                return m;
            }
            var rot = a.GetInt("rot");
            var start = new Int2 { X = Convert.ToInt32(a.GetList("from")[0]), Y = Convert.ToInt32(a.GetList("from")[1]) };
            var end = new Int2 { X = Convert.ToInt32(a.GetList("to")[0]), Y = Convert.ToInt32(a.GetList("to")[1]) };
            var lo = new Int2 { X = Math.Min(start.X, end.X), Y = Math.Min(start.Y, end.Y) };
            var hi = new Int2 { X = Math.Max(start.X, end.X), Y = Math.Max(start.Y, end.Y) };
            var span = l.Footprint(_Unit(s, new List<object> { 0, 0 }, rot));
            var nx = 1 + Math.Max(0, hi.X - lo.X + 1 - span.X) / (span.X + 1);
            var ny = 1 + Math.Max(0, hi.Y - lo.Y + 1 - span.Y) / (span.Y + 1);
            m["count"] = nx * ny;
            m["total"] = l.Amount(d, _Unit(s, new List<object> { 0, 0 }, rot)) * (int)m["count"];
            m["balance"] = (int)m["balance"] - (int)m["total"];
            if ((int)m["count"] > MaxBatch)
            {
                m["reason"] = "batch_limit";
                return m;
            }
            for (int y = 0; y < ny; y++)
            {
                for (int x = 0; x < nx; x++)
                {
                    var candidate = new Dictionary<string, object>
                    {
                        { "pos", new List<object> { lo.X + x * (span.X + 1), lo.Y + y * (span.Y + 1) } },
                        { "rot", rot },
                        { "reason", "" }
                    };
                    ((List<object>)m["candidates"]).Add(candidate);
                }
            }
            return m;
        }

        private static bool _CopyableKind(StudioLayout l, string kind)
        {
            return !string.IsNullOrEmpty(kind) && l.C.Assets.ContainsKey(kind) && !l.MountedKind(kind) &&
                   (kind == "desk" || kind == "rack" || kind == "ac" || l.StationPurchase(kind));
        }

        public static Dictionary<string, object> CopyBlueprint(Dictionary<string, object> d, List<object> from, List<object> to)
        {
            if (!_Point(from) || !_Point(to))
                return new Dictionary<string, object>();
            var l = JsonHelper.LoadFromFile<StudioLayout>("Data/studio_layout.json");
            var start = new Int2 { X = Convert.ToInt32(from[0]), Y = Convert.ToInt32(from[1]) };
            var end = new Int2 { X = Convert.ToInt32(to[0]), Y = Convert.ToInt32(to[1]) };
            var lo = new Int2 { X = Math.Min(start.X, end.X), Y = Math.Min(start.Y, end.Y) };
            var hi = new Int2 { X = Math.Max(start.X, end.X), Y = Math.Max(start.Y, end.Y) };
            var area = new Rect2i(lo, new Int2 { X = hi.X - lo.X + 1, Y = hi.Y - lo.Y + 1 });
            var rawEntries = new List<object>();
            var minPt = new Int2 { X = 999999, Y = 999999 };
            var maxPt = new Int2 { X = -999999, Y = -999999 };
            var ids = d.GetDict("items").Keys;
            ids.Sort();
            foreach (var rawId in ids)
            {
                var id = rawId.ToString();
                var item = d.GetDict("items").GetDict(id);
                var kind = item.GetString("kind");
                if (!_CopyableKind(l, kind))
                    continue;
                var fp = l.Footprint(item);
                if (!area.Intersects(fp))
                    continue;
                var entry = new Dictionary<string, object>();
                if (kind == "desk")
                {
                    var cap = Capture(d, id, false);
                    if (cap.Count == 0)
                        continue;
                    entry = new Dictionary<string, object>
                    {
                        { "kind", "desk" },
                        { "pos", new List<object> { fp.Position.X, fp.Position.Y } },
                        { "span", new List<object> { fp.Size.X, fp.Size.Y } },
                        { "rot", item.GetInt("rot", 0) % 4 },
                        { "tier", cap.GetInt("tier") },
                        { "pc_tier", cap.GetInt("pc_tier") },
                        { "parts", cap.GetDict("parts") }
                    };
                }
                else
                {
                    entry = new Dictionary<string, object>
                    {
                        { "kind", kind },
                        { "pos", new List<object> { fp.Position.X, fp.Position.Y } },
                        { "span", new List<object> { fp.Size.X, fp.Size.Y } },
                        { "rot", item.GetInt("rot", 0) % 4 },
                        { "tier", item.GetInt("tier", 0) }
                    };
                }
                rawEntries.Add(entry);
                minPt = new Int2 { X = Math.Min(minPt.X, fp.Position.X), Y = Math.Min(minPt.Y, fp.Position.Y) };
                maxPt = new Int2 { X = Math.Max(maxPt.X, fp.End.X), Y = Math.Max(maxPt.Y, fp.End.Y) };
            }
            if (rawEntries.Count == 0)
                return new Dictionary<string, object>();
            var boxSize = new Int2 { X = maxPt.X - minPt.X, Y = maxPt.Y - minPt.Y };
            var entries = new List<object>();
            foreach (var e in rawEntries)
            {
                var rel = new Int2 { X = ((Dictionary<string, object>)e)["pos"].GetInt(0) - minPt.X, Y = ((Dictionary<string, object>)e)["pos"].GetInt(1) - minPt.Y };
                var output = new Dictionary<string, object>
                {
                    { "kind", ((Dictionary<string, object>)e)["kind"] },
                    { "offset", new List<object> { rel.X, rel.Y } },
                    { "rot", ((Dictionary<string, object>)e)["rot"] },
                    { "tier", ((Dictionary<string, object>)e)["tier"] }
                };
                if (((Dictionary<string, object>)e)["kind"] == "desk")
                {
                    output["pc_tier"] = ((Dictionary<string, object>)e)["pc_tier"];
                    output["parts"] = new Dictionary<string, object>((Dictionary<string, object>)((Dictionary<string, object>)e)["parts"]);
                }
                entries.Add(output);
            }
            return new Dictionary<string, object>
            {
                { "schema", 1 },
                { "size", new List<object> { boxSize.X, boxSize.Y } },
                { "entries", entries }
            };
        }

        public static Dictionary<string, object> CopyRoomBlueprint(Dictionary<string, object> d, string roomId)
        {
            var l = JsonHelper.LoadFromFile<StudioLayout>("Data/studio_layout.json");
            var rm = l.RoomById(d, roomId);
            if (rm.Count == 0)
                return new Dictionary<string, object>();
            var r = l.Rect(rm.GetList("rect"));
            if (!r.HasArea())
                return new Dictionary<string, object>();
            return CopyBlueprint(d, new List<object> { r.Position.X, r.Position.Y }, new List<object> { r.End.X - 1, r.End.Y - 1 });
        }

        private static Dictionary<string, object> _BlueprintPlan(Dictionary<string, object> d, Dictionary<string, object> a, int cash)
        {
            var m = new Dictionary<string, object>
            {
                { "count", 0 },
                { "total", 0 },
                { "balance", cash },
                { "reason", "" },
                { "candidates", new List<object>() },
                { "spec", new Dictionary<string, object>() }
            };
            var l = JsonHelper.LoadFromFile<StudioLayout>("Data/studio_layout.json");
            var bp = a.GetOrDefault("blueprint");
            if (!(bp is Dictionary<string, object>) || ((Dictionary<string, object>)bp).GetInt("schema", 0) != 1 || !_Point(((Dictionary<string, object>)bp).GetOrDefault("size")) || !(((Dictionary<string, object>)bp)["entries"] is List<object> entries))
            {
                m["reason"] = "template_missing";
                return m;
            }
            if (entries.Count == 0 || entries.Count > MaxBatch)
            {
                m["reason"] = entries.Count == 0 ? "template_missing" : "batch_limit";
                return m;
            }
            if (!_Point(a.GetOrDefault("at")) || !l.Integer(a, "rot", 3))
            {
                m["reason"] = "bounds";
                return m;
            }
            var boxW = ((Dictionary<string, object>)bp).GetInt("size", 0);
            var boxH = ((Dictionary<string, object>)bp).GetInt("size", 1);
            if (boxW <= 0 || boxH <= 0 || boxW > 64 || boxH > 64)
            {
                m["reason"] = "bounds";
                return m;
            }
            var at = new Int2 { X = a.GetList("at")[0].ToInt32(), Y = a.GetList("at")[1].ToInt32() };
            var rot = a.GetInt("rot");
            var total = 0;
            foreach (var rawE in entries)
            {
                if (!(rawE is Dictionary<string, object> entry))
                {
                    m["reason"] = "template_missing";
                    return m;
                }
                var kind = entry.GetString("kind");
                if (!_CopyableKind(l, kind) || !_Point(entry.GetOrDefault("offset")) || !l.Integer(entry, "rot", 3))
                {
                    m["reason"] = "template_missing";
                    return m;
                }
                var erot = entry.GetInt("rot");
                var span = l.Two(l.C.Assets.GetDict(kind).GetDict("span"));
                if (erot % 2 == 1)
                    span = new Int2 { X = span.Y, Y = span.X };
                var ox = entry.GetInt("offset", 0);
                var oy = entry.GetInt("offset", 1);
                var rpos = new Int2 { X = ox, Y = oy };
                switch (rot)
                {
                    case 1:
                        rpos = new Int2 { X = boxH - oy - span.Y, Y = ox };
                        break;
                    case 2:
                        rpos = new Int2 { X = boxW - ox - span.X, Y = boxH - oy - span.Y };
                        break;
                    case 3:
                        rpos = new Int2 { X = oy, Y = boxW - ox - span.X };
                        break;
                }
                var pos = new List<object> { at.X + rpos.X, at.Y + rpos.Y };
                var frot = (erot + rot) % 4;
                var tier = entry.GetInt("tier");
                var unit = new Dictionary<string, object>
                {
                    { "op", "put" },
                    { "kind", kind },
                    { "pos", pos },
                    { "rot", frot }
                };
                if (kind == "desk" || kind == "pc" || kind == "monitor" || (kind == "rack" || kind == "ac" && tier > 0))
                    unit["tier"] = tier;
                if (kind == "rack" || kind == "ac")
                    unit["freeform"] = 1;
                if (kind == "desk")
                {
                    if (!l.Integer(unit, "tier", 2) || !l.Integer(entry, "pc_tier", 2) || !(entry["parts"] is Dictionary<string, object> parts))
                    {
                        m["reason"] = "template_missing";
                        return m;
                    }
                    unit["tier"] = tier;
                    unit["pc_tier"] = entry.GetInt("pc_tier");
                    var mounts = new Dictionary<string, object>(parts);
                    mounts.Remove("chair");
                    foreach (var pk in mounts.Keys)
                    {
                        if (!Parts.Contains(pk) || !l.Integer(mounts, pk, l.C.Assets.GetDict(pk).GetList("upgrades").Count))
                        {
                            m["reason"] = "template_missing";
                            return m;
                        }
                    }
                    unit["parts"] = mounts;
                }
                var unitCost = l.Amount(d, unit);
                total += unitCost;
                ((List<object>)m["candidates"]).Add(new Dictionary<string, object>
                {
                    { "kind", kind },
                    { "pos", pos },
                    { "rot", frot },
                    { "tier", tier },
                    { "pc_tier", unit.GetOrDefault("pc_tier", 0) },
                    { "parts", unit.GetOrDefault("parts", new Dictionary<string, object>()) },
                    { "unit", unit },
                    { "cost", unitCost },
                    { "reason", "" }
                });
            }
            m["count"] = ((List<object>)m["candidates"]).Count;
            m["total"] = total;
            m["balance"] = (int)m["balance"] - total;
            return m;
        }

        public static Dictionary<string, object> PreviewBlueprint(Dictionary<string, object> d, Dictionary<string, object> a, int cash)
        {
            var m = _BlueprintPlan(d, a, cash);
            if (m.GetString("reason") != "")
                return m;
            var l = JsonHelper.LoadFromFile<StudioLayout>("Data/studio_layout.json");
            var n = JsonHelper.LoadFromFile<StudioNavigation>("Data/studio_navigation.json");
            var trial = l.Draft(d);
            foreach (var c in (List<object>)m["candidates"])
            {
                var unit = ((Dictionary<string, object>)c)["unit"];
                var why = l.Reason(trial, unit, TestBudget);
                if (why != "")
                {
                    ((Dictionary<string, object>)c)["reason"] = why;
                    if (m.GetString("reason") == "")
                        m["reason"] = why;
                }
                else
                {
                    _PutUnlogged(trial, unit);
                }
            }
            var route = n.Certified(trial);
            if (route != "")
            {
                var checkedState = l.Draft(d);
                foreach (var c in (List<object>)m["candidates"])
                {
                    if (((Dictionary<string, object>)c)["reason"] != "")
                        continue;
                    var step = l.Draft(checkedState);
                    if (!_PutUnlogged(step, ((Dictionary<string, object>)c)["unit"]))
                        continue;
                    var why = n.Certified(step);
                    if (why != "")
                        ((Dictionary<string, object>)c)["reason"] = why;
                    else
                        checkedState = step;
                }
                if (m.GetString("reason") == "")
                    m["reason"] = route;
            }
            if ((int)m["balance"] < 0 && m.GetString("reason") == "")
                m["reason"] = "cash";
            return m;
        }

        public static int Amount(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            if (a.GetString("op") == "template_batch")
                return (int)_Plan(d, a, 0)["total"];
            if (a.GetString("op") == "place_blueprint")
                return (int)_BlueprintPlan(d, a, 0)["total"];
            return 0;
        }

        private static bool _PutUnlogged(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            var l = JsonHelper.LoadFromFile<StudioLayout>("Data/studio_layout.json");
            if (!l.Apply(d, a, TestBudget, false))
                return false;
            ((List<object>)d["log"]).RemoveAt(((List<object>)d["log"]).Count - 1);
            return true;
        }

        public static Dictionary<string, object> Preview(Dictionary<string, object> d, Dictionary<string, object> a, int cash)
        {
            if (a.GetString("op") == "place_blueprint")
                return PreviewBlueprint(d, a, cash);
            var m = _Plan(d, a, cash);
            if (m.GetString("reason") != "")
                return m;
            var l = JsonHelper.LoadFromFile<StudioLayout>("Data/studio_layout.json");
            var n = JsonHelper.LoadFromFile<StudioNavigation>("Data/studio_navigation.json");
            var trial = l.Draft(d);
            foreach (var c in (List<object>)m["candidates"])
            {
                var unit = _Unit(m.GetDict("spec"), (List<object>)c["pos"], c.GetInt("rot"));
                var why = l.Reason(trial, unit, TestBudget);
                if (why != "")
                {
                    ((Dictionary<string, object>)c)["reason"] = why;
                    if (m.GetString("reason") == "")
                        m["reason"] = why;
                }
                else
                {
                    _PutUnlogged(trial, unit);
                }
            }
            var route = n.Certified(trial);
            if (route != "")
            {
                var checkedState = l.Draft(d);
                foreach (var c in (List<object>)m["candidates"])
                {
                    if (((Dictionary<string, object>)c)["reason"] != "")
                        continue;
                    var step = l.Draft(checkedState);
                    if (!_PutUnlogged(step, _Unit(m.GetDict("spec"), (List<object>)c["pos"], c.GetInt("rot"))))
                        continue;
                    var why = n.Certified(step);
                    if (why != "")
                        ((Dictionary<string, object>)c)["reason"] = why;
                    else
                        checkedState = step;
                }
                if (m.GetString("reason") == "")
                    m["reason"] = route;
            }
            if ((int)m["balance"] < 0 && m.GetString("reason") == "")
                m["reason"] = "cash";
            return m;
        }

        public static string Reason(Dictionary<string, object> d, Dictionary<string, object> a, int cash)
        {
            var book = d.GetDict("templates");
            switch (a.GetString("op"))
            {
                case "template_save":
                    if (!_ValidName(a.GetOrDefault("name")))
                        return "template_name";
                    foreach (var existing in book.Keys)
                    {
                        if (existing.ToLower() == a.GetString("name").ToLower())
                            return "template_exists";
                    }
                    if (book.Count >= MaxTemplates)
                        return "template_limit";
                    if (!(a.GetOrDefault("id") is string id) || Capture(d, id, !a.GetBool("unified", false)).Count == 0)
                        return "needs_desk";
                    return "";
                case "template_delete":
                    return _ValidName(a.GetOrDefault("name")) && book.ContainsKey(a.GetString("name")) ? "" : "template_missing";
                case "template_batch":
                    return Preview(d, a, cash).GetString("reason");
                case "place_blueprint":
                    return PreviewBlueprint(d, a, cash).GetString("reason");
                default:
                    return "unknown";
            }
        }

        public static void Mutate(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            switch (a.GetString("op"))
            {
                case "template_save":
                case "template_delete":
                    var book = new Dictionary<string, object>(d.GetDict("templates"));
                    if (a.GetString("op") == "template_save")
                        book[a.GetString("name")] = Capture(d, a.GetString("id"), !a.GetBool("unified", false));
                    else
                        book.Remove(a.GetString("name"));
                    d["templates"] = book;
                    break;
                case "template_batch":
                    var l = JsonHelper.LoadFromFile<StudioLayout>("Data/studio_layout.json");
                    var work = l.Draft(d);
                    var m = _Plan(d, a, TestBudget);
                    if (m.GetString("reason") != "")
                        return;
                    foreach (var c in (List<object>)m["candidates"])
                    {
                        var unit = _Unit(m.GetDict("spec"), (List<object>)c["pos"], c.GetInt("rot"));
                        if (!_PutUnlogged(work, unit))
                            return;
                    }
                    d["items"] = work["items"];
                    d["next"] = work["next"];
                    break;
                case "place_blueprint":
                    var layout = JsonHelper.LoadFromFile<StudioLayout>("Data/studio_layout.json");
                    var state = layout.Draft(d);
                    var plan = _BlueprintPlan(d, a, TestBudget);
                    if (plan.GetString("reason") != "")
                        return;
                    foreach (var c in (List<object>)plan["candidates"])
                    {
                        if (!_PutUnlogged(state, ((Dictionary<string, object>)c)["unit"]))
                            return;
                    }
                    d["items"] = state["items"];
                    d["next"] = state["next"];
                    break;
            }
        }
    }
}
