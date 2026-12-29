using System;
using System.Collections.Generic;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class ContractBoard
    {
        public static readonly List<string> Profiles = new List<string> { "web", "api", "migration", "urgent" };
        public static readonly List<string> Tr = new List<string> { "Kurumsal web sitesi", "API ve veritabanı entegrasyonu", "Sunucu taşıma ve performans", "Acil hata düzeltmesi" };
        public static readonly List<string> En = new List<string> { "Corporate website", "API and database integration", "Server migration and tuning", "Urgent bug fix" };
        public static readonly List<string> Roles = new List<string> { "consulting", "dev", "systems", "dev" };
        public static readonly List<int> Hours = new List<int> { 3, 4, 4, 2 };
        public static readonly List<int> Price = new List<int> { 510, 680, 720, 440 };
        public static readonly List<int> Bonus = new List<int> { 60, 90, 105, 70 };
        public static readonly List<string> Clients = new List<string> { "Luna Tekstil", "Mavi Atlas", "Pera Labs", "Nimbus Works", "Ada Studio", "Orion Health", "Ardıç Data", "Atlas Foods", "Fener Lojistik", "Koru Solar", "Mira Market" };

        public static readonly List<string> V2Profiles = new List<string> { "cloud_setup", "security_migration" };
        public static readonly List<string> V2Tr = new List<string> { "Bulut Altyapı Kurulumu", "Kurumsal Güvenlik & Yedekleme Geçişi" };
        public static readonly List<string> V2En = new List<string> { "Cloud Infrastructure Setup", "Enterprise Security & Backup Migration" };
        public static readonly List<string> V2Roles = new List<string> { "systems", "systems" };
        public static readonly List<List<string>> V2TeamRoles = new List<List<string>>
        {
            new List<string> { "systems", "network" },
            new List<string> { "systems", "dev" },
        };
        public static readonly List<int> V2Hours = new List<int> { 5, 6 };
        public static readonly List<int> V2Price = new List<int> { 1080, 1240 };
        public static readonly List<int> V2Bonus = new List<int> { 180, 220 };
        public static readonly List<string> V2Clients = new List<string> { "Kuzey Banka", "Marmara Sigorta", "Anadolu Lojistik", "Ege Enerji", "Boğaz Holding", "Sancak Sağlık" };

        public static readonly Dictionary<string, List<int>> Stages = new Dictionary<string, List<int>>
        {
            ["web"] = new List<int> { 12, 50, 76, 86, 95, 100 },
            ["api"] = new List<int> { 9, 17, 25, 78, 94, 100 },
            ["migration"] = new List<int> { 10, 15, 19, 30, 73, 100 },
            ["urgent"] = new List<int> { 12, 17, 22, 65, 94, 100 },
            ["cloud_setup"] = new List<int> { 10, 20, 30, 50, 80, 100 },
            ["security_migration"] = new List<int> { 12, 24, 42, 68, 88, 100 },
        };

        // Hooks for sim object methods (wired at Kapı 2 #9)
        public static Func<Dictionary<string, object>, string, int> SimCountRole = (_, _) => 0;
        public static Action<Dictionary<string, object>, string, int> SimRecordCash = (_, _, _) => { };

        public static int Workday(int day)
        {
            while (day > 1 && CalendarLedger.IsWeekend(day)) day -= 1;
            return day;
        }

        public static int Deadline(int day, int extra)
        {
            for (int i = 0; i < extra; i++)
            {
                day += 1;
                while (CalendarLedger.IsWeekend(day)) day += 1;
            }
            return day;
        }

        public static List<int> Edges(string profile)
        {
            return Stages.TryGetValue(profile, out var list) ? list : new List<int> { 10, 25, 55, 80, 95, 100 };
        }

        public static Dictionary<string, object> Quote(int day, int slot)
        {
            if (day < 1 || day > 1000000 || Workday(day) != day || slot < 0 || slot > 3)
                return new Dictionary<string, object>();
            int p = MathHelpers.PosMod(day - 1 + slot, 4);
            int fee = Price[p] + (MathHelpers.PosMod(day * 17 + p * 11, 9) * 5);
            int bonus = Bonus[p];
            return new Dictionary<string, object>
            {
                ["id"] = $"{day}:{slot}",
                ["client"] = Clients[MathHelpers.PosMod(day * 3 + slot * 5, Clients.Count)],
                ["profile"] = Profiles[p],
                ["title_tr"] = Tr[p],
                ["title_en"] = En[p],
                ["role"] = Roles[p],
                ["hours"] = Hours[p],
                ["fee"] = fee,
                ["bonus"] = bonus,
                ["cancel_fee"] = (int)Math.Ceiling(fee / 5.0),
                ["deadline_day"] = Deadline(day, p == 3 ? 0 : (p == 2 ? 2 : 1)),
                ["deadline_minute"] = 1080,
                ["used"] = false,
                ["expired"] = false,
            };
        }

        public static int IdDay(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            if (id.StartsWith("v2:"))
            {
                var vp = id.Split(':');
                return vp.Length == 3 && int.TryParse(vp[1], out int v2d) ? v2d : 0;
            }
            var parts = id.Split(':');
            return parts.Length > 0 && int.TryParse(parts[0], out int d) ? d : 0;
        }

        public static Dictionary<string, object> QuoteV2(int day, int slot)
        {
            if (day < 1 || day > 1000000 || Workday(day) != day || slot < 0 || slot > 1)
                return new Dictionary<string, object>();
            int fee = V2Price[slot] + (MathHelpers.PosMod(day * 19 + slot * 13, 9) * 10);
            int bonus = V2Bonus[slot];
            var req = new List<object>();
            foreach (var r in V2TeamRoles[slot]) req.Add(r);
            return new Dictionary<string, object>
            {
                ["id"] = $"v2:{day}:{slot}",
                ["edition"] = 2,
                ["client"] = V2Clients[MathHelpers.PosMod(day * 5 + slot * 7, V2Clients.Count)],
                ["profile"] = V2Profiles[slot],
                ["title_tr"] = V2Tr[slot],
                ["title_en"] = V2En[slot],
                ["role"] = V2Roles[slot],
                ["required_roles"] = req,
                ["hours"] = V2Hours[slot],
                ["fee"] = fee,
                ["bonus"] = bonus,
                ["cancel_fee"] = (int)Math.Ceiling(fee / 5.0),
                ["deadline_day"] = Deadline(day, 3),
                ["deadline_minute"] = 1080,
                ["used"] = false,
                ["expired"] = false,
            };
        }

        public static Dictionary<string, object> ById(string id)
        {
            if (string.IsNullOrEmpty(id)) return new Dictionary<string, object>();
            if (id.StartsWith("v2:"))
            {
                var vp = id.Split(':');
                if (vp.Length != 3 || !int.TryParse(vp[1], out int v2d) || !int.TryParse(vp[2], out int v2s))
                    return new Dictionary<string, object>();
                var qv2 = QuoteV2(v2d, v2s);
                return qv2.GetString("id", "") == id ? qv2 : new Dictionary<string, object>();
            }
            var parts = id.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int d) || !int.TryParse(parts[1], out int slot))
                return new Dictionary<string, object>();
            var q = Quote(d, slot);
            return q.GetString("id", "") == id ? q : new Dictionary<string, object>();
        }

        public static Dictionary<string, object> Active(Dictionary<string, object> s)
        {
            return ById(s.GetDict("office").GetString("board_id", ""));
        }

        public static bool Unlocked(Dictionary<string, object> s)
        {
            int phase = s.GetInt("phase", 0);
            return (phase == 0 || phase == 2) && s.GetDict("office").GetDict("history").GetInt("clients", 0) > 0;
        }

        public static bool UnlockedV2(Dictionary<string, object> s)
        {
            int phase = s.GetInt("phase", 0);
            return (phase == 0 || phase == 2 || phase == 8)
                && (s.GetBool("product", false) || s.GetDict("office").GetDict("history").GetInt("clients", 0) >= 2);
        }

        public static List<Dictionary<string, object>> Offers(Dictionary<string, object> s)
        {
            var outList = new List<Dictionary<string, object>>();
            if (!Unlocked(s)) return outList;
            var office = s.GetDict("office");
            int day = office.GetInt("day", 1);
            double minute = office.GetDouble("minute", 540.0);
            var boardLog = s.GetDict("board_log");
            string boardId = office.GetString("board_id", "");
            int edition = Workday(day);
            int slots = 3 + (StudioNavigation.AccessibleBoard(s.GetDict("studio")) ? 1 : 0);
            for (int slot = 0; slot < slots; slot++)
            {
                var q = Quote(edition, slot);
                string qid = q.GetString("id", "");
                q["used"] = boardLog.ContainsKey(qid) || boardId == qid;
                int dlDay = q.GetInt("deadline_day", 0);
                double dlMin = q.GetDouble("deadline_minute", 1080.0);
                q["expired"] = day > dlDay || (day == dlDay && minute > dlMin);
                outList.Add(q);
            }
            return outList;
        }

        public static List<string> MissingRoles(Dictionary<string, object> s, Dictionary<string, object> q)
        {
            var missing = new List<string>();
            foreach (var r in q.GetList("required_roles"))
            {
                string rs = r?.ToString() ?? "";
                if (SimCountRole(s, rs) <= 0) missing.Add(rs);
            }
            return missing;
        }

        public static List<Dictionary<string, object>> OffersV2(Dictionary<string, object> s)
        {
            var outList = new List<Dictionary<string, object>>();
            if (!UnlockedV2(s)) return outList;
            var office = s.GetDict("office");
            int day = office.GetInt("day", 1);
            double minute = office.GetDouble("minute", 540.0);
            var boardLog = s.GetDict("board_log");
            string boardId = office.GetString("board_id", "");
            int edition = Workday(day);
            for (int slot = 0; slot < V2Profiles.Count; slot++)
            {
                var q = QuoteV2(edition, slot);
                string qid = q.GetString("id", "");
                q["used"] = boardLog.ContainsKey(qid) || boardId == qid;
                int dlDay = q.GetInt("deadline_day", 0);
                double dlMin = q.GetDouble("deadline_minute", 1080.0);
                q["expired"] = day > dlDay || (day == dlDay && minute > dlMin);
                var miss = MissingRoles(s, q);
                q["missing_roles"] = miss;
                q["team_ready"] = miss.Count == 0;
                outList.Add(q);
            }
            return outList;
        }

        public static bool Accept(Dictionary<string, object> s, string id)
        {
            bool isV2 = id.StartsWith("v2:");
            bool allowed = isV2 ? UnlockedV2(s) : Unlocked(s);
            var office = s.GetDict("office");
            if (!allowed || office.GetString("job", "") != "" || office.GetDouble("minute", 540.0) >= 1080.0)
                return false;
            var pool = isV2 ? OffersV2(s) : Offers(s);
            foreach (var q in pool)
            {
                if (q.GetString("id", "") != id || q.GetBool("used", false) || q.GetBool("expired", false)) continue;
                if (isV2 && !q.GetBool("team_ready", false)) continue;
                office["board_id"] = id;
                office["job"] = "contract";
                office["done"] = 0.0;
                office["deadline"] = new Dictionary<string, object>
                {
                    ["day"] = q.GetInt("deadline_day", 1),
                    ["minute"] = q.GetInt("deadline_minute", 1080),
                    ["trust_cost"] = 5,
                    ["late"] = false,
                };
                return true;
            }
            return false;
        }

        public static void Complete(Dictionary<string, object> s)
        {
            var q = Active(s);
            if (q.IsEmpty()) return;
            if (!s.ContainsKey("board_log") || s["board_log"] is not Dictionary<string, object> boardLog)
            {
                boardLog = new Dictionary<string, object>();
                s["board_log"] = boardLog;
            }
            string qid = q.GetString("id", "");
            if (boardLog.ContainsKey(qid)) return;
            var office = s.GetDict("office");
            bool onTime = !office.GetDict("deadline").GetBool("late", false);
            int amount = q.GetInt("fee", 0) + (onTime ? q.GetInt("bonus", 0) : 0);
            bool primary = s.GetInt("phase", 0) == 0;
            boardLog[qid] = new Dictionary<string, object>
            {
                ["result"] = "paid",
                ["ontime"] = onTime,
                ["primary"] = primary,
            };
            s["cash"] = s.GetInt("cash", 0) + amount;
            SimRecordCash(s, "consulting", amount);
            var history = office.GetDict("history");
            if (!office.ContainsKey("history")) office["history"] = history;
            history["clients"] = history.GetInt("clients", 0) + 1;
            history["revenue"] = history.GetInt("revenue", 0) + amount;
            if (primary)
            {
                s["selected"] = 2;
                s["invoice"] = amount;
                s["phase"] = 2;
                s["board_invoice"] = qid;
            }
            s["headline"] = $"Fatura tahsil edildi: +{amount} USD. Kalan saatlerini nasıl kullanacaksın?";
        }

        public static void MarkCancelled(Dictionary<string, object> s)
        {
            string id = s.GetDict("office").GetString("board_id", "");
            if (id == "") return;
            if (!s.ContainsKey("board_log") || s["board_log"] is not Dictionary<string, object> boardLog)
            {
                boardLog = new Dictionary<string, object>();
                s["board_log"] = boardLog;
            }
            if (!boardLog.ContainsKey(id))
                boardLog[id] = new Dictionary<string, object> { ["result"] = "cancelled" };
        }

        public static Dictionary<string, object> Audit(object logObj, int day = 1000000)
        {
            if (logObj is not Dictionary<string, object> log || log.Count > 400000)
                return new Dictionary<string, object>();
            int total = 0;
            int paid = 0;
            int side = 0;
            foreach (var kv in log)
            {
                string key = kv.Key;
                var q = ById(key);
                if (q.IsEmpty() || IdDay(key) > day) return new Dictionary<string, object>();
                if (kv.Value is not Dictionary<string, object> e) return new Dictionary<string, object>();
                if (e.GetString("result", "") == "cancelled" && e.Count == 1) continue;
                if (e.GetString("result", "") != "paid" || e.Count != 3) return new Dictionary<string, object>();
                if (!e.TryGetValue("ontime", out var ot) || ot is not bool onTime) return new Dictionary<string, object>();
                if (!e.TryGetValue("primary", out var pr) || pr is not bool isPrimary) return new Dictionary<string, object>();
                if (key.StartsWith("v2:") && isPrimary) return new Dictionary<string, object>();
                total += q.GetInt("fee", 0) + (onTime ? q.GetInt("bonus", 0) : 0);
                paid += 1;
                if (!isPrimary) side += 1;
            }
            return new Dictionary<string, object>
            {
                ["total"] = total,
                ["paid"] = paid,
                ["side"] = side,
            };
        }

        public static bool ValidInvoice(Dictionary<string, object> s)
        {
            s.TryGetValue("board_invoice", out var idObj);
            if (s.GetInt("selected", -1) != 2) return string.IsNullOrEmpty(idObj?.ToString());
            if (idObj is not string id || id.StartsWith("v2:")) return false;
            var q = ById(id);
            var e = s.GetDict("board_log").GetDict(id);
            return !q.IsEmpty()
                && e.GetString("result", "") == "paid"
                && e.GetBool("primary", false)
                && s.GetInt("invoice", 0) == q.GetInt("fee", 0) + (e.GetBool("ontime", false) ? q.GetInt("bonus", 0) : 0);
        }
    }
}
