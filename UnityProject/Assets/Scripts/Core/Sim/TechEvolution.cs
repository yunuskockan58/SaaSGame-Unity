using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SaaSGame.Core.Sim
{
    public class TechEvolution
    {
        public const string Source = "Data/tech_generations.json";
        public static readonly List<string> Tracks = new List<string> { "hardware", "cloud" };
        public static readonly List<string> Generations = new List<string> { "gen1", "gen2", "gen3" };
        public const int MaxSeq = 1000;
        public const int MaxMoney = int.MaxValue;

        public static readonly List<string> MonthTr = new List<string> { "Oca", "Şub", "Mar", "Nis", "May", "Haz", "Tem", "Ağu", "Eyl", "Eki", "Kas", "Ara" };
        public static readonly List<string> MonthEn = new List<string> { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

        // Hook for sim object method (wired at Kapı 2 #9)
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        private static Dictionary<string, object> _cache = new Dictionary<string, object>();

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

        private static Dictionary<string, object> Answer(bool ok, string reason = "", Dictionary<string, object> data = null)
        {
            return new Dictionary<string, object>
            {
                ["ok"] = ok,
                ["reason"] = reason,
                ["data"] = data ?? new Dictionary<string, object>(),
            };
        }

        public static int CivilDayForDate(int year, int month, int day)
        {
            var dt = new DateTimeOffset(year, month, day, 0, 0, 0, TimeSpan.Zero);
            return 1 + (int)Math.Round((dt.ToUnixTimeSeconds() - CalendarLedger.StartUtc) / 86400.0);
        }

        public static string FormatDate(int year, int month, int day, bool en)
        {
            string m = (en ? MonthEn : MonthTr)[MathHelpers.Clampi(month - 1, 0, 11)];
            return en ? $"{m} {day}, {year}" : $"{day} {m} {year}";
        }

        public static bool ValidCatalog(object rawObj)
        {
            if (rawObj is not Dictionary<string, object> raw || raw.GetInt("schema", -1) != 1) return false;
            var rawTracks = raw.GetList("tracks");
            var rawGens = raw.GetList("generations");
            if (rawTracks.Count != Tracks.Count || rawGens.Count != Generations.Count) return false;
            for (int i = 0; i < Tracks.Count; i++) if (rawTracks[i]?.ToString() != Tracks[i]) return false;
            for (int i = 0; i < Generations.Count; i++) if (rawGens[i]?.ToString() != Generations[i]) return false;
            if (!raw.TryGetValue("catalog", out var catObj) || catObj is not Dictionary<string, object> cat || cat.Count != Tracks.Count)
                return false;

            foreach (var track in Tracks)
            {
                if (!cat.TryGetValue(track, out var lObj) || lObj is not List<object> list || list.Count != Generations.Count)
                    return false;
                int prevRelease = 0;
                for (int i = 0; i < Generations.Count; i++)
                {
                    if (list[i] is not Dictionary<string, object> item) return false;
                    string gid = Generations[i];
                    if (item.GetString("id", "") != gid) return false;
                    string expectedReq = i == 0 ? "" : Generations[i - 1];
                    if (item.GetString("requires", "") != expectedReq) return false;
                    foreach (var tk in new[] { "name_tr", "name_en" })
                        if (item.GetValueOrDefault(tk) is not string s || s.Length == 0) return false;
                    if (!Whole(item.GetValueOrDefault("announce_year"), 2027, 2100)
                        || !Whole(item.GetValueOrDefault("announce_month"), 1, 12)
                        || !Whole(item.GetValueOrDefault("announce_day"), 1, 31)) return false;
                    if (!Whole(item.GetValueOrDefault("release_year"), 2027, 2100)
                        || !Whole(item.GetValueOrDefault("release_month"), 1, 12)
                        || !Whole(item.GetValueOrDefault("release_day"), 1, 31)) return false;

                    int ann = CivilDayForDate(item.GetInt("announce_year"), item.GetInt("announce_month"), item.GetInt("announce_day"));
                    int rel = CivilDayForDate(item.GetInt("release_year"), item.GetInt("release_month"), item.GetInt("release_day"));
                    if (ann < 1 || rel < ann || (i > 0 && rel <= prevRelease)) return false;
                    prevRelease = rel;

                    if (i == 0) { if (!Whole(item.GetValueOrDefault("cost"), 0, 0)) return false; }
                    else { if (!Whole(item.GetValueOrDefault("cost"), 1, 100000)) return false; }

                    if (track == "hardware")
                    {
                        if (!Num(item.GetValueOrDefault("heat_mult"), 0.4, 1.0) || !Num(item.GetValueOrDefault("power_mult"), 0.4, 1.0))
                            return false;
                        double hm = item.GetDouble("heat_mult");
                        double pm = item.GetDouble("power_mult");
                        if (i == 0 && (hm != 1.0 || pm != 1.0)) return false;
                        if (i > 0 && list[i - 1] is Dictionary<string, object> prev)
                            if (hm >= prev.GetDouble("heat_mult") || pm >= prev.GetDouble("power_mult")) return false;
                    }
                    else
                    {
                        if (!Whole(item.GetValueOrDefault("score_bonus"), 0, 30)
                            || !Num(item.GetValueOrDefault("dev_time_mult"), 0.4, 1.0)
                            || !Whole(item.GetValueOrDefault("bug_reduction"), 0, 5)) return false;
                        int sb = item.GetInt("score_bonus");
                        double dtm = item.GetDouble("dev_time_mult");
                        int br = item.GetInt("bug_reduction");
                        if (i == 0 && (sb != 0 || dtm != 1.0 || br != 0)) return false;
                        if (i > 0 && list[i - 1] is Dictionary<string, object> prev)
                            if (sb <= prev.GetInt("score_bonus") || dtm > prev.GetDouble("dev_time_mult") || br < prev.GetInt("bug_reduction"))
                                return false;
                    }
                }
            }
            return true;
        }

        private static Dictionary<string, object> Cfg()
        {
            if (_cache.Count == 0)
            {
                var raw = JsonHelper.ParseDict(JsonHelper.ReadDataFile(Source));
                if (!ValidCatalog(raw))
                    throw new InvalidOperationException("Invalid Data/tech_generations.json");
                _cache = raw;
            }
            return _cache;
        }

        public static Dictionary<string, object> Catalog() => Cfg().Duplicate(true);

        public static int GenIndex(string genId) => Generations.IndexOf(genId);

        public static Dictionary<string, object> GenDef(string track, string genId)
        {
            if (!Tracks.Contains(track) || !Generations.Contains(genId)) return new Dictionary<string, object>();
            foreach (var obj in Cfg().GetDict("catalog").GetList(track))
                if (obj is Dictionary<string, object> item && item.GetString("id", "") == genId) return item;
            return new Dictionary<string, object>();
        }

        public static int AnnounceDay(string track, string genId)
        {
            var d = GenDef(track, genId);
            if (d.IsEmpty()) return 999999;
            return CivilDayForDate(d.GetInt("announce_year"), d.GetInt("announce_month"), d.GetInt("announce_day"));
        }

        public static int ReleaseDay(string track, string genId)
        {
            var d = GenDef(track, genId);
            if (d.IsEmpty()) return 999999;
            return CivilDayForDate(d.GetInt("release_year"), d.GetInt("release_month"), d.GetInt("release_day"));
        }

        private static int CivilDay(Dictionary<string, object> s) => Math.Max(1, s.GetDict("office").GetInt("day", s.GetInt("day", 1)));

        private static Dictionary<string, object> Book(Dictionary<string, object> s)
        {
            return s.TryGetValue("tech_evolution", out var raw) && raw is Dictionary<string, object> d
                ? d
                : new Dictionary<string, object>();
        }

        public static string AdoptedGen(Dictionary<string, object> s, string track)
        {
            if (!Tracks.Contains(track)) return "gen1";
            var book = Book(s);
            if (book.IsEmpty()) return "gen1";
            string g = book.GetDict("tracks").GetString(track, "gen1");
            return Generations.Contains(g) ? g : "gen1";
        }

        public static string AdoptedGenFromDict(object bookObj, string track)
        {
            if (bookObj is not Dictionary<string, object> book || book.IsEmpty() || !Tracks.Contains(track))
                return "gen1";
            string g = book.GetDict("tracks").GetString(track, "gen1");
            return Generations.Contains(g) ? g : "gen1";
        }

        public static bool ReleasedBy(string track, string genId, int civilDay)
        {
            if (!Tracks.Contains(track) || !Generations.Contains(genId)) return false;
            return civilDay >= ReleaseDay(track, genId);
        }

        public static double HeatMultiplierForGen(string genId)
        {
            string g = Generations.Contains(genId) ? genId : "gen1";
            return GenDef("hardware", g).GetDouble("heat_mult", 1.0);
        }

        public static double PowerMultiplierForGen(string genId)
        {
            string g = Generations.Contains(genId) ? genId : "gen1";
            return GenDef("hardware", g).GetDouble("power_mult", 1.0);
        }

        public static string HardwareGenForRack(object bookObj, int rackRev)
        {
            if (bookObj is not Dictionary<string, object> book || book.IsEmpty()) return "gen1";
            int bestIdx = 0;
            string g = "gen1";
            foreach (var recObj in book.GetList("history"))
            {
                if (recObj is not Dictionary<string, object> rec || rec.GetString("track", "") != "hardware") continue;
                if (rec.ContainsKey("studio_rev") && rec.GetInt("studio_rev", 999999) > rackRev) continue;
                string rgen = rec.GetString("gen", "gen1");
                int ridx = GenIndex(rgen);
                if (ridx > bestIdx) { bestIdx = ridx; g = rgen; }
            }
            return g;
        }

        public static double HeatMultiplier(Dictionary<string, object> s)
        {
            var book = Book(s);
            if (book.IsEmpty()) return 1.0;
            return GenDef("hardware", AdoptedGenFromDict(book, "hardware")).GetDouble("heat_mult", 1.0);
        }

        public static double PowerMultiplier(Dictionary<string, object> s)
        {
            var book = Book(s);
            if (book.IsEmpty()) return 1.0;
            return GenDef("hardware", AdoptedGenFromDict(book, "hardware")).GetDouble("power_mult", 1.0);
        }

        public static double PowerMultiplierAtDay(object bookObj, int civilDay)
        {
            if (bookObj is not Dictionary<string, object> book || book.IsEmpty()) return 1.0;
            string g = "gen1";
            int bestIdx = 0;
            foreach (var recObj in book.GetList("history"))
            {
                if (recObj is not Dictionary<string, object> rec || rec.GetString("track", "") != "hardware") continue;
                if (rec.GetInt("civil_day", 9999999) <= civilDay)
                {
                    string rgen = rec.GetString("gen", "gen1");
                    int ridx = GenIndex(rgen);
                    if (ridx > bestIdx) { bestIdx = ridx; g = rgen; }
                }
            }
            return GenDef("hardware", g).GetDouble("power_mult", 1.0);
        }

        public static Dictionary<string, object> StudioModsForGen(string genId)
        {
            var d = GenDef("cloud", Generations.Contains(genId) ? genId : "gen1");
            return new Dictionary<string, object>
            {
                ["gen"] = d.GetString("id", "gen1"),
                ["score_bonus"] = d.GetInt("score_bonus", 0),
                ["dev_time_mult"] = d.GetDouble("dev_time_mult", 1.0),
                ["bug_reduction"] = d.GetInt("bug_reduction", 0),
            };
        }

        public static Dictionary<string, object> StudioMods(Dictionary<string, object> s)
        {
            var book = Book(s);
            if (book.IsEmpty())
                return new Dictionary<string, object> { ["gen"] = "gen1", ["score_bonus"] = 0, ["dev_time_mult"] = 1.0, ["bug_reduction"] = 0 };
            return StudioModsForGen(AdoptedGenFromDict(book, "cloud"));
        }

        public static int StudioScoreBonus(Dictionary<string, object> s) => StudioMods(s).GetInt("score_bonus", 0);
        public static double StudioDevTimeMult(Dictionary<string, object> s) => StudioMods(s).GetDouble("dev_time_mult", 1.0);
        public static int StudioBugReduction(Dictionary<string, object> s) => StudioMods(s).GetInt("bug_reduction", 0);

        public static int StudioDecayPenalty(string currentGen, string releaseGen, int perGen = 20)
        {
            int curI = GenIndex(Generations.Contains(currentGen) ? currentGen : "gen1");
            int relI = GenIndex(Generations.Contains(releaseGen) ? releaseGen : "gen1");
            return Math.Max(0, curI - relI) * Math.Max(0, perGen);
        }

        public static int StudioVersionDecay(Dictionary<string, object> s, string releaseGen, int perGen = 20)
            => StudioDecayPenalty(AdoptedGen(s, "cloud"), releaseGen, perGen);

        public static string StatusFor(Dictionary<string, object> s, string track, string genId, int civilDay = -1)
        {
            if (!Tracks.Contains(track) || !Generations.Contains(genId)) return "invalid";
            int cday = civilDay >= 1 ? civilDay : CivilDay(s);
            string cur = AdoptedGen(s, track);
            if (GenIndex(genId) <= GenIndex(cur)) return "adopted";
            if (cday >= ReleaseDay(track, genId)) return "available";
            if (cday >= AnnounceDay(track, genId)) return "announced";
            return "upcoming";
        }

        public static Dictionary<string, object> Eligible(Dictionary<string, object> s, string track, string genId)
        {
            if (!Tracks.Contains(track))
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "track", ["cost"] = 0, ["status"] = "invalid" };
            if (!Generations.Contains(genId))
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "gen", ["cost"] = 0, ["status"] = "invalid" };
            var d = GenDef(track, genId);
            int cost = d.GetInt("cost", 0);
            int cday = CivilDay(s);
            string st = StatusFor(s, track, genId, cday);
            if (st == "adopted") return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "already_adopted", ["cost"] = cost, ["status"] = st };
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8 || s.GetDict("office").ContainsKey("night"))
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "phase", ["cost"] = cost, ["status"] = st };
            if (st != "available") return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "not_released", ["cost"] = cost, ["status"] = st };
            if (d.GetString("requires", "") != AdoptedGen(s, track))
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "prereq", ["cost"] = cost, ["status"] = st };
            if (s.GetInt("cash", 0) < cost)
                return new Dictionary<string, object> { ["ok"] = false, ["reason"] = "cash", ["cost"] = cost, ["status"] = st };
            return new Dictionary<string, object> { ["ok"] = true, ["reason"] = "", ["cost"] = cost, ["status"] = st };
        }

        private static Dictionary<string, object> Ensure(Dictionary<string, object> s)
        {
            var cur = Book(s);
            if (cur.IsEmpty())
            {
                cur = new Dictionary<string, object>
                {
                    ["schema"] = 1,
                    ["tracks"] = new Dictionary<string, object> { ["hardware"] = "gen1", ["cloud"] = "gen1" },
                    ["history"] = new List<object>(),
                    ["cost_days"] = new Dictionary<string, object>(),
                    ["seq"] = 0,
                };
                s["tech_evolution"] = cur;
            }
            return cur;
        }

        public static Dictionary<string, object> Adopt(Dictionary<string, object> s, string track, string genId)
        {
            var check = Eligible(s, track, genId);
            if (!check.GetBool("ok", false)) return Answer(false, check.GetString("reason", ""));
            int cost = check.GetInt("cost", 0);
            int cday = CivilDay(s);
            var book = Ensure(s);
            int nextSeq = book.GetInt("seq", 0) + 1;
            string rid = $"tech-{nextSeq}-{track}-{genId}";
            s["cash"] = s.GetInt("cash", 0) - cost;
            SimRecordCash(s, "tech_upgrade", cost);
            book["seq"] = nextSeq;
            book.GetDict("tracks")[track] = genId;
            var rec = new Dictionary<string, object>
            {
                ["id"] = rid,
                ["seq"] = nextSeq,
                ["track"] = track,
                ["gen"] = genId,
                ["civil_day"] = cday,
                ["cost"] = cost,
                ["studio_rev"] = s.GetDict("studio").GetList("log").Count,
            };
            book.GetList("history").Add(rec);
            var costDays = book.GetDict("cost_days");
            string dk = cday.ToString();
            costDays[dk] = costDays.GetInt(dk, 0) + cost;
            return Answer(true, "", rec.Duplicate(true));
        }

        public static int TotalSpent(Dictionary<string, object> s)
        {
            int total = 0;
            foreach (var obj in Book(s).GetList("history"))
                if (obj is Dictionary<string, object> rec) total += rec.GetInt("cost", 0);
            return total;
        }

        public static Dictionary<string, object> HudAlert(Dictionary<string, object> s)
        {
            if (!s.GetBool("product", false) || s.GetInt("phase", 0) != 8 || s.GetDict("office").ContainsKey("night"))
                return new Dictionary<string, object>();
            int cday = CivilDay(s);
            var bestAnnounced = new Dictionary<string, object>();
            foreach (var track in Tracks)
            {
                string cur = AdoptedGen(s, track);
                int nextIdx = GenIndex(cur) + 1;
                if (nextIdx >= Generations.Count) continue;
                string nextGid = Generations[nextIdx];
                string st = StatusFor(s, track, nextGid, cday);
                var d = GenDef(track, nextGid);
                if (st == "available")
                {
                    return new Dictionary<string, object>
                    {
                        ["track"] = track,
                        ["gen"] = nextGid,
                        ["status"] = "available",
                        ["name_tr"] = d.GetString("name_tr", ""),
                        ["name_en"] = d.GetString("name_en", ""),
                        ["cost"] = d.GetInt("cost", 0),
                        ["days_until"] = 0,
                    };
                }
                if (st == "announced" && bestAnnounced.IsEmpty())
                {
                    bestAnnounced = new Dictionary<string, object>
                    {
                        ["track"] = track,
                        ["gen"] = nextGid,
                        ["status"] = "announced",
                        ["name_tr"] = d.GetString("name_tr", ""),
                        ["name_en"] = d.GetString("name_en", ""),
                        ["cost"] = d.GetInt("cost", 0),
                        ["days_until"] = Math.Max(0, ReleaseDay(track, nextGid) - cday),
                    };
                }
            }
            return bestAnnounced;
        }

        public static Dictionary<string, object> Snapshot(Dictionary<string, object> s)
        {
            int cday = CivilDay(s);
            var tracksOut = new Dictionary<string, object>();
            foreach (var track in Tracks)
            {
                string cur = AdoptedGen(s, track);
                int curIdx = GenIndex(cur);
                var items = new List<object>();
                foreach (var gid in Generations)
                {
                    var d = GenDef(track, gid);
                    string st = StatusFor(s, track, gid, cday);
                    var check = Eligible(s, track, gid);
                    var entry = new Dictionary<string, object>
                    {
                        ["id"] = gid,
                        ["track"] = track,
                        ["requires"] = d.GetString("requires", ""),
                        ["name_tr"] = d.GetString("name_tr", ""),
                        ["name_en"] = d.GetString("name_en", ""),
                        ["announce_year"] = d.GetInt("announce_year"),
                        ["announce_month"] = d.GetInt("announce_month"),
                        ["announce_day"] = d.GetInt("announce_day"),
                        ["release_year"] = d.GetInt("release_year"),
                        ["release_month"] = d.GetInt("release_month"),
                        ["release_day"] = d.GetInt("release_day"),
                        ["announce_civil"] = AnnounceDay(track, gid),
                        ["release_civil"] = ReleaseDay(track, gid),
                        ["cost"] = d.GetInt("cost"),
                        ["status"] = st,
                        ["is_current"] = gid == cur,
                        ["is_superseded"] = GenIndex(gid) < curIdx,
                        ["can_adopt"] = check.GetBool("ok", false),
                        ["reason"] = check.GetString("reason", ""),
                    };
                    if (track == "hardware")
                    {
                        entry["heat_mult"] = d.GetDouble("heat_mult", 1.0);
                        entry["power_mult"] = d.GetDouble("power_mult", 1.0);
                    }
                    else
                    {
                        entry["score_bonus"] = d.GetInt("score_bonus", 0);
                        entry["dev_time_mult"] = d.GetDouble("dev_time_mult", 1.0);
                        entry["bug_reduction"] = d.GetInt("bug_reduction", 0);
                    }
                    items.Add(entry);
                }
                tracksOut[track] = new Dictionary<string, object> { ["current"] = cur, ["items"] = items };
            }
            var hist = Book(s).GetList("history").Select(x => x is Dictionary<string, object> hd ? (object)hd.Duplicate(true) : x).ToList();
            return new Dictionary<string, object>
            {
                ["civil_day"] = cday,
                ["hardware_gen"] = AdoptedGen(s, "hardware"),
                ["cloud_gen"] = AdoptedGen(s, "cloud"),
                ["heat_mult"] = HeatMultiplier(s),
                ["power_mult"] = PowerMultiplier(s),
                ["cloud_mods"] = StudioMods(s),
                ["total_spent"] = TotalSpent(s),
                ["tracks"] = tracksOut,
                ["history"] = hist,
                ["alert"] = HudAlert(s),
            };
        }

        public static string ReasonText(string reason, bool en) => reason switch
        {
            "phase" => en ? "Live SaaS office only." : "Yalnızca canlı SaaS ofisinde.",
            "not_released" => en ? "Release date not reached." : "Çıkış tarihi henüz gelmedi.",
            "prereq" => en ? "Adopt Gen 2 first." : "Önce 2. kuşağı benimse.",
            "cash" => en ? "Insufficient cash." : "Kasa yetersiz.",
            "already_adopted" => en ? "Already active." : "Zaten benimsendi.",
            _ => en ? "Unavailable." : "Kullanılamıyor.",
        };

        public static bool ValidSave(object rawObj, Dictionary<string, object> state = null)
        {
            state ??= new Dictionary<string, object>();
            if (rawObj is not Dictionary<string, object> raw || raw.Count != 5) return false;
            if (raw.GetInt("schema", -1) != 1 || !Whole(raw.GetValueOrDefault("seq"), 1, MaxSeq)) return false;
            int seq = raw.GetInt("seq");
            if (!raw.TryGetValue("tracks", out var tObj) || tObj is not Dictionary<string, object> tracks || tracks.Count != Tracks.Count)
                return false;
            bool anyUpgraded = false;
            foreach (var track in Tracks)
            {
                if (!tracks.TryGetValue(track, out var gv) || gv is not string gs || !Generations.Contains(gs)) return false;
                if (gs != "gen1") anyUpgraded = true;
            }
            if (!anyUpgraded) return false;
            if (!raw.TryGetValue("history", out var hObj) || hObj is not List<object> history || history.Count != seq) return false;
            if (!raw.TryGetValue("cost_days", out var cdObj) || cdObj is not Dictionary<string, object> costDays) return false;

            int todayCivil = state.GetDict("office").GetInt("day", state.GetInt("day", 1000000));
            if (todayCivil < 1) todayCivil = 1000000;

            var cur = new Dictionary<string, string> { ["hardware"] = "gen1", ["cloud"] = "gen1" };
            var expectedDays = new Dictionary<string, int>();
            string[] expectedKeys = { "id", "seq", "track", "gen", "civil_day", "cost" };
            for (int i = 0; i < history.Count; i++)
            {
                if (history[i] is not Dictionary<string, object> rec) return false;
                bool hasRev = rec.ContainsKey("studio_rev");
                if (rec.Count != expectedKeys.Length + (hasRev ? 1 : 0)) return false;
                if (hasRev && !Whole(rec["studio_rev"], 0, 100000)) return false;
                foreach (var k in expectedKeys) if (!rec.ContainsKey(k)) return false;
                int rseq = i + 1;
                if (!Whole(rec["seq"], rseq, rseq)) return false;
                string track = rec.GetString("track", "");
                string gid = rec.GetString("gen", "");
                if (!Tracks.Contains(track) || (gid != "gen2" && gid != "gen3")) return false;
                if (rec.GetString("id", "") != $"tech-{rseq}-{track}-{gid}") return false;
                if (!Whole(rec["civil_day"], 1, todayCivil)) return false;
                int cday = rec.GetInt("civil_day");
                var d = GenDef(track, gid);
                if (cday < ReleaseDay(track, gid)) return false;
                if (d.GetString("requires", "") != cur[track]) return false;
                if (!Whole(rec["cost"], d.GetInt("cost"), d.GetInt("cost"))) return false;
                cur[track] = gid;
                string dk = cday.ToString();
                expectedDays[dk] = expectedDays.GetValueOrDefault(dk, 0) + d.GetInt("cost");
            }
            foreach (var track in Tracks)
                if (tracks.GetString(track, "") != cur[track]) return false;
            if (costDays.Count != expectedDays.Count) return false;
            foreach (var kv in costDays)
            {
                if (!expectedDays.TryGetValue(kv.Key, out int exp) || !Whole(kv.Value, exp, exp)) return false;
            }
            if (state.TryGetValue("cash_days", out var casdObj) && casdObj is Dictionary<string, object> cashDays
                && state.TryGetValue("office", out var offObj) && offObj is Dictionary<string, object> office)
            {
                int oday = office.GetInt("day", 0);
                foreach (var bucket in new[] { "today", "previous" })
                {
                    if (!cashDays.TryGetValue(bucket, out var bObj) || bObj is not Dictionary<string, object> bd) continue;
                    int spent = bd.GetInt("tech_upgrade", 0);
                    int dnum = bucket == "today" ? oday : oday - 1;
                    if (dnum < 1) { if (spent != 0) return false; }
                    else if (spent != expectedDays.GetValueOrDefault(dnum.ToString(), 0)) return false;
                }
            }
            return true;
        }
    }
}
