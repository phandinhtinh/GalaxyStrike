using GalaxyStrike.Save;
using NUnit.Framework;

namespace GalaxyStrike.Tests
{
    /// <summary>Cân bằng kinh tế: giá nâng cấp tàu, thưởng màn và HP boss theo màn.</summary>
    public sealed class EconomyTests
    {
        private static readonly ShipUpgradeType[] Types =
        {
            ShipUpgradeType.Damage, ShipUpgradeType.FireRate, ShipUpgradeType.MaxHealth, ShipUpgradeType.MoveSpeed
        };

        [Test]
        public void UpgradeCost_RisesEachLevel()
        {
            foreach (ShipUpgradeType type in Types)
                for (int level = 1; level < ShipUpgradeCatalog.MaxLevel; level++)
                    Assert.Greater(ShipUpgradeCatalog.GetCost(type, level), ShipUpgradeCatalog.GetCost(type, level - 1),
                        $"{type} Lv.{level}");
        }

        [Test]
        public void MaxingAllUpgrades_FitsCampaignIncomeScale()
        {
            int total = 0;
            foreach (ShipUpgradeType type in Types)
                for (int level = 0; level < ShipUpgradeCatalog.MaxLevel; level++)
                    total += ShipUpgradeCatalog.GetCost(type, level);

            int campaignRewards = 0;
            for (int level = 1; level <= 50; level++)
                campaignRewards += LevelManager.GetRewardCoins(level);

            Assert.Less(total, 40000);
            // Level rewards alone (no enemy coin drops) should cover over a third of all upgrades.
            Assert.Greater(campaignRewards * 3, total);
        }

        [Test]
        public void RewardCoins_BossBeatsEliteBeatsNormal()
        {
            Assert.Greater(LevelManager.GetRewardCoins(10), LevelManager.GetRewardCoins(15));
            Assert.Greater(LevelManager.GetRewardCoins(15), LevelManager.GetRewardCoins(14));
        }

        [Test]
        public void BossHealth_GrowsWithinZoneAndResetsNextZone()
        {
            Assert.AreEqual(1f, LevelManager.GetBossHealthMultiplier(1), 1e-4f);
            Assert.Greater(LevelManager.GetBossHealthMultiplier(9), LevelManager.GetBossHealthMultiplier(2));
            Assert.Greater(LevelManager.GetBossHealthMultiplier(10), LevelManager.GetBossHealthMultiplier(9));
            Assert.AreEqual(1f, LevelManager.GetBossHealthMultiplier(11), 1e-4f);
        }
    }
}
