using System;
using System.Collections.Generic;
using GalaxyStrike.Data;
using GalaxyStrike.Save;
using NUnit.Framework;
using UnityEngine;

namespace GalaxyStrike.Tests
{
    /// <summary>
    /// Test EditMode cho <see cref="SaveManager"/>: năng lượng, tiền tệ, lưu/nạp, chống sửa save,
    /// tiến trình chiến dịch, IAP, quà đăng nhập và nhiệm vụ.
    ///
    /// Cô lập: mọi key PlayerPrefs dùng tiền tố riêng (<see cref="SaveManager.KeyPrefix"/>) nên
    /// không đụng save thật trong Editor; đồng hồ giả (<see cref="SaveManager.ClockOverride"/>)
    /// cho phép tua thời gian. Chạy bằng Window > General > Test Runner > EditMode.
    /// </summary>
    public sealed class SaveManagerTests
    {
        private const string Prefix = "GalaxyStrike.Tests.";
        private const string SaveKey = "GalaxyStrike_SaveV2";

        // Thứ Tư 25/11/2026 10:00 UTC (tuần bắt đầu từ thứ Hai 23/11).
        private static readonly DateTime Start = new DateTime(2026, 11, 25, 10, 0, 0, DateTimeKind.Utc);

        private readonly List<GameObject> createdObjects = new List<GameObject>();
        private DateTime now;

        [SetUp]
        public void SetUp()
        {
            SaveManager.KeyPrefix = Prefix;
            now = Start;
            SaveManager.ClockOverride = () => now;
            DeleteTestKeys();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in createdObjects)
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }
            createdObjects.Clear();

