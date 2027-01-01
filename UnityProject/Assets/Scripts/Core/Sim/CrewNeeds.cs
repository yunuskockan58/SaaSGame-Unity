using System;
using System.Collections.Generic;
using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class CrewNeeds
    {
        public static readonly Dictionary<string, object> Initial = new Dictionary<string, object>
        {
            { "energy", 82.0 }, { "hunger", 18.0 }, { "motivation", 65.0 }, { "comfort", 65.0 }, { "stress", 22.0 }
        };
        public const double Quantum = 0.25;
        public const double KioskQueueRelief = 0.40;

        private static readonly HashSet<string> ValidActivities = new HashSet<string>
        {
            "work", "coffee", "lunch", "walk", "idle", "sofa", "sofa_lunch", "snack", "meal", "toilet"
        };

        public static Dictionary<string, object> Seed() => new Dictionary<string, object>(Initial);

        public static bool Valid(object n)
        {
            if (n is not Dictionary<string, object> dict) return false;
            foreach (var k in Initial.Keys)
            {
                if (!dict.TryGetValue(k, out var v) || v is not (int or long or float or double)) return false;
                var dv = Convert.ToDouble(v);
                if (!double.IsFinite(dv) || dv < 0.0 || dv > 100.0) return false;
            }
            return true;
        }

        private static double Points(double x)
            => Math.Floor(10000.0 * Math.Clamp(x, 0.0, 100.0) + 0.50000001) / 10000.0;

        public static Dictionary<string, object> NextDay(Dictionary<string, object> n)
        {
            var outDict = Valid(n) ? new Dictionary<string, object>(n) : new Dictionary<string, object>(Initial);
            outDict["energy"] = Points(Math.Max(65.0, Math.Min(95.0, outDict.GetDouble("energy", 82.0) + 34.0)));
            outDict["hunger"] = Points(Math.Min(22.0, outDict.GetDouble("hunger", 18.0)));
            outDict["stress"] = Points(Math.Max(10.0, outDict.GetDouble("stress", 22.0) - 17.0));
            return outDict;
        }

        private static double Score(Dictionary<string, object> n)
        {
            return 0.28 * (n.GetDouble("energy", 82.0) - 82.0)
                - 0.19 * (n.GetDouble("hunger", 18.0) - 18.0)
                + 0.22 * (n.GetDouble("motivation", 65.0) - 65.0)
                + 0.13 * (n.GetDouble("comfort", 65.0) - 65.0)
                - 0.18 * (n.GetDouble("stress", 22.0) - 22.0);
        }

        public static double Efficiency(Dictionary<string, object> n)
        {
            var score = Score(n);
            return Math.Clamp(1.0 + Math.Sign(score) * Math.Max(0.0, Math.Abs(score) - 1.5) * 0.0045, 0.82, 1.10);
        }

        public static double BreakFactor(Dictionary<string, object> n)
        {
            var pressure = 0.38 * (82.0 - n.GetDouble("energy", 82.0))
                + 0.24 * (n.GetDouble("hunger", 18.0) - 18.0)
                + 0.25 * (n.GetDouble("stress", 22.0) - 22.0)
                + 0.09 * (65.0 - n.GetDouble("comfort", 65.0))
                + 0.04 * (65.0 - n.GetDouble("motivation", 65.0));
            return Math.Clamp(1.0 - Math.Sign(pressure) * Math.Max(0.0, Math.Abs(pressure) - 1.5) * 0.004, 0.82, 1.12);
        }

        private static void Tick(Dictionary<string, object> n, double dt, string activity, Dictionary<string, object> r, int queue, bool deadlineUrgent, bool matched)
        {
            var personality = r.GetString("trait", "");
            var work = activity == "work";
            var lunch = activity == "lunch" || activity == "sofa_lunch";
            var lounge = activity == "sofa" || activity == "sofa_lunch";
            var meal = activity == "meal";
            var snack = activity == "snack" || meal;
            var toilet = activity == "toilet";
            var coffee = activity == "coffee";
            var resting = coffee || lunch || lounge || snack || toilet;
            var noise = Math.Clamp(r.GetDouble("noise", 0.0), 0.0, 1.5);
            var temp = r.GetDouble("climate", 22.0);
            var thermal = Math.Clamp((Math.Max(0.0, temp - 24.0) + Math.Max(0.0, 20.0 - temp)) / 16.0, 0.0, 1.0);
            var environment = Math.Clamp(
                65.0 + 70.0 * (r.GetDouble("desk_comfort", 1.0) - 1.0)
                + 140.0 * (r.GetDouble("plant_lighting", 1.0) - 1.0) - 40.0 * thermal,
                12.0, 93.0);
            if (work && personality == "noise_sensitive" && (noise < 0.35 || r.GetBool("headset", false)))
                environment += StaffTraits.Catalog.GetDict("noise_sensitive").GetDouble("comfort", 0.0);

            var energy = n.GetDouble("energy", 82.0);
            var hunger = n.GetDouble("hunger", 18.0);
            var comfort = n.GetDouble("comfort", 65.0);
            var stress = n.GetDouble("stress", 22.0);
            var motivation = n.GetDouble("motivation", 65.0);

            var energyRate = activity == "walk" ? -0.018 : 0.025;
            if (work)
            {
                energyRate = -0.125 * r.GetDouble("chair_fatigue", 1.0);
                if (r.GetString("complaint", "") != "")
                    energyRate -= 0.045 * noise + 0.06 * thermal;
            }
            else if (lounge)
            {
                energyRate = 1.05;
            }
            else if (coffee)
            {
                energyRate = r.GetBool("coffee_access", false) ? 0.85 : 0.60;
                if (personality == "coffee_lover" && r.GetBool("coffee_access", false))
                    energyRate *= StaffTraits.Catalog.GetDict("coffee_lover").GetDouble("energy", 1.0);
            }
            else if (lunch)
            {
                energyRate = 0.33;
            }

            var hungerRate = meal ? -2.8 : snack ? -1.8 : (lunch ? -0.95 : (work ? 0.145 : 0.105));
            var strain = -0.052 + 0.18 * noise + 0.10 * thermal;
            var complaint = r.GetString("complaint", "");
            if (work && (complaint == "heat" || complaint == "both")) strain += 0.055;
            if (queue > 3)
                strain += 0.12 * (r.GetBool("ops_kiosk_access", false) && work ? 1.0 - KioskQueueRelief : 1.0);
            if (deadlineUrgent) strain += 0.11;
            strain += 0.15 * Math.Clamp((53.0 - energy) / 40.0, 0.0, 1.0)
                + 0.12 * Math.Clamp((hunger - 51.0) / 35.0, 0.0, 1.0);

            if (resting)
                strain = lounge ? -0.62 : (lunch ? -0.32 : (meal ? -0.40 : snack ? -0.23 : toilet ? -0.55 : -0.43));
            else if (!work)
                strain = Math.Min(strain * 0.45, 0.045) - 0.055;

            if (queue > 3) strain = StaffTraits.Strain(personality, strain);

            var equipmentMorale = work ? 16.0 * (r.GetDouble("equipment_fit", 0.5) - 0.5) : 0.0;
            if (work && personality == "coffee_lover" && !r.GetBool("coffee_access", false))
                equipmentMorale += StaffTraits.Catalog.GetDict("coffee_lover").GetDouble("morale", 0.0);

            var moraleTarget = Math.Clamp(
                65.0 + equipmentMorale
                + (work ? r.GetDouble("meeting_morale", 0.0) : 0.0)
                + (snack ? 12.0 : 0.0)
                + 0.45 * (comfort - 65.0) - 0.58 * (stress - 22.0)
                + (work ? (matched ? 9.0 : -8.0) : 0.0),
                16.0, 91.0);

            n["energy"] = Points(energy + energyRate * dt);
            n["hunger"] = Points(hunger + hungerRate * dt);
            n["comfort"] = Points(MathHelpers.Lerp(comfort, environment, Math.Min(1.0, 0.035 * dt)));
            n["stress"] = Points(stress + strain * dt);
            n["motivation"] = Points(MathHelpers.Lerp(motivation, moraleTarget, Math.Min(1.0, 0.018 * dt)));
        }

        public static void Advance(Dictionary<string, object> n, double dt, string activity, Dictionary<string, object> readings, int queue, bool deadlineUrgent, bool matched)
        {
            if (!double.IsFinite(dt) || dt <= 0.0 || !ValidActivities.Contains(activity)) return;
            while (dt > Quantum)
            {
                Tick(n, Quantum, activity, readings, queue, deadlineUrgent, matched);
                dt -= Quantum;
            }
            Tick(n, dt, activity, readings, queue, deadlineUrgent, matched);
        }
    }
}
