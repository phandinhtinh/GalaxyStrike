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
                { SkillId.SolarLance, 1 }, { SkillId.StarSaws, 1 },
                { SkillId.Attack, 3 },
            };
            Assert.AreEqual(RunSkillCatalog.MaxWeapons, 5, "update owned weapons above when MaxWeapons changes");
            for (int seed = 0; seed < 200; seed++)
            {
                foreach (SkillId id in RunSkillCatalog.Roll(owned, new System.Random(seed)))
                {
                    Assert.AreNotEqual(SkillId.Shockwave, id);
                    Assert.AreNotEqual(SkillId.Lightning, id);
                    Assert.AreNotEqual(SkillId.NovaSlash, id);
                    Assert.AreNotEqual(SkillId.SeekerShards, id);
                    Assert.AreNotEqual(SkillId.SideCannon, id);
                    Assert.AreNotEqual(SkillId.Attack, id);
                }
            }
        }

        [Test]
        public void Roll_SubCardsNeedTheirWeapon_AndEvolutionsNeverRoll()
        {
            bool sawOvercharge = false;
            var without = new Dictionary<SkillId, int>();
            // Đủ 5 ô chỉ số: thẻ phụ vẫn ra được vì không chiếm ô.
            var with = new Dictionary<SkillId, int>
            {
                { SkillId.SolarLance, 1 }, { SkillId.Firepower, 1 }, { SkillId.Attack, 1 },
                { SkillId.RapidFire, 1 }, { SkillId.Hull, 1 }, { SkillId.Barrier, 1 },
            };
            for (int seed = 0; seed < 300; seed++)
            {
                foreach (SkillId id in RunSkillCatalog.Roll(without, new System.Random(seed)))
                    Assert.IsTrue(RunSkillCatalog.Get(id).IsCore, id + " offered without its weapon");
                foreach (SkillId id in RunSkillCatalog.Roll(with, new System.Random(seed)))
                {
                    RunSkillCatalog.Skill skill = RunSkillCatalog.Get(id);
                    Assert.IsFalse(skill.IsEvolution, id + " is an evolution");
                    Assert.IsTrue(skill.IsCore || skill.Requires == SkillId.SolarLance, id + " needs a weapon not owned");
                    sawOvercharge |= id == SkillId.LanceOvercharge;
                }
            }
            Assert.IsTrue(sawOvercharge);
        }

        [Test]
        public void Evolutions_OfferTwoPaths_ThenNoneOnceChosen()
        {
            var owned = new Dictionary<SkillId, int> { { SkillId.StarSaws, 5 } };
            CollectionAssert.AreEquivalent(new[] { SkillId.BladeBarrier, SkillId.SawTempest },
                RunSkillCatalog.Evolutions(SkillId.StarSaws, owned));
            owned[SkillId.SawTempest] = 1;
            Assert.IsEmpty(RunSkillCatalog.Evolutions(SkillId.StarSaws, owned));
            Assert.IsEmpty(RunSkillCatalog.Evolutions(SkillId.Drone, owned), "weapons without evolutions");
            Assert.AreEqual(RunSkillCatalog.Element.Frost, RunSkillCatalog.ElementOf(SkillId.SawTempest));
            Assert.AreEqual(RunSkillCatalog.Get(SkillId.TwinOrbit).MaxLevel, RunSkillCatalog.RunCap(SkillId.TwinOrbit, 0));
        }

        [Test]
        public void RollSequence_CountsEarlierPicks_AndStopsWhenNothingLeft()
        {
            // Chỉ còn Attack cấp 2 -> 3 nâng được: rút 3 lần chỉ ra 1 thẻ.
            var owned = new Dictionary<SkillId, int>();
            foreach (RunSkillCatalog.Skill skill in RunSkillCatalog.All)
                owned[skill.Id] = skill.MaxLevel;
            owned[SkillId.Attack] = 2;
            CollectionAssert.AreEqual(new[] { SkillId.Attack }, RunSkillCatalog.RollSequence(owned, 3, new System.Random(5)));

            // Từ rỗng: 3 thẻ, không vượt cấp tối đa của từng skill.
            for (int seed = 0; seed < 100; seed++)
            {
                var picks = RunSkillCatalog.RollSequence(new Dictionary<SkillId, int>(), 3, new System.Random(seed));
                Assert.AreEqual(3, picks.Count);
                foreach (SkillId id in picks)
                    Assert.LessOrEqual(picks.FindAll(p => p == id).Count, RunSkillCatalog.Get(id).MaxLevel);
            }
        }

        [Test]
        public void Roll_NoNewPassiveWhenSlotsFull()
        {
            var owned = new Dictionary<SkillId, int>
            {
                { SkillId.Firepower, 1 }, { SkillId.Attack, 1 }, { SkillId.RapidFire, 1 },
                { SkillId.Hull, 1 }, { SkillId.Barrier, 1 },
            };
            Assert.AreEqual(RunSkillCatalog.MaxPassives, owned.Count);
            for (int seed = 0; seed < 200; seed++)
                foreach (SkillId id in RunSkillCatalog.Roll(owned, new System.Random(seed)))
                    Assert.IsTrue(RunSkillCatalog.Get(id).IsWeapon || owned.ContainsKey(id), id + " is a new passive");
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
        public void RunCap_FollowsLabLevel()
        {
            Assert.AreEqual(0, RunSkillCatalog.RunCap(SkillId.Missile, 0));
            Assert.AreEqual(3, RunSkillCatalog.RunCap(SkillId.Missile, 1));
            Assert.AreEqual(5, RunSkillCatalog.RunCap(SkillId.Missile, RunSkillCatalog.MaxLabLevel));
            Assert.AreEqual(1, RunSkillCatalog.RunCap(SkillId.Attack, 1));
        }

        [Test]
        public void Roll_SkipsLockedAndCappedSkills()
        {
            var owned = new Dictionary<SkillId, int> { { SkillId.Drone, 3 } };
            for (int seed = 0; seed < 200; seed++)
            {
                var picks = RunSkillCatalog.Roll(owned, new System.Random(seed), null,
                    id => RunSkillCatalog.RunCap(id, RunSkillCatalog.DefaultLabLevel(id)));
                foreach (SkillId id in picks)
                {
                    Assert.IsTrue(RunSkillCatalog.Get(id).StartsUnlocked, id + " is locked");
                    Assert.AreNotEqual(SkillId.Drone, id, "Drone is at its lab cap");
                }
            }
        }

        [Test]
        public void ExpToNext_GrowsWithLevel()
        {
            Assert.Greater(RunSkillCatalog.ExpToNext(5, 200), RunSkillCatalog.ExpToNext(1, 200));
            Assert.GreaterOrEqual(RunSkillCatalog.ExpToNext(1, 0), 3);
            // Màn ngắn (~33 quái): lần chọn đầu không bật sau 3 kill.
            Assert.GreaterOrEqual(RunSkillCatalog.ExpToNext(1, 33), 5);
        }
    }
}
