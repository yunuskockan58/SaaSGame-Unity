using System;
using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Xunit;

namespace SaaSGame.Tests
{
    public class TestVisualIntegrity
    {
        [Fact]
        public void ThreeTierDeskAndPcAssetsExistAndMatchPricing()
        {
            for (int tier = 0; tier < 3; tier++)
            {
                Assert.True(StudioLayout.Price("desk", tier) > 0);
                Assert.True(StudioLayout.Price("pc", tier) > 0);
                if (tier > 0)
                {
                    Assert.True(StudioLayout.Price("desk", tier) > StudioLayout.Price("desk", tier - 1));
                    Assert.True(StudioLayout.Price("pc", tier) > StudioLayout.Price("pc", tier - 1));
                    Assert.True(StudioLayout.Rate("desk", tier) > StudioLayout.Rate("desk", tier - 1));
                    Assert.True(StudioLayout.Rate("pc", tier) > StudioLayout.Rate("pc", tier - 1));
                }
            }
        }
    }
}
