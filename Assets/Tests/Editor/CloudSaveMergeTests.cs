using System;
using System.Collections.Generic;
using GalaxyStrike.Save;
using NUnit.Framework;
using UnityEngine;

namespace GalaxyStrike.Tests
{
    /// <summary>
    /// Test EditMode cho cloud save: luật chọn bản (<see cref="CloudSaveMerge"/>), gộp giao dịch IAP,
    /// mã hóa blob cloud và áp bản cloud vào <see cref="SaveManager"/>.
    /// Dùng tiền tố PlayerPrefs riêng như <see cref="SaveManagerTests"/> để không đụng save thật.
    /// </summary>
    public sealed class CloudSaveMergeTests
    {
        private const string Prefix = "GalaxyStrike.CloudTests.";
        private const string SaveKey = "GalaxyStrike_SaveV2";

        private static readonly DateTime Start = new DateTime(2026, 11, 25, 10, 0, 0, DateTimeKind.Utc);

        private readonly List<GameObject> createdObjects = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            SaveManager.KeyPrefix = Prefix;
            SaveManager.ClockOverride = () => Start;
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

        private SaveManager CreateManager()
        {
            var go = new GameObject("SaveManager (cloud test)") { hideFlags = HideFlags.HideAndDontSave };
            createdObjects.Add(go);
            return go.AddComponent<SaveManager>();
        }

        private static void DeleteTestKeys()
        {
            PlayerPrefs.DeleteKey(Prefix + SaveKey);
            PlayerPrefs.DeleteKey(Prefix + "GalaxyStrike_MigratedV2");
            PlayerPrefs.Save();
        }

        private static SaveData Save(int xp, int level = 0, int kills = 0, long savedAt = 0)
        {
            return new SaveData
            {
                experience = xp,
                highestLevel = level,
                totalKills = kills,
                lastSavedUnixTime = savedAt
            };
        }

        // =====================================================================
        // CHỌN BẢN
        // =====================================================================

        [Test]
        public void Choose_NoCloudSave_KeepsLocal()
        {
            Assert.AreEqual(CloudSaveChoice.KeepLocal, CloudSaveMerge.Choose(Save(100), null));
        }

        [Test]
        public void Choose_FreshInstallAgainstProgressedCloud_UsesCloud()
        {
            // Máy mới cài: save trống nhưng vừa ghi nên lastSaved mới hơn cloud.
            SaveData fresh = Save(0, savedAt: 2000);
            SaveData cloud = Save(1500, level: 8, kills: 400, savedAt: 1000);
            Assert.AreEqual(CloudSaveChoice.UseCloud, CloudSaveMerge.Choose(fresh, cloud));
        }

        [Test]
        public void Choose_LocalAhead_KeepsLocal()
        {
            Assert.AreEqual(CloudSaveChoice.KeepLocal, CloudSaveMerge.Choose(Save(900, 5), Save(400, 7)));
        }

        [Test]
        public void Choose_TiesFallThroughToLevelKillsThenTime()
        {
            Assert.AreEqual(CloudSaveChoice.UseCloud, CloudSaveMerge.Choose(Save(500, 3), Save(500, 4)));
            Assert.AreEqual(CloudSaveChoice.UseCloud, CloudSaveMerge.Choose(Save(500, 4, 10), Save(500, 4, 11)));
            Assert.AreEqual(CloudSaveChoice.UseCloud, CloudSaveMerge.Choose(Save(500, 4, 11, 10), Save(500, 4, 11, 20)));
        }

        [Test]
        public void Choose_ExactTie_KeepsLocal()
        {
            Assert.AreEqual(CloudSaveChoice.KeepLocal, CloudSaveMerge.Choose(Save(500, 4, 11, 20), Save(500, 4, 11, 20)));
        }

        // =====================================================================
        // GỘP IAP
        // =====================================================================

        [Test]
        public void MergeProcessedTransactions_UnionsWithoutDuplicates()
        {
            SaveData target = Save(0);
            target.processedIapTransactions = new List<string> { "GPA.1", "GPA.2" };
            SaveData other = Save(0);
            other.processedIapTransactions = new List<string> { "GPA.2", "GPA.3", "" };

            CloudSaveMerge.MergeProcessedTransactions(target, other);

            CollectionAssert.AreEquivalent(new[] { "GPA.1", "GPA.2", "GPA.3" }, target.processedIapTransactions);
        }

        // =====================================================================
        // BLOB + ÁP BẢN CLOUD
        // =====================================================================

        [Test]
        public void CloudBlob_RoundTripsThroughDecode()
        {
            SaveManager save = CreateManager();
            save.AddCoins(1234);

            Assert.IsTrue(SaveManager.TryDecodeCloudBlob(save.ExportCloudBlob(), out SaveData decoded));
            Assert.AreEqual(save.Coins, decoded.coins);
        }

        [Test]
        public void CloudBlob_TamperedOrEmpty_IsRejected()
        {
            string blob = CreateManager().ExportCloudBlob();
            string tampered = blob.Substring(0, blob.Length - 4) + "AAAA";

            Assert.IsFalse(SaveManager.TryDecodeCloudBlob(tampered, out _));
            Assert.IsFalse(SaveManager.TryDecodeCloudBlob(string.Empty, out _));
            Assert.IsFalse(SaveManager.TryDecodeCloudBlob("{\"coins\":999999}", out _));
        }

        [Test]
        public void TryApplyCloudSave_ReplacesDataPersistsAndKeepsLocalIapIds()
        {
            SaveManager save = CreateManager();
            Assert.IsTrue(save.TryApplyIapPurchase("GPA.LOCAL", 0, 100, 0));

            SaveData cloud = Save(2000, level: 9);
            cloud.coins = 7777;
            cloud.processedIapTransactions = new List<string> { "GPA.CLOUD" };

            Assert.IsTrue(save.TryApplyCloudSave(cloud));

            Assert.AreEqual(7777, save.Coins);
            Assert.AreEqual(9, save.HighestLevel);
            Assert.IsTrue(save.IsIapTransactionProcessed("GPA.LOCAL"), "local order must not be re-granted");
            Assert.IsTrue(save.IsIapTransactionProcessed("GPA.CLOUD"));

            // Mở lại game: bản cloud đã được ghi xuống máy.
            SaveManager reopened = CreateManager();
            Assert.AreEqual(7777, reopened.Coins);
        }
    }
}
