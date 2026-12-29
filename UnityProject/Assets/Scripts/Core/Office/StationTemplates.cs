using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Office
{
    public class StationTemplates
    {
        public static readonly List<string> Parts = new List<string> { "monitor", "headset", "lamp" };
        public static List<string> PARTS => Parts;
        public static readonly int MaxTemplates = 40;
        public static readonly int MaxBatch = 64;
        public static readonly int TestBudget = 100000;

        public static bool IsOp(string op)
        {
            return op == "template_save" || op == "template_delete" || op == "template_batch" || op == "place_blueprint";
        }

        private static bool IntField(Dictionary<string, object> dict, string key, int maxVal)
            => dict != null && dict.TryGetValue(key, out var v) && StudioLayout.Integer(v, maxVal);

        public static Dictionary<string, object> Capture(Dictionary<string, object> d, string id, bool legacy = false)
        {
            var desk = d.GetDict("items").GetDict(id);
            if (desk.GetString("kind") != "desk") return new Dictionary<string, object>();
            var pc = StudioLayout.Computer(d, id);
            if (pc.Count == 0) return new Dictionary<string, object>();
            var mounts = StudioLayout.Parts(d, id);
            if (!legacy) mounts.Remove("chair");
            var mountsObj = new Dictionary<string, object>();
            foreach (var kv in mounts) mountsObj[kv.Key] = kv.Value;
            return new Dictionary<string, object>
            {
                { "tier", desk.GetInt("tier", 0) },
                { "pc_tier", pc.GetInt("tier", 0) },
                { "parts", mountsObj }
            };
        }

        private static bool _ValidName(object n)
        {
            if (n is not string str || string.IsNullOrEmpty(str) || str.Length > 32 || str != str.Trim())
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
            if (raw.Count != 3 || !raw.TryGetValue("parts", out var partsObj) || partsObj is not Dictionary<string, object> parts)
                return new Dictionary<string, object>();
            if (!IntField(raw, "tier", 2) || !IntField(raw, "pc_tier", 2))
                return new Dictionary<string, object>();
            var assets = StudioLayout.C.GetDict("assets");
            foreach (var k in parts.Keys)
            {
                if ((k != "chair" && !Parts.Contains(k)) || !IntField(parts, k, assets.GetDict(k).GetList("upgrades").Count))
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
            if (p is not List<object> list || list.Count != 2)
                return false;
            foreach (var v in list)
            {
                if (!(v is double || v is int || v is long || v is float)) return false;
                var dv = Convert.ToDouble(v);
                if (!double.IsFinite(dv) || Math.Abs(dv) > 64.0 || Math.Floor(dv) != dv)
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
            var s = _Spec(d, a);
            if (s.Count == 0)
            {
                m["reason"] = "template_missing";
                return m;
            }
            m["spec"] = s;
            if (!_Point(a.GetOrDefault("from")) || !_Point(a.GetOrDefault("to")) || !IntField(a, "rot", 3))
            {
                m["reason"] = "bounds";
                return m;
            }
            var rot = a.GetInt("rot");
            var fromL = a.GetList("from");
            var toL = a.GetList("to");
            var start = new Int2(Convert.ToInt32(fromL[0]), Convert.ToInt32(fromL[1]));
            var end = new Int2(Convert.ToInt32(toL[0]), Convert.ToInt32(toL[1]));
            var lo = new Int2(Math.Min(start.X, end.X), Math.Min(start.Y, end.Y));
            var hi = new Int2(Math.Max(start.X, end.X), Math.Max(start.Y, end.Y));
            var span = StudioLayout.Footprint(_Unit(s, new List<object> { 0, 0 }, rot)).Size;
            var nx = 1 + Math.Max(0, hi.X - lo.X + 1 - span.X) / (span.X + 1);
            var ny = 1 + Math.Max(0, hi.Y - lo.Y + 1 - span.Y) / (span.Y + 1);
            var count = nx * ny;
            var total = StudioLayout.Amount(d, _Unit(s, new List<object> { 0, 0 }, rot)) * count;
            m["count"] = count;
            m["total"] = total;
            m["balance"] = cash - total;
            if (count > MaxBatch)
            {
                m["reason"] = "batch_limit";
                return m;
            }
            var candidates = (List<object>)m["candidates"];
            for (int y = 0; y < ny; y++)
            {
                for (int x = 0; x < nx; x++)
                {
                    candidates.Add(new Dictionary<string, object>
                    {
                        { "pos", new List<object> { lo.X + x * (span.X + 1), lo.Y + y * (span.Y + 1) } },
                        { "rot", rot },
                        { "reason", "" }
                    });
                }
            }
            return m;
        }

        private static bool _CopyableKind(string kind)
        {
            return !string.IsNullOrEmpty(kind) && StudioLayout.C.GetDict("assets").ContainsKey(kind) && !StudioLayout.MountedKind(kind) &&
                   (kind == "desk" || kind == "rack" || kind == "ac" || StudioLayout.StationPurchase(kind));
        }

        public static Dictionary<string, object> CopyBlueprint(Dictionary<string, object> d, List<object> from, List<object> to)
        {
            if (!_Point(from) || !_Point(to))
                return new Dictionary<string, object>();
            var start = new Int2(Convert.ToInt32(from[0]), Convert.ToInt32(from[1]));
            var end = new Int2(Convert.ToInt32(to[0]), Convert.ToInt32(to[1]));
            var lo = new Int2(Math.Min(start.X, end.X), Math.Min(start.Y, end.Y));
            var hi = new Int2(Math.Max(start.X, end.X), Math.Max(start.Y, end.Y));
            var area = new Rect2i(lo, new Int2(hi.X - lo.X + 1, hi.Y - lo.Y + 1));
            var rawEntries = new List<Dictionary<string, object>>();
            var minPt = new Int2(999999, 999999);
            var maxPt = new Int2(-999999, -999999);
            var items = d.GetDict("items");
            var ids = new List<string>(items.Keys);
            ids.Sort();
            foreach (var id in ids)
            {
                var item = items.GetDict(id);
                var kind = item.GetString("kind");
                if (!_CopyableKind(kind)) continue;
                var fp = StudioLayout.Footprint(item);
                if (!area.Intersects(fp)) continue;
                Dictionary<string, object> entry;
                if (kind == "desk")
                {
                    var cap = Capture(d, id, false);
                    if (cap.Count == 0) continue;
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
                minPt = new Int2(Math.Min(minPt.X, fp.Position.X), Math.Min(minPt.Y, fp.Position.Y));
                maxPt = new Int2(Math.Max(maxPt.X, fp.End.X), Math.Max(maxPt.Y, fp.End.Y));
            }
            if (rawEntries.Count == 0) return new Dictionary<string, object>();
            var boxSize = new Int2(maxPt.X - minPt.X, maxPt.Y - minPt.Y);
            var entries = new List<object>();
            foreach (var e in rawEntries)
            {
                var posL = e.GetList("pos");
                var rel = new Int2(Convert.ToInt32(posL[0]) - minPt.X, Convert.ToInt32(posL[1]) - minPt.Y);
                var kind = e.GetString("kind");
                var output = new Dictionary<string, object>
                {
                    { "kind", kind },
                    { "offset", new List<object> { rel.X, rel.Y } },
                    { "rot", e["rot"] },
                    { "tier", e["tier"] }
                };
                if (kind == "desk")
                {
                    output["pc_tier"] = e["pc_tier"];
                    output["parts"] = new Dictionary<string, object>(e.GetDict("parts"));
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
            var rm = StudioLayout.RoomById(d, roomId);
            if (rm.Count == 0) return new Dictionary<string, object>();
            var r = StudioLayout.Rect(rm.GetList("rect"));
            if (!r.HasArea()) return new Dictionary<string, object>();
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
            if (a.GetOrDefault("blueprint") is not Dictionary<string, object> bp || bp.GetInt("schema", 0) != 1
                || !_Point(bp.GetOrDefault("size")) || !bp.TryGetValue("entries", out var entObj) || entObj is not List<object> entries)
            {
                m["reason"] = "template_missing";
                return m;
            }
            if (entries.Count == 0 || entries.Count > MaxBatch)
            {
                m["reason"] = entries.Count == 0 ? "template_missing" : "batch_limit";
                return m;
            }
            if (!_Point(a.GetOrDefault("at")) || !IntField(a, "rot", 3))
            {
                m["reason"] = "bounds";
                return m;
            }
            var sizeL = bp.GetList("size");
            var boxW = Convert.ToInt32(sizeL[0]);
            var boxH = Convert.ToInt32(sizeL[1]);
            if (boxW <= 0 || boxH <= 0 || boxW > 64 || boxH > 64)
            {
                m["reason"] = "bounds";
                return m;
            }
            var atL = a.GetList("at");
            var at = new Int2(Convert.ToInt32(atL[0]), Convert.ToInt32(atL[1]));
            var rot = a.GetInt("rot");
            var total = 0;
            var assets = StudioLayout.C.GetDict("assets");
            var candidates = (List<object>)m["candidates"];
            foreach (var rawE in entries)
            {
                if (rawE is not Dictionary<string, object> entry)
                {
                    m["reason"] = "template_missing";
                    return m;
                }
                var kind = entry.GetString("kind");
                if (!_CopyableKind(kind) || !_Point(entry.GetOrDefault("offset")) || !IntField(entry, "rot", 3))
                {
                    m["reason"] = "template_missing";
                    return m;
                }
                var erot = entry.GetInt("rot");
                var span = StudioLayout.Two(assets.GetDict(kind).GetList("span"));
                if (erot % 2 == 1) span = new Vector2Int(span.Y, span.X);
                var offL = entry.GetList("offset");
                var ox = Convert.ToInt32(offL[0]);
                var oy = Convert.ToInt32(offL[1]);
                var rpos = new Int2(ox, oy);
                switch (rot)
                {
                    case 1: rpos = new Int2(boxH - oy - span.Y, ox); break;
                    case 2: rpos = new Int2(boxW - ox - span.X, boxH - oy - span.Y); break;
                    case 3: rpos = new Int2(oy, boxW - ox - span.X); break;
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
                if (kind == "desk" || kind == "pc" || kind == "monitor" || ((kind == "rack" || kind == "ac") && tier > 0))
                    unit["tier"] = tier;
                if (kind == "rack" || kind == "ac")
                    unit["freeform"] = 1;
                if (kind == "desk")
                {
                    if (!IntField(unit, "tier", 2) || !IntField(entry, "pc_tier", 2) || !entry.TryGetValue("parts", out var pObj) || pObj is not Dictionary<string, object> parts)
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
                        if (!Parts.Contains(pk) || !IntField(mounts, pk, assets.GetDict(pk).GetList("upgrades").Count))
                        {
                            m["reason"] = "template_missing";
                            return m;
                        }
                    }
                    unit["parts"] = mounts;
                }
                var unitCost = StudioLayout.Amount(d, unit);
                total += unitCost;
                candidates.Add(new Dictionary<string, object>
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
            m["count"] = candidates.Count;
            m["total"] = total;
            m["balance"] = cash - total;
            return m;
        }

        public static Dictionary<string, object> PreviewBlueprint(Dictionary<string, object> d, Dictionary<string, object> a, int cash)
        {
            var m = _BlueprintPlan(d, a, cash);
            if (m.GetString("reason") != "") return m;
            var trial = StudioLayout.Draft(d);
            var candidates = (List<object>)m["candidates"];
            foreach (var raw in candidates)
            {
                var c = (Dictionary<string, object>)raw;
                var unit = c.GetDict("unit");
                var why = StudioLayout.Reason(trial, unit, TestBudget);
                if (why != "")
                {
                    c["reason"] = why;
                    if (m.GetString("reason") == "") m["reason"] = why;
                }
                else _PutUnlogged(trial, unit);
            }
            var route = StudioNavigation.Certified(trial);
            if (route != "")
            {
                var checkedState = StudioLayout.Draft(d);
                foreach (var raw in candidates)
                {
                    var c = (Dictionary<string, object>)raw;
                    if (c.GetString("reason") != "") continue;
                    var step = StudioLayout.Draft(checkedState);
                    if (!_PutUnlogged(step, c.GetDict("unit"))) continue;
                    var why = StudioNavigation.Certified(step);
                    if (why != "") c["reason"] = why;
                    else checkedState = step;
                }
                if (m.GetString("reason") == "") m["reason"] = route;
            }
            if ((int)m["balance"] < 0 && m.GetString("reason") == "") m["reason"] = "cash";
            return m;
        }

        public static int Amount(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            if (a.GetString("op") == "template_batch") return (int)_Plan(d, a, 0)["total"];
            if (a.GetString("op") == "place_blueprint") return (int)_BlueprintPlan(d, a, 0)["total"];
            return 0;
        }

        private static bool _PutUnlogged(Dictionary<string, object> d, Dictionary<string, object> a)
        {
            if (!StudioLayout.Apply(d, a, TestBudget, false)) return false;
            var log = d.GetList("log");
            if (log.Count > 0) log.RemoveAt(log.Count - 1);
            return true;
        }

        public static Dictionary<string, object> Preview(Dictionary<string, object> d, Dictionary<string, object> a, int cash)
        {
            if (a.GetString("op") == "place_blueprint") return PreviewBlueprint(d, a, cash);
            var m = _Plan(d, a, cash);
            if (m.GetString("reason") != "") return m;
            var trial = StudioLayout.Draft(d);
            var candidates = (List<object>)m["candidates"];
            var spec = m.GetDict("spec");
            foreach (var raw in candidates)
            {
                var c = (Dictionary<string, object>)raw;
                var unit = _Unit(spec, c.GetList("pos"), c.GetInt("rot"));
                var why = StudioLayout.Reason(trial, unit, TestBudget);
                if (why != "")
                {
                    c["reason"] = why;
                    if (m.GetString("reason") == "") m["reason"] = why;
                }
                else _PutUnlogged(trial, unit);
            }
            var route = StudioNavigation.Certified(trial);
            if (route != "")
            {
                var checkedState = StudioLayout.Draft(d);
                foreach (var raw in candidates)
                {
                    var c = (Dictionary<string, object>)raw;
                    if (c.GetString("reason") != "") continue;
                    var step = StudioLayout.Draft(checkedState);
                    if (!_PutUnlogged(step, _Unit(spec, c.GetList("pos"), c.GetInt("rot")))) continue;
                    var why = StudioNavigation.Certified(step);
                    if (why != "") c["reason"] = why;
                    else checkedState = step;
                }
                if (m.GetString("reason") == "") m["reason"] = route;
            }
            if ((int)m["balance"] < 0 && m.GetString("reason") == "") m["reason"] = "cash";
            return m;
        }

        public static string Reason(Dictionary<string, object> d, Dictionary<string, object> a, int cash)
        {
            var book = d.GetDict("templates");
            switch (a.GetString("op"))
            {
                case "template_save":
                    if (!_ValidName(a.GetOrDefault("name"))) return "template_name";
                    var nameLower = a.GetString("name").ToLower();
                    foreach (var existing in book.Keys)
                    {
                        if (existing.ToLower() == nameLower) return "template_exists";
                    }
                    if (book.Count >= MaxTemplates) return "template_limit";
                    if (a.GetOrDefault("id") is not string id || Capture(d, id, !a.GetBool("unified", false)).Count == 0)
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
                    var work = StudioLayout.Draft(d);
                    var m = _Plan(d, a, TestBudget);
                    if (m.GetString("reason") != "") return;
                    var spec = m.GetDict("spec");
                    foreach (var raw in (List<object>)m["candidates"])
                    {
                        var c = (Dictionary<string, object>)raw;
                        if (!_PutUnlogged(work, _Unit(spec, c.GetList("pos"), c.GetInt("rot")))) return;
                    }
                    d["items"] = work["items"];
                    d["next"] = work["next"];
                    break;
                case "place_blueprint":
                    var state = StudioLayout.Draft(d);
                    var plan = _BlueprintPlan(d, a, TestBudget);
                    if (plan.GetString("reason") != "") return;
                    foreach (var raw in (List<object>)plan["candidates"])
                    {
                        var c = (Dictionary<string, object>)raw;
                        if (!_PutUnlogged(state, c.GetDict("unit"))) return;
                    }
                    d["items"] = state["items"];
                    d["next"] = state["next"];
                    break;
            }
        }
    }
}
