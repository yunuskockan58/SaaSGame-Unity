using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class GuidedStaff
    {
        // Immutable roster taken when a guided period opens. Wages accrue even for
        // unseated staff; only people with a station can perform an assigned shift.
        public static void Attach(Dictionary<string, object> record, List<object> members, int debt = 0)
        {
            record["crew_v1"] = new List<object>(members);
            record["crew_used"] = new List<object>();
            record["crew_fraction"] = new Dictionary<string, object>();

            if (record.ContainsKey("initial_queue"))
                record["salary_due"] = debt;

            if (record.ContainsKey("seed_active"))
                record["arrears"] = debt;
        }

        public static int Wage(Dictionary<string, object> record, int legacy)
        {
            if (!record.ContainsKey("crew_v1"))
                return legacy;

            int total = 0;
            foreach (var member in (List<object>)record["crew_v1"])
            {
                var person = (Dictionary<string, object>)member;
                total += Convert.ToInt32(person["wage"]);
            }
            return total;
        }

        public static int Action(int index, int task)
        {
            return 100 + index * 4 + task;
        }

        public static bool Strong(string role, int task)
        {
            if (role == "support")
                return task == 0;

            if (role == "network")
                return task == 3;

            return role == (task == 0 || task == 3 ? "systems" : "dev");
        }

        public static int First(Dictionary<string, object> record, int task)
        {
            var crewV1 = (List<object>)record["crew_v1"];
            for (int i = 0; i < crewV1.Count; i++)
            {
                var person = (Dictionary<string, object>)crewV1[i];
                if (Strong(person["role"].ToString(), task) && Convert.ToBoolean(person["station"]) && !((List<object>)record["crew_used"]).Contains(person["id"]))
                    return Action(i, task);
            }
            return -1;
        }

        // Integer progress counters retain fractional effort between assignments.
        // A junior or off-specialty worker is not rounded up to a full expert.
        public static int Spend(Dictionary<string, object> record, int a, int baseValue)
        {
            if (!record.ContainsKey("crew_v1") || a < 100)
                return -1;

            int i = (a - 100) / 4;
            if (i >= ((List<object>)record["crew_v1"]).Count)
                return -1;

            var person = (Dictionary<string, object>)((List<object>)record["crew_v1"])[i];
            if (person["role"].ToString() == "sales" || !Convert.ToBoolean(person["station"]) || ((List<object>)record["crew_used"]).Contains(person["id"]))
                return -1;

            int task = (a - 100) % 4;
            bool good = Strong(person["role"].ToString(), task);
            string key = task.ToString();
            int existing = 0;
            if (record.TryGetValue("crew_fraction", out var cfObj) && cfObj is Dictionary<string, object> cf && cf.TryGetValue(key, out var ev))
                existing = Convert.ToInt32(ev);
            int points = existing + (int)Math.Round(baseValue * Convert.ToDouble(person["rate"]) * (good ? 1000 : 200));
            ((List<object>)record["crew_used"]).Add(person["id"]);
            if (record.TryGetValue("crew_fraction", out var cfWrite) && cfWrite is Dictionary<string, object> crewFractionDict)
                crewFractionDict[key] = points % 1000;

            return points / 1000;
        }

        public static void Reset(Dictionary<string, object> record)
        {
            if (record.ContainsKey("crew_v1"))
                ((List<object>)record["crew_used"]).Clear();
        }

        // JSON has only one numeric type. Godot compares nested containers strictly,
        // so replay must compare values recursively without weakening shape checks.
        public static bool Equal(object a, object b)
        {
            if (a is int || a is long || a is float || a is double)
                return (b is int || b is long || b is float || b is double) && Math.Abs(Convert.ToDouble(a) - Convert.ToDouble(b)) < 1e-9;

            if (a.GetType() != b.GetType())
                return false;

            if (a is List<object> listA && b is List<object> listB)
            {
                if (listA.Count != listB.Count)
                    return false;

                for (int i = 0; i < listA.Count; i++)
                {
                    if (!Equal(listA[i], listB[i]))
                        return false;
                }
                return true;
            }

            if (a is Dictionary<string, object> dictA && b is Dictionary<string, object> dictB)
            {
                if (dictA.Count != dictB.Count)
                    return false;

                foreach (var key in dictA.Keys)
                {
                    if (!dictB.ContainsKey(key) || !Equal(dictA[key], dictB[key]))
                        return false;
                }
                return true;
            }

            return a.Equals(b);
        }
    }
}
