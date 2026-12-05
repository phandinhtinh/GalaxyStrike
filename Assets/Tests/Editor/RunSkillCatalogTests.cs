using System.Collections.Generic;
using GalaxyStrike.Data;
using NUnit.Framework;
using SkillId = GalaxyStrike.Data.RunSkillCatalog.Id;

namespace GalaxyStrike.Tests
{
    public sealed class RunSkillCatalogTests
    {
        [Test]
        public void Roll_ReturnsDistinctChoices()
        {
            var picks = RunSkillCatalog.Roll(new Dictionary<SkillId, int>(), new System.Random(1));
            Assert.AreEqual(RunSkillCatalog.ChoiceCount, picks.Count);
            CollectionAssert.AllItemsAreUnique(picks);
        }

        [Test]
        public void Roll_NoNewWeaponWhenSlotsFull_AndSkipsMaxed()
        {
            var owned = new Dictionary<SkillId, int>
            {
                { SkillId.Missile, 1 }, { SkillId.Drone, 1 }, { SkillId.SideCannon, 5 },
                { SkillId.Attack, 3 },
            };
            for (int seed = 0; seed < 200; seed++)
            {
                foreach (SkillId id in RunSkillCatalog.Roll(owned, new System.Random(seed)))
                {
                    Assert.AreNotEqual(SkillId.Shockwave, id);
                    Assert.AreNotEqual(SkillId.Lightning, id);
                    Assert.AreNotEqual(SkillId.SideCannon, id);
                    Assert.AreNotEqual(SkillId.Attack, id);
                }
            }
        }

        [Test]
        public void Roll_EmptyWhenEverythingMaxed()
        {
            var owned = new Dictionary<SkillId, int>();
            foreach (RunSkillCatalog.Skill skill in RunSkillCatalog.All)
                owned[skill.Id] = skill.MaxLevel;
            Assert.IsEmpty(RunSkillCatalog.Roll(owned, new System.Random(3)));
        }

        [Test]
        public void Catalog_HasDescriptionForEveryLevel()
        {
            for (int i = 0; i < RunSkillCatalog.All.Length; i++)
            {
                Assert.AreEqual(i, (int)RunSkillCatalog.All[i].Id, "All[] must be ordered by Id");
                Assert.AreEqual(RunSkillCatalog.All[i].MaxLevel, RunSkillCatalog.All[i].Levels.Length);
            }
        }

        [Test]
        public void ExpToNext_GrowsWithLevel()
        {
            Assert.Greater(RunSkillCatalog.ExpToNext(5, 200), RunSkillCatalog.ExpToNext(1, 200));
            Assert.GreaterOrEqual(RunSkillCatalog.ExpToNext(1, 0), 3);
        }
    }
}