            DeleteTestKeys();
            SaveManager.KeyPrefix = string.Empty;
            SaveManager.ClockOverride = null;
        }

        /// <summary>Tạo SaveManager mới. Hai lần gọi = hai lần mở game, cùng đọc một save.</summary>
        private SaveManager CreateManager()
        {
            var go = new GameObject("SaveManager (test)") { hideFlags = HideFlags.HideAndDontSave };
            createdObjects.Add(go);
            return go.AddComponent<SaveManager>();
        }

        private static void DeleteTestKeys()
        {
            PlayerPrefs.DeleteKey(Prefix + SaveKey);
            PlayerPrefs.DeleteKey(Prefix + "GalaxyStrike_MigratedV2");
            PlayerPrefs.DeleteKey(Prefix + "GalaxyStrike_Coins");
            PlayerPrefs.DeleteKey(Prefix + "SelectedShipIndex");
            PlayerPrefs.DeleteKey(Prefix + LevelManager.LegacyStageKey);
            for (int i = 0; i < 8; i++)
                PlayerPrefs.DeleteKey(Prefix + "Ship_Unlocked_" + i);
            PlayerPrefs.Save();
        }

        // =====================================================================
        // SAVE MỚI
        // =====================================================================

        [Test]
        public void NewSave_StartsWithDefaults()
        {
            SaveManager save = CreateManager();

            Assert.AreEqual(500, save.Coins);
            Assert.AreEqual(20, save.Gems);
            Assert.AreEqual(save.MaxEnergy, save.Energy);
            Assert.IsTrue(save.Data.HasShip(0));
            Assert.AreEqual(0, save.SelectedShipIndex);
            Assert.AreEqual(1, save.CampaignStage);
            Assert.AreEqual(0, save.HighestLevel);
        }

        // =====================================================================
        // NĂNG LƯỢNG
        // =====================================================================

        [Test]
        public void TryConsumeEnergy_DeductsCostPerRun()
        {
            SaveManager save = CreateManager();

            Assert.IsTrue(save.TryConsumeEnergy());

            Assert.AreEqual(save.MaxEnergy - save.EnergyCostPerRun, save.Energy);
        }

        [Test]
        public void TryConsumeEnergy_FailsWhenNotEnough_AndKeepsBalance()
        {
            SaveManager save = CreateManager();
            int runs = save.MaxEnergy / save.EnergyCostPerRun;
            for (int i = 0; i < runs; i++)
                Assert.IsTrue(save.TryConsumeEnergy(), "run " + i);

            int before = save.Energy;
            Assert.IsFalse(save.TryConsumeEnergy());
            Assert.AreEqual(before, save.Energy);
            Assert.GreaterOrEqual(save.Energy, 0);
        }

        [Test]
        public void EnergyRefill_AddsOnePerInterval_AndKeepsRemainder()
        {
            SaveManager save = CreateManager();
            save.TryConsumeEnergy();
            int afterRun = save.Energy;
            int interval = save.EnergyRefillMinutes;

            now = Start.AddMinutes(interval * 2 + 1);
            save.ApplyEnergyRefill();

            Assert.AreEqual(afterRun + 2, save.Energy);
            // Một phút đã trôi trong nhịp thứ ba -> còn (interval - 1) phút.
            Assert.AreEqual((interval - 1) * 60, save.SecondsUntilNextEnergy());
        }

        [Test]
        public void EnergyRefill_IsCappedAtMax()
        {
            SaveManager save = CreateManager();
            save.TryConsumeEnergy();

            now = Start.AddDays(2);
            save.ApplyEnergyRefill();

            Assert.AreEqual(save.MaxEnergy, save.Energy);
            Assert.AreEqual(0, save.SecondsUntilNextEnergy());
        }

        [Test]
        public void EnergyRefill_CountsTimeWhileGameWasClosed()
        {
            SaveManager first = CreateManager();
            first.TryConsumeEnergy();
            int afterRun = first.Energy;

            now = Start.AddMinutes(first.EnergyRefillMinutes);
            SaveManager reopened = CreateManager();

            Assert.AreEqual(afterRun + 1, reopened.Energy);
        }

        // =====================================================================
        // TIỀN TỆ
        // =====================================================================

        [Test]
        public void TrySpendCurrency_FailsWithoutChangingBalance()
        {
            SaveManager save = CreateManager();

            Assert.IsFalse(save.TrySpendCurrency(CurrencyType.Gold, save.Coins + 1));
            Assert.IsFalse(save.TrySpendCurrency(CurrencyType.Gem, save.Gems + 1));

            Assert.AreEqual(500, save.Coins);
            Assert.AreEqual(20, save.Gems);
        }

        [Test]
        public void TrySpendCurrency_DeductsFromMatchingCurrency()
        {
            SaveManager save = CreateManager();

            Assert.IsTrue(save.TrySpendCurrency(CurrencyType.Gold, 200));
            Assert.IsTrue(save.TrySpendCurrency(CurrencyType.Gem, 5));

            Assert.AreEqual(300, save.Coins);
            Assert.AreEqual(15, save.Gems);
        }

        [Test]
        public void AddCoins_NeverGoesBelowZero()
        {
            SaveManager save = CreateManager();

            save.AddCoins(-10000);

            Assert.AreEqual(0, save.Coins);
        }

        // =====================================================================
        // LƯU / NẠP / CHỐNG SỬA
        // =====================================================================

        [Test]
        public void Data_SurvivesReopeningTheGame()
        {
            SaveManager first = CreateManager();
            first.AddCoins(250);
            first.AddGems(7);
            first.ReportLevelCleared(3);

            SaveManager reopened = CreateManager();

            Assert.AreEqual(750, reopened.Coins);
            Assert.AreEqual(27, reopened.Gems);
            Assert.AreEqual(3, reopened.HighestLevel);
        }

        [Test]
        public void TamperedSave_IsRejected_AndANewSaveIsCreated()
        {
            SaveManager first = CreateManager();
            first.AddCoins(99999);

            // Định dạng: tag.body.signature -> đổi một ký tự trong body làm chữ ký sai.
            string stored = PlayerPrefs.GetString(Prefix + SaveKey);
            string[] parts = stored.Split('.');
            Assert.AreEqual(3, parts.Length, "unexpected save format");
            char[] body = parts[1].ToCharArray();
            body[body.Length / 2] = body[body.Length / 2] == 'A' ? 'B' : 'A';
            PlayerPrefs.SetString(Prefix + SaveKey, parts[0] + "." + new string(body) + "." + parts[2]);

            SaveManager reopened = CreateManager();

            Assert.AreEqual(500, reopened.Coins);
        }

        [Test]
        public void SaveIsWrittenUnderTestPrefix_NotTheRealKey()
        {
            string realSaveBefore = PlayerPrefs.GetString(SaveKey, string.Empty);

            SaveManager save = CreateManager();
            save.AddCoins(1);

            Assert.IsTrue(PlayerPrefs.HasKey(Prefix + SaveKey));
            Assert.AreEqual(realSaveBefore, PlayerPrefs.GetString(SaveKey, string.Empty));
        }

        // =====================================================================
        // TIẾN TRÌNH CHIẾN DỊCH / THÀNH TÍCH
        // =====================================================================

        [Test]
        public void SaveCampaignStage_NeverMovesBackwards()
        {
            SaveManager save = CreateManager();

            save.SaveCampaignStage(12);
            save.SaveCampaignStage(3);

            Assert.AreEqual(12, save.CampaignStage);
        }

        [Test]
        public void ReportLevelCleared_KeepsHighest()
        {
            SaveManager save = CreateManager();

            save.ReportLevelCleared(8);
            save.ReportLevelCleared(2);

            Assert.AreEqual(8, save.HighestLevel);
        }

        [Test]
        public void ReportScore_KeepsBest()
        {
            SaveManager save = CreateManager();

            save.ReportScore(4200);
            save.ReportScore(1000);

            Assert.AreEqual(4200, save.BestScore);
        }

        // =====================================================================
        // IAP
        // =====================================================================

        [Test]
        public void IapPurchase_IsGrantedOncePerTransaction()
        {
            SaveManager save = CreateManager();

            Assert.IsTrue(save.TryApplyIapPurchase("GPA.1234", 0, 650, 0));
            Assert.IsFalse(save.TryApplyIapPurchase("GPA.1234", 0, 650, 0), "re-delivered order");

            Assert.AreEqual(20 + 650, save.Gems);
            Assert.IsTrue(save.IsIapTransactionProcessed("GPA.1234"));
        }

        [Test]
        public void IapPurchase_IsRememberedAfterReopening()
        {
            CreateManager().TryApplyIapPurchase("GPA.5678", 2500, 0, 0);

            SaveManager reopened = CreateManager();

            Assert.IsFalse(reopened.TryApplyIapPurchase("GPA.5678", 2500, 0, 0));
            Assert.AreEqual(500 + 2500, reopened.Coins);
        }

        [Test]
        public void IapPurchase_WithoutTransactionId_IsRejected()
        {
            SaveManager save = CreateManager();

            Assert.IsFalse(save.TryApplyIapPurchase(null, 1000, 0, 0));
            Assert.IsFalse(save.TryApplyIapPurchase(string.Empty, 1000, 0, 0));
            Assert.AreEqual(500, save.Coins);
        }

        // =====================================================================
        // QUÀ ĐĂNG NHẬP
        // =====================================================================

        [Test]
        public void DailyLogin_CanBeClaimedOncePerUtcDay()
        {
            SaveManager save = CreateManager();

            Assert.IsTrue(save.TryClaimDailyLoginReward());
            Assert.IsFalse(save.TryClaimDailyLoginReward());
            Assert.AreEqual(500 + SaveManager.DailyLoginCoins, save.Coins);

            now = Start.Date.AddDays(1).AddMinutes(1);
            Assert.IsFalse(save.IsDailyLoginRewardClaimed);
            Assert.IsTrue(save.TryClaimDailyLoginReward());
            Assert.AreEqual(500 + DailyLoginRewards.Days[0].Coins + DailyLoginRewards.Days[1].Coins, save.Coins);
        }

        [Test]
        public void DailyLogin_ConsecutiveDaysAdvanceThroughSevenDayCycle()
        {
            SaveManager save = CreateManager();
            int expectedCoins = 500, expectedGems = 20;

            for (int day = 0; day < DailyLoginRewards.Count; day++)
            {
                now = Start.Date.AddDays(day).AddHours(9);
                Assert.AreEqual(day, save.DailyLoginDayIndex);
                Assert.AreEqual(day, save.DailyLoginDaysClaimed);
                Assert.IsTrue(save.TryClaimDailyLoginReward());
                Assert.AreEqual(day + 1, save.DailyLoginDaysClaimed);
                expectedCoins += DailyLoginRewards.Days[day].Coins;
                expectedGems += DailyLoginRewards.Days[day].Gems;
            }

            Assert.AreEqual(expectedCoins, save.Coins);
            Assert.AreEqual(expectedGems, save.Gems);

            // Xong ngày 7 -> hôm sau bắt đầu lại từ ngày 1.
            now = Start.Date.AddDays(DailyLoginRewards.Count).AddHours(9);
            Assert.AreEqual(0, save.DailyLoginDayIndex);
            Assert.AreEqual(0, save.DailyLoginDaysClaimed);
        }

        [Test]
        public void DailyLogin_MissingADayResetsToDayOne()
        {
            SaveManager save = CreateManager();
            Assert.IsTrue(save.TryClaimDailyLoginReward());
            now = Start.Date.AddDays(1).AddHours(9);
            Assert.IsTrue(save.TryClaimDailyLoginReward());
            Assert.AreEqual(1, save.DailyLoginDayIndex);

            // Bỏ lỡ một ngày.
            now = Start.Date.AddDays(3).AddHours(9);
            Assert.AreEqual(0, save.DailyLoginDayIndex);

            int coins = save.Coins;
            Assert.IsTrue(save.TryClaimDailyLoginReward());
            Assert.AreEqual(coins + DailyLoginRewards.Days[0].Coins, save.Coins);
        }

        // =====================================================================
        // SAO TỪNG MÀN
        // =====================================================================

        [Test]
        public void CampaignStars_KeepsBestResultPerStage()
        {
            SaveManager save = CreateManager();
            Assert.AreEqual(0, save.GetCampaignStars(3));

            Assert.IsTrue(save.RecordCampaignStars(3, 2));
            Assert.AreEqual(2, save.GetCampaignStars(3));
            Assert.AreEqual(0, save.GetCampaignStars(1));
            Assert.AreEqual(0, save.GetCampaignStars(2));

            // Chơi lại được ít sao hơn không làm mất kỷ lục.
            Assert.IsFalse(save.RecordCampaignStars(3, 1));
            Assert.AreEqual(2, save.GetCampaignStars(3));

            Assert.IsTrue(save.RecordCampaignStars(3, 5)); // bị giới hạn ở 3
            Assert.AreEqual(SaveManager.MaxStageStars, save.GetCampaignStars(3));

            Assert.IsTrue(save.RecordCampaignStars(1, 1));
            Assert.AreEqual(4, save.TotalCampaignStars);
        }

        [Test]
        public void CampaignStars_SurviveReopeningAndRejectInvalidStage()
        {
            SaveManager save = CreateManager();
            Assert.IsFalse(save.RecordCampaignStars(0, 3));
            Assert.IsTrue(save.RecordCampaignStars(12, 3));

            SaveManager reopened = CreateManager();
            Assert.AreEqual(3, reopened.GetCampaignStars(12));
            Assert.AreEqual(0, reopened.GetCampaignStars(51));
        }

        // =====================================================================
        // SỰ KIỆN OnDataChanged
        // =====================================================================

        private sealed class DataListener : MonoBehaviour
        {
            public int calls;
            public void Handle() => calls++;
        }

        [Test]
        public void NotifyChanged_SkipsAndRemovesDestroyedListeners()
        {
            SaveManager save = CreateManager();
            var go = new GameObject("listener (test)") { hideFlags = HideFlags.HideAndDontSave };
            DataListener listener = go.AddComponent<DataListener>();
            save.OnDataChanged += listener.Handle;
            UnityEngine.Object.DestroyImmediate(go);

            // Trước đây handler của UI đã huỷ ném MissingReferenceException ngay trong AddCoins.
            Assert.DoesNotThrow(() => save.AddCoins(10));
            Assert.AreEqual(510, save.Coins);
        }

        [Test]
        public void NotifyChanged_OneFailingListenerDoesNotBreakOthersOrTheCaller()
        {
            SaveManager save = CreateManager();
            int calls = 0;
            save.OnDataChanged += () => throw new InvalidOperationException("listener boom");
            save.OnDataChanged += () => calls++;

            UnityEngine.TestTools.LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("listener boom"));
            Assert.DoesNotThrow(() => save.AddCoins(10));
            Assert.AreEqual(1, calls);
            Assert.AreEqual(510, save.Coins);
        }

        [Test]
        public void BattlePass_TierGrantsGemsAndCapsEnergy()
        {
            SaveManager save = CreateManager();
            save.AddExperience(BattlePassRewards.Tiers[BattlePassRewards.Tiers.Count - 1].RequiredExperience);

            int gemTier = -1, energyTier = -1;
            for (int i = 0; i < BattlePassRewards.Tiers.Count; i++)
            {
                if (gemTier < 0 && BattlePassRewards.Tiers[i].Gems > 0) gemTier = i;
                if (energyTier < 0 && BattlePassRewards.Tiers[i].Energy > 0) energyTier = i;
            }
            Assert.GreaterOrEqual(gemTier, 0);
            Assert.GreaterOrEqual(energyTier, 0);

            int gems = save.Gems;
            Assert.IsTrue(save.TryClaimBattlePassTier(gemTier));
            Assert.AreEqual(gems + BattlePassRewards.Tiers[gemTier].Gems, save.Gems);
            Assert.IsFalse(save.TryClaimBattlePassTier(gemTier));

            // Năng lượng đang đầy -> không vượt quá tối đa.
            Assert.IsTrue(save.TryClaimBattlePassTier(energyTier));
            Assert.AreEqual(save.MaxEnergy, save.Energy);
            Assert.IsTrue(save.IsBattlePassTierClaimed(energyTier));
        }

        [Test]
        public void BattlePass_NewSeasonResetsSeasonXpAndClaims()
        {
            SaveManager save = CreateManager();
            int season = save.BattlePassSeason;
            save.AddExperience(300);
            Assert.AreEqual(300, save.BattlePassXp);
            Assert.IsTrue(save.TryClaimBattlePassTier(0));

            // Sang mùa sau: XP mùa và mốc đã nhận về 0, tổng XP tài khoản giữ nguyên.
            now = BattlePassRewards.SeasonEnd(season).AddHours(1);
            Assert.AreEqual(season + 1, save.BattlePassSeason);
            Assert.AreEqual(0, save.BattlePassXp);
            Assert.IsFalse(save.IsBattlePassTierClaimed(0));
            Assert.AreEqual(300, save.Experience);

            save.AddExperience(120);
            Assert.AreEqual(120, save.BattlePassXp);
            Assert.IsTrue(save.TryClaimBattlePassTier(0));
            Assert.IsFalse(save.TryClaimBattlePassTier(1)); // cần 250 XP mùa
        }

        [Test]
        public void BattlePass_SeasonSurvivesReopeningAndIgnoresClockGoingBack()
        {
            SaveManager save = CreateManager();
            int season = save.BattlePassSeason;
            now = BattlePassRewards.SeasonEnd(season).AddHours(1);
            save.AddExperience(500);
            Assert.AreEqual(season + 1, save.BattlePassSeason);

            SaveManager reopened = CreateManager();
            Assert.AreEqual(500, reopened.BattlePassXp);

            // Đồng hồ máy bị lùi về mùa trước: không reset oan.
            now = Start;
            Assert.AreEqual(season + 1, reopened.BattlePassSeason);
            Assert.AreEqual(500, reopened.BattlePassXp);
        }

        [Test]
        public void BattlePass_SeasonEndsAfterTwentyEightDays()
        {
            DateTime start = BattlePassRewards.SeasonEpoch;
            Assert.AreEqual(1, BattlePassRewards.SeasonAt(start.AddDays(27.9)));
            Assert.AreEqual(2, BattlePassRewards.SeasonAt(start.AddDays(28)));
            Assert.AreEqual(start.AddDays(56), BattlePassRewards.SeasonEnd(2));
        }

        [Test]
        public void BattlePass_LockedTierCannotBeClaimed()
        {
            SaveManager save = CreateManager();
            int last = BattlePassRewards.Tiers.Count - 1;
            Assert.IsFalse(save.TryClaimBattlePassTier(last));
            Assert.IsFalse(save.IsBattlePassTierClaimed(last));
        }

        [Test]
        public void DailyLogin_StreakSurvivesReopeningTheGame()
        {
            CreateManager().TryClaimDailyLoginReward();
            now = Start.Date.AddDays(1).AddHours(9);

            SaveManager reopened = CreateManager();
            Assert.AreEqual(1, reopened.DailyLoginDayIndex);
        }

        // =====================================================================
        // NHIỆM VỤ
        // =====================================================================

        private static TaskDefinition Find(IReadOnlyList<TaskDefinition> tasks, string id)
        {
            foreach (TaskDefinition task in tasks)
            {
                if (task.id == id)
                    return task;
            }
            Assert.Fail("task not found: " + id);
            return null;
        }

        [Test]
        public void TaskMetric_CountsTowardsDailyWeeklyAndLifetime()
        {
            SaveManager save = CreateManager();
            TaskDefinition daily = Find(TaskCatalog.Daily, "daily_battles_3");
            TaskDefinition weekly = Find(TaskCatalog.Weekly, "weekly_battles_20");
            TaskDefinition lifetime = Find(TaskCatalog.Achievements, "ach_battles_10");

            save.RecordTaskMetric(TaskMetric.BattlesPlayed, 2);

            Assert.AreEqual(2, save.GetTaskProgress(daily));
            Assert.AreEqual(2, save.GetTaskProgress(weekly));
            Assert.AreEqual(2, save.GetTaskProgress(lifetime));
        }

        [Test]
        public void DailyTasks_ResetNextDay_WeeklyKeepsUntilMonday()
        {
            SaveManager save = CreateManager();
            TaskDefinition daily = Find(TaskCatalog.Daily, "daily_kills_50");
            TaskDefinition weekly = Find(TaskCatalog.Weekly, "weekly_kills_500");
            save.RecordTaskMetric(TaskMetric.EnemiesDestroyed, 40);

            now = new DateTime(2026, 11, 29, 23, 0, 0, DateTimeKind.Utc); // Chủ nhật, cùng tuần
            Assert.AreEqual(0, save.GetTaskProgress(daily));
            Assert.AreEqual(40, save.GetTaskProgress(weekly));

            now = new DateTime(2026, 11, 30, 0, 30, 0, DateTimeKind.Utc); // Thứ Hai, tuần mới
            Assert.AreEqual(0, save.GetTaskProgress(weekly));
        }

        [Test]
        public void TryClaimTask_RequiresCompletion_AndGrantsOnce()
        {
            SaveManager save = CreateManager();
            TaskDefinition task = Find(TaskCatalog.Daily, "daily_battles_3");

            save.RecordTaskMetric(TaskMetric.BattlesPlayed, 2);
            Assert.IsFalse(save.TryClaimTask(task), "not complete yet");

            save.RecordTaskMetric(TaskMetric.BattlesPlayed);
            Assert.IsTrue(save.TryClaimTask(task));
            Assert.IsFalse(save.TryClaimTask(task), "already claimed");

            Assert.AreEqual(500 + task.rewardOne.amount, save.Coins);
            Assert.AreEqual(20 + task.rewardTwo.amount, save.Gems);
            Assert.IsTrue(save.IsTaskClaimed(task));
        }

        [Test]
        public void ClaimedDailyTask_BecomesAvailableAgainNextDay()
        {
            SaveManager save = CreateManager();
            TaskDefinition task = Find(TaskCatalog.Daily, "daily_stages_1");
            save.RecordTaskMetric(TaskMetric.StagesCleared);
            Assert.IsTrue(save.TryClaimTask(task));

            now = Start.AddDays(1);
            Assert.IsFalse(save.IsTaskClaimed(task));
            Assert.IsFalse(save.IsTaskComplete(task));

            save.RecordTaskMetric(TaskMetric.StagesCleared);
            Assert.IsTrue(save.TryClaimTask(task));
        }

        [Test]
        public void Achievement_ClaimedOnce_EvenAfterReset()
        {
            SaveManager save = CreateManager();
            TaskDefinition task = Find(TaskCatalog.Achievements, "ach_battles_10");
            save.RecordTaskMetric(TaskMetric.BattlesPlayed, 10);
            Assert.IsTrue(save.TryClaimTask(task));

            now = Start.AddDays(14);
            Assert.IsTrue(save.IsTaskClaimed(task));
            Assert.IsFalse(save.TryClaimTask(task));
        }

        [Test]
        public void LoginDay_IsCountedOncePerDay()
        {
            SaveManager save = CreateManager();
            TaskDefinition weekly = Find(TaskCatalog.Weekly, "weekly_login_5");

            save.RecordLoginIfNewDay();
            save.RecordLoginIfNewDay();
            Assert.AreEqual(1, save.GetTaskProgress(weekly));

            now = Start.AddDays(1);
            save.RecordLoginIfNewDay();
            Assert.AreEqual(2, save.GetTaskProgress(weekly));
        }

        [Test]
        public void TaskProgress_IsSavedAcrossSessions()
        {
            TaskDefinition task = Find(TaskCatalog.Weekly, "weekly_powerups_30");
            SaveManager first = CreateManager();
            first.RecordTaskMetric(TaskMetric.PowerUpsUsed, 7);
            first.FlushProgress();

            SaveManager reopened = CreateManager();

            Assert.AreEqual(7, reopened.GetTaskProgress(task));
        }

        [Test]
        public void HighestStageAchievement_ReadsCampaignProgress()
        {
            SaveManager save = CreateManager();
            TaskDefinition task = Find(TaskCatalog.Achievements, "ach_stage_10");

            save.ReportLevelCleared(10);

            Assert.IsTrue(save.IsTaskComplete(task));
        }

        // =====================================================================
        // LOOT BOX
        // =====================================================================

        [Test]
        public void LootBox_Roll_CoversWholeRange()
        {
            for (int box = 0; box < LootBoxCatalog.Boxes.Count; box++)
            {
                var rewards = LootBoxCatalog.Boxes[box].Rewards;
                Assert.AreEqual(rewards[0].Coins, LootBoxCatalog.Roll(box, 0f).Coins);
                Assert.AreEqual(rewards[rewards.Count - 1].Coins, LootBoxCatalog.Roll(box, 0.9999f).Coins);
                Assert.AreEqual(rewards[rewards.Count - 1].Coins, LootBoxCatalog.Roll(box, 1f).Coins);
            }
        }

        [Test]
        public void LootBox_FreeOpen_ThenCooldown_ThenFreeAgain()
        {
            SaveManager save = CreateManager();
            int coins = save.Coins;

            Assert.IsTrue(save.TryOpenLootBox(0, true, 0f, out LootBoxCatalog.Reward reward));
            Assert.AreEqual(coins + reward.Coins, save.Coins);
            Assert.Greater(save.LootBoxFreeSecondsLeft, 0);
            Assert.IsFalse(save.TryOpenLootBox(0, true, 0f, out _));

            now = now.AddHours(LootBoxCatalog.FreeCooldownHours);
            Assert.AreEqual(0, save.LootBoxFreeSecondsLeft);
            Assert.IsTrue(save.TryOpenLootBox(0, true, 0f, out _));
        }

        [Test]
        public void LootBox_Paid_ChargesPriceAndPersists()
        {
            SaveManager save = CreateManager();
            save.AddGems(100);
            int gems = save.Gems;
            int coins = save.Coins;
            LootBoxCatalog.Box box = LootBoxCatalog.Boxes[1];

            Assert.IsFalse(save.TryOpenLootBox(1, true, 0f, out _), "chỉ Supply Crate có lượt miễn phí");
            Assert.IsTrue(save.TryOpenLootBox(1, false, 0f, out LootBoxCatalog.Reward reward));
            Assert.AreEqual(gems - box.Price + reward.Gems, save.Gems);
            Assert.AreEqual(coins + reward.Coins, save.Coins);

            SaveManager reloaded = CreateManager();
            Assert.AreEqual(save.Gems, reloaded.Gems);
            Assert.AreEqual(save.Coins, reloaded.Coins);
        }

        [Test]
        public void LootBox_NotEnoughCurrency_ChangesNothing()
        {
            SaveManager save = CreateManager();
            save.AddGems(-save.Gems);
            int coins = save.Coins;

            Assert.IsFalse(save.TryOpenLootBox(2, false, 0.5f, out _));
            Assert.AreEqual(0, save.Gems);
            Assert.AreEqual(coins, save.Coins);
        }

        // =====================================================================
        // SKILL LAB
        // =====================================================================

        [Test]
        public void SkillLab_DefaultsUnlockAndUpgradeCostsCoins()
        {
            SaveManager save = CreateManager();
            Assert.AreEqual(1, save.GetSkillLabLevel(RunSkillCatalog.Id.Drone));
            Assert.AreEqual(0, save.GetSkillLabLevel(RunSkillCatalog.Id.Lightning));

            save.Data.coins = RunSkillCatalog.LabCost(0) + 10;
            Assert.IsTrue(save.TryUpgradeSkillLab(RunSkillCatalog.Id.Lightning));
            Assert.AreEqual(1, save.GetSkillLabLevel(RunSkillCatalog.Id.Lightning));
            Assert.AreEqual(10, save.Coins);
            Assert.IsFalse(save.TryUpgradeSkillLab(RunSkillCatalog.Id.Lightning), "not enough coins");

            // Mở lại game: bậc Lab được lưu.
            Assert.AreEqual(1, CreateManager().GetSkillLabLevel(RunSkillCatalog.Id.Lightning));
        }

        [Test]
        public void Pilots_NovaStartsSelected_UnlockUpgradeAndBonus()
        {
            SaveManager save = CreateManager();
            Assert.AreEqual(0, save.SelectedPilot);
            Assert.AreEqual(1, save.GetPilotLevel(0));
            Assert.AreEqual(0, save.GetPilotLevel(1));
            Assert.IsFalse(save.SelectPilot(1), "locked pilot can't be selected");
            Assert.AreEqual(1, save.GetLoadoutBonus().Health, "Nova Lv1 = +1 HP");

            save.Data.coins = PilotCatalog.All[1].UnlockCoins + PilotCatalog.UpgradeCost(1);
            Assert.IsTrue(save.TryUnlockPilot(1));
            Assert.AreEqual(1, save.SelectedPilot, "unlocking selects the pilot");
            Assert.IsTrue(save.TryUpgradePilot(1));
            Assert.AreEqual(0, save.Coins);
            Assert.AreEqual(12f, save.GetLoadoutBonus().ExpPercent, "Lyra Lv2 = +12% EXP");
            Assert.AreEqual(0, save.GetLoadoutBonus().Health, "only the selected pilot counts");

            save.Data.gems = PilotCatalog.All[2].UnlockGems - 1;
            Assert.IsFalse(save.TryUnlockPilot(2), "gem pilot needs gems");

            SaveManager reloaded = CreateManager();
            Assert.AreEqual(1, reloaded.SelectedPilot);
            Assert.AreEqual(2, reloaded.GetPilotLevel(1));
        }

        [Test]
        public void GoldDungeon_TicketsRunOutAndResetNextDay()
        {
            SaveManager save = CreateManager();
            for (int i = 0; i < GoldDungeonCatalog.DailyTickets; i++)
                Assert.IsTrue(save.TryUseGoldDungeonTicket());
            Assert.IsFalse(save.TryUseGoldDungeonTicket(), "out of tickets today");
            Assert.AreEqual(0, CreateManager().GoldDungeonTicketsLeft, "used tickets are saved");

            now = Start.AddDays(1);
            Assert.AreEqual(GoldDungeonCatalog.DailyTickets, save.GoldDungeonTicketsLeft);
            Assert.IsTrue(save.TryUseGoldDungeonTicket());
            Assert.AreEqual(GoldDungeonCatalog.DailyTickets - 1, save.GoldDungeonTicketsLeft);
        }

        [Test]
        public void GoldDungeon_PartialRewardScalesWithKills()
        {
            int full = GoldDungeonCatalog.Reward(10);
            Assert.AreEqual(0, GoldDungeonCatalog.PartialReward(10, 0, 40));
            Assert.AreEqual(full / 2, GoldDungeonCatalog.PartialReward(10, 20, 40));
            Assert.AreEqual(full, GoldDungeonCatalog.PartialReward(10, 99, 40), "never more than a clear");
            Assert.AreEqual(1, GoldDungeonCatalog.Stage(0, 50), "new player starts at stage 1");
        }

        // =====================================================================
        // TRANG BỊ
        // =====================================================================

        [Test]
        public void Gear_EquipUpgradeAndBonus()
        {
            SaveManager save = CreateManager();
            GearItem weapon = save.AddGear(GearCatalog.Slot.Weapon, GearCatalog.Rarity.Rare);
            Assert.IsTrue(save.EquipGear(weapon.uid));
            Assert.AreEqual(2, save.GetEquippedGearBonus().Damage);

            save.Data.coins = GearCatalog.UpgradeCost(GearCatalog.Rarity.Rare, 1);
            Assert.IsTrue(save.TryUpgradeGear(weapon.uid));
            Assert.AreEqual(2, save.FindGear(weapon.uid).level);
            Assert.AreEqual(0, save.Coins);
            Assert.IsFalse(save.TryUpgradeGear(weapon.uid), "no coins left");

            // Mở lại game: vẫn đang mặc.
            SaveManager reopened = CreateManager();
            Assert.AreEqual(weapon.uid, reopened.GetEquippedGear(GearCatalog.Slot.Weapon).uid);
        }

        [Test]
        public void Gear_MergeThreeIntoNextRarity_KeepsEquipAndHighestLevel()
        {
            SaveManager save = CreateManager();
            GearItem a = save.AddGear(GearCatalog.Slot.Armor, GearCatalog.Rarity.Common);
            GearItem b = save.AddGear(GearCatalog.Slot.Armor, GearCatalog.Rarity.Common);
            save.FindGear(b.uid).level = 7;
            Assert.IsFalse(save.TryMergeGear(a.uid, out _), "needs 3");
            save.AddGear(GearCatalog.Slot.Armor, GearCatalog.Rarity.Common);
            save.AddGear(GearCatalog.Slot.Engine, GearCatalog.Rarity.Common);
            save.EquipGear(a.uid);

            Assert.IsTrue(save.TryMergeGear(a.uid, out GearItem merged));
            Assert.AreEqual((int)GearCatalog.Rarity.Rare, merged.rarity);
            Assert.AreEqual(7, merged.level);
            Assert.AreEqual(2, save.Gear.Count, "3 armors became 1, engine untouched");
            Assert.AreEqual(merged.uid, save.GetEquippedGear(GearCatalog.Slot.Armor).uid);
        }

        [Test]
        public void LootBox_WithGearRoll_AddsOneGear()
        {
            SaveManager save = CreateManager();
            save.Data.coins = 10000;
            Assert.IsTrue(save.TryOpenLootBox(0, false, 0.5f, 0.3f, out _, out GearItem gear));
            Assert.IsNotNull(gear);
            Assert.AreEqual(1, save.Gear.Count);
            Assert.IsTrue(save.TryOpenLootBox(0, false, 0.5f, out _), "old overload gives no gear");
            Assert.AreEqual(1, save.Gear.Count);
        }

        [Test]
        public void GearRoll_ReachesEverySlot_AndNeverZeroWeightRarity()
        {
            var seen = new HashSet<GearCatalog.Slot>();
            for (int i = 0; i < 1000; i++)
            {
                GearCatalog.Roll(GearCatalog.LootBoxWeights[2], i / 1000f, out GearCatalog.Slot slot, out GearCatalog.Rarity rarity);
                seen.Add(slot);
                Assert.AreNotEqual(GearCatalog.Rarity.Common, rarity, "Nova crate has no commons");
            }
            Assert.AreEqual(GearCatalog.SlotCount, seen.Count);
        }
    }
}
