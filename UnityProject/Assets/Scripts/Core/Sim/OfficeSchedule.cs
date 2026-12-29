using SaaSGame.Core;

namespace SaaSGame.Core.Sim
{
    public class OfficeSchedule
    {
        public static double Variation(int day, int kind, int evt)
        {
            var rng = new SeededRandom(day * 7919 + kind * 367 + evt * 29);
            return rng.Randf();
        }

        public static System.Collections.Generic.Dictionary<string, object> ShiftTimes(int day, int i)
        {
            var a = (day * 5 + i * 7 + (int)(Variation(day / 16, 0, 72) * 16.0)) % 16;
            var e = (day * 3 + i * 5 + (int)(Variation(day / 8, 0, 73) * 8.0)) % 8;
            return new System.Collections.Generic.Dictionary<string, object>
            {
                { "arrival", 540 + a },
                { "departure", 1065 + e }
            };
        }
    }
}
