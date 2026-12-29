using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class Hiring
    {
        public static readonly Dictionary<string, int> Fees = new Dictionary<string, int>
        {
            { "systems", 220 }, { "dev", 260 }, { "support", 150 }, { "network", 295 }, { "sales", 190 }
        };
        public static readonly Dictionary<string, int> Wages = new Dictionary<string, int>
        {
            { "systems", 105 }, { "dev", 140 }, { "support", 75 }, { "network", 155 }, { "sales", 95 }
        };
        public static readonly List<int> Books = new List<int> { 21, 23, 26, 31, 34, 37, 41, 43 };
        public static readonly List<string> First = new List<string>
        {
            "Ece", "Arda", "Duru", "Kaan", "İpek", "Ozan", "Bora", "Defne", "Deniz", "Selin", "Mert", "Emre", "Aylin", "Cem", "Can", "Ekin", "Ela"
        };
        public static readonly List<string> Last = new List<string>
        {
            "Kaya", "Demir", "Aydın", "Yıldız", "Güneş", "Arı", "Özer", "Çelik", "Akın", "Şahin", "Yaşar", "Avcı", "Taş"
        };
        private static readonly Dictionary<string, int> RoleSeedOffset = new Dictionary<string, int>
        {
            { "systems", 0 }, { "dev", 3 }, { "support", 67 }, { "network", 107 }, { "sales", 151 }
        };
        public const int PromotionDays = 3;
        public const int PromotionMinutes = 120;

        public static Dictionary<string, object> Candidate(string key, int n, int option)
        {
            var seedNo = 6 * n + RoleSeedOffset[key] + option;
            var profileName = First[seedNo % First.Count] + " " + Last[(seedNo * 5 + seedNo / First.Count) % Last.Count];
            if (seedNo >= First.Count * Last.Count) profileName += $" · {seedNo}";
            var years = (new[] { 3, 1, 7 })[option] + (n % 3);
            var skill = (new[] { 70, 53, 89 })[option] + (n * 7 + option * 3) % 8;
            var wage = Wages[key] + (new[] { 0, -25, 50 })[option] + (n % 3) * 5;
            return new Dictionary<string, object>
            {
                { "id", n == 0 ? key : $"{key}_{n + 1}" },
                { "role", key },
                { "name", profileName },
                { "trait", StaffTraits.ForCandidate(key, n, option, years) },
                { "years", years },
                { "skill", skill },
                { "wage", wage },
                { "fee", Fees[key] },
                { "rate", 1.0 + (skill - 70) * 0.01 + (years - 3) * 0.025 }
            };
        }

        public static List<Dictionary<string, object>> Members(List<object> list, bool sys, bool dev, Dictionary<string, object> hr = null, int before = 100)
        {
            hr ??= new Dictionary<string, object>();
            var result = new List<Dictionary<string, object>> { new Dictionary<string, object>(), new Dictionary<string, object>() };
            var counts = new Dictionary<string, int>
            {
                { "systems", 0 }, { "dev", 0 }, { "support", 0 }, { "network", 0 }, { "sales", 0 }
            };
            if (list != null)
            {
                foreach (var entryObj in list)
                {
                    if (entryObj is not List<object> entry || entry.Count < 2) continue;
                    var key = entry[0].ToString();
                    var person = Candidate(key, counts[key], Convert.ToInt32(entry[1]));
                    if ((key == "systems" || key == "dev") && counts[key] == 0)
                        result[key == "dev" ? 1 : 0] = person;
                    else
                        result.Add(person);
                    counts[key]++;
                }
            }
            if (sys && result[0].Count == 0) result[0] = Candidate("systems", 0, 0);
            if (dev && result[1].Count == 0) result[1] = Candidate("dev", 0, 0);
            for (int i = 0; i < result.Count; i++)
            {
                var person = result[i];
                if (person.Count == 0) continue;
                var row = hr.GetDict(person.GetString("id"));
                if ((row.GetInt("severance", 0) > 0 || row.GetBool("resigned", false)) && row.GetInt("exit_book", 0) < before)
                {
                    result[i] = new Dictionary<string, object>();
                }
                else if (row.GetInt("level", 0) == 1 && row.GetInt("promotion_book", 0) < before)
                {
                    person["wage"] = PromotedWage(person.GetInt("wage", 0));
                    person["rate"] = PromotedRate(person.GetDouble("rate", 1.0));
                    person["promotion"] = 1;
                }
            }
            return result;
        }

        public static int PromotedWage(int baseWage) => (int)Math.Ceiling(baseWage * 1.2);
        public static double PromotedRate(double baseRate) => MathHelpers.Snapped(baseRate * 1.12, 0.0001);

        public static bool Integral(object x, int cap)
        {
            if (x is not (int or long or float or double)) return false;
            var d = Convert.ToDouble(x);
            return double.IsFinite(d) && d >= 0 && Math.Floor(d) == d && d <= cap;
        }

        public static bool ValidId(object id)
        {
            if (id is not string s) return false;
            if (Fees.ContainsKey(s)) return true;
            var parts = s.Split('_');
            return parts.Length == 2 && Fees.ContainsKey(parts[0]) && int.TryParse(parts[1], out var n) && n >= 2 && n.ToString() == parts[1];
        }

        public static int Book(int phase)
        {
            var last = 0;
            foreach (var start in Books)
            {
                if (phase < start) break;
                last = start;
            }
            return last;
        }

        public static int Cost(Dictionary<string, object> records, int period)
        {
            var fees = 0;
            if (records == null) return fees;
            foreach (var kv in records)
            {
                if (Convert.ToInt32(kv.Value) == period)
                {
                    var role = kv.Key.Split('_')[0];
                    if (Fees.TryGetValue(role, out var f)) fees += f;
                }
            }
            return fees;
        }

        public static int Severances(Dictionary<string, object> hr, int period)
        {
            var total = 0;
            if (hr == null) return total;
            foreach (var raw in hr.Values)
            {
                if (raw is Dictionary<string, object> row && row.GetInt("exit_book", 0) == period)
                    total += row.GetInt("severance", 0);
            }
            return total;
        }

        public static bool Valid(Dictionary<string, object> s)
        {
            var rosterObj = s.GetOrDefault("roster", new List<object>());
            if (rosterObj is not List<object> roster) return false;
            foreach (var entryObj in roster)
            {
                if (entryObj is not List<object> entry || entry.Count != 2) return false;
                var roleKey = entry[0]?.ToString() ?? "";
                if (!Fees.ContainsKey(roleKey)) return false;
                if (!Integral(entry[1], 2)) return false;
            }
            var hrObj = s.GetOrDefault("hr", new Dictionary<string, object>());
            if (hrObj is not Dictionary<string, object> hr) return false;
            var ids = new Dictionary<string, Dictionary<string, object>>();
            var sysFlag = s.GetBool("role", false);
            var devFlag = s.GetInt("staff", 0) > 0;
            var phase = s.GetInt("phase", 0);
            foreach (var person in Members(roster, sysFlag, devFlag))
            {
                if (person.Count > 0) ids[person.GetString("id")] = person;
            }
            foreach (var kv in hr)
            {
                if (!ids.ContainsKey(kv.Key)) return false;
                if (kv.Value is not Dictionary<string, object> row) return false;
                var expectedSize = 5 + (row.ContainsKey("exit_book") ? 1 : 0) + (row.ContainsKey("promotion_book") ? 1 : 0) + (row.ContainsKey("resigned") ? 1 : 0);
                if (row.Count != expectedSize) return false;
                if (row.ContainsKey("resigned") && (row["resigned"] is not bool rb || !rb || row.GetInt("severance", 0) != 0)) return false;
                foreach (var field in new[] { "promotion_book", "exit_book" })
                {
                    if (!row.ContainsKey(field)) continue;
                    if (!Integral(row[field], 43) || !Books.Contains(row.GetInt(field, -1)) || row.GetInt(field, 0) > phase) return false;
                    if (field == "exit_book" && row.GetInt("severance", 0) == 0 && !row.GetBool("resigned", false)) return false;
                    if (field == "promotion_book" && row.GetInt("level", 0) == 0) return false;
                }
                if ((row.GetInt("severance", 0) != 0 || row.GetBool("resigned", false)) && row.GetInt("exit_book", 0) < row.GetInt("promotion_book", 0)) return false;
                if (!Integral(row.GetOrDefault("days"), 1000000) || !Integral(row.GetOrDefault("last_day"), 1000000) || row.GetInt("days", 0) > row.GetInt("last_day", 0)) return false;
                var minObj = row.GetOrDefault("minutes");
                if (minObj is not (int or long or float or double)) return false;
                var minutes = Convert.ToDouble(minObj);
                var days = row.GetInt("days", 0);
                if (!double.IsFinite(minutes) || minutes < 0 || minutes > 1440.0 * days + 0.001) return false;
                if ((days == 0) != (minutes == 0) || (days == 0) != (row.GetInt("last_day", 0) == 0)) return false;
                if (!Integral(row.GetOrDefault("level"), 1) || !Integral(row.GetOrDefault("severance"), 10000)) return false;
                if (row.GetInt("level", 0) == 1 && (days < PromotionDays || minutes < PromotionMinutes)) return false;
                var wage = ids[kv.Key].GetInt("wage", 0);
                var sev = row.GetInt("severance", 0);
                if (sev != 0 && sev != (row.GetInt("level", 0) != 0 ? PromotedWage(wage) : wage)) return false;
            }
            var actual = new Dictionary<string, string>();
            foreach (var person in Members(roster, sysFlag, devFlag, hr))
            {
                if (person.Count > 0) actual[person.GetString("id")] = person.GetString("role");
            }
            if (actual.ContainsValue("systems") != sysFlag || actual.ContainsValue("dev") != devFlag) return false;
            var studio = s.GetDict("studio");
            foreach (var rawItem in studio.GetDict("items").Values)
            {
                if (rawItem is Dictionary<string, object> item && item.ContainsKey("worker") && !actual.ContainsKey(item.GetString("worker"))) return false;
            }
            foreach (var rawRow in studio.GetDict("desk_slots").Values)
            {
                if (rawRow is Dictionary<string, object> row)
                {
                    foreach (var who in row.Values)
                        if (!actual.ContainsKey(who?.ToString() ?? "")) return false;
                }
            }
            var hiresObj = s.GetOrDefault("hires", new Dictionary<string, object>());
            if (hiresObj is not Dictionary<string, object> hires) return false;
            foreach (var kv in hires)
            {
                if (!ids.ContainsKey(kv.Key) || !Integral(kv.Value, 43)) return false;
                var period = Convert.ToInt32(kv.Value);
                if (!Books.Contains(period) || period > phase) return false;
                if (period == 43 && !s.ContainsKey("continued")) return false;
            }
            return true;
        }

        public static bool Present(Dictionary<string, object> s, string key, int period)
        {
            var hires = s.GetDict("hires");
            foreach (var person in Members(s.GetList("roster"), s.GetBool("role", false), s.GetInt("staff", 0) > 0, s.GetDict("hr"), period))
            {
                if (person.GetString("role") == key && hires.GetInt(person.GetString("id"), 0) < period)
                    return true;
            }
            return false;
        }
    }
}
