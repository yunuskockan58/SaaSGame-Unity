using SaaSGame.Core;
using Xunit;

namespace SaaSGame.Tests
{
    public class SmokeTests
    {
        [Fact]
        public void CoreRuntime_Int2AndMathHelpers_Work()
        {
            var a = new Int2(2, 3);
            var b = new Int2(4, -1);
            var sum = a + b;

            Assert.Equal(new Int2(6, 2), sum);
            Assert.Equal(5.0, MathHelpers.Clamp(10.0, 0.0, 5.0));
            Assert.Equal(0.5, MathHelpers.InverseLerp(0.0, 10.0, 5.0));
        }

        [Fact]
        public void CoreRuntime_SeededRandom_IsDeterministic()
        {
            var r1 = new SeededRandom(42);
            var r2 = new SeededRandom(42);

            Assert.Equal(r1.RandiRange(1, 100), r2.RandiRange(1, 100));
            Assert.Equal(r1.Randf(), r2.Randf());
        }
    }
}
