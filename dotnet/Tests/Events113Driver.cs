using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class Events113Driver
    {
        private static readonly string[] PreferredChoices = { "skip", "focus", "save", "defer", "hold", "expert", "team" };

        public static bool Answer(Shift s)
        {
            if (!CompanyEvents.Pending(s.State)) return false;
            var choices = CompanyEvents.Choices(s.State);
            foreach (var id in PreferredChoices)
            {
                foreach (var opt in choices)
                {
                    if (opt.GetString("id", "") == id && opt.GetBool("enabled", false))
                        return CompanyEvents.Resolve(s.State, id);
                }
            }
            return false;
        }

        internal static void CloseTime(Shift s)
        {
            OfficeClock.Advance(s.State, 2000, false);
            if (Answer(s)) OfficeClock.Advance(s.State, 2000, false);
        }

        [Fact]
        public void Answer_WhenNoEventPending_ReturnsFalse()
        {
            CoreHooks.EnsureInitialized();
            var s = new Shift();
            OfficeClock.Ensure(s.State);
            Assert.False(Answer(s));
        }
    }
}
