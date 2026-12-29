using System.Linq;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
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

        [Fact]
        public void CoreHooks_EnsureInitialized_WiresCrossModuleDelegates()
        {
            CoreHooks.EnsureInitialized();

            Assert.True(CoreHooks.Initialized);
            Assert.True(StudioLayout.HiringValidId("dev"));
            Assert.False(StudioLayout.HiringValidId("not_a_role"));
            Assert.True(CloudDatacenter.TechHeatMultForGen("gen1") > 0);
        }

        [Fact]
        public void Shift_InstantiatesAndRunsCoreHelpers()
        {
            var shift = new Shift();

            Assert.Equal(900, shift.Cash);
            Assert.Equal(100, shift.Trust);
            Assert.Equal(0, shift.Phase);

            shift.RecordCash("test", 50);
            _ = shift.Employees();
            _ = shift.WageBalance();
        }

        [Fact]
        public void CoreAssembly_HasNoUnityOrGodotReferences()
        {
            var refs = typeof(Shift).Assembly.GetReferencedAssemblies();
            Assert.DoesNotContain(refs, r => r.Name != null && (r.Name.StartsWith("UnityEngine") || r.Name.StartsWith("Godot")));
        }
    }
}
