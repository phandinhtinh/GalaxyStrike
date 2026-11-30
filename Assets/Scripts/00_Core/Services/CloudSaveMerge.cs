using System.Collections.Generic;

namespace GalaxyStrike.Save
{
    /// <summary>Bản nào thắng khi so save trên máy với save trên cloud.</summary>
    public enum CloudSaveChoice
    {
        /// <summary>Giữ bản trên máy (và đẩy nó lên cloud).</summary>
        KeepLocal,

        /// <summary>Dùng bản cloud thay cho bản trên máy.</summary>
        UseCloud
    }

    /// <summary>
    /// Luật chọn và gộp save giữa máy và cloud. Hàm thuần, không đụng Unity API, để test được.
    ///
    /// Bản có tiến độ cao hơn thắng, so lần lượt các chỉ số chỉ tăng chứ không giảm:
    /// XP tài khoản → màn cao nhất → tổng quái đã hạ → thời điểm lưu gần nhất.
    /// Không dùng Coin/Gem để so vì đó là số tiêu được, tăng giảm liên tục.
    /// </summary>
    public static class CloudSaveMerge
    {
        public static CloudSaveChoice Choose(SaveData local, SaveData cloud)
        {
            if (cloud == null)
                return CloudSaveChoice.KeepLocal;
            if (local == null)
                return CloudSaveChoice.UseCloud;

            int cmp = local.experience.CompareTo(cloud.experience);
            if (cmp == 0)
                cmp = local.highestLevel.CompareTo(cloud.highestLevel);
            if (cmp == 0)
                cmp = local.totalKills.CompareTo(cloud.totalKills);
            if (cmp == 0)
                cmp = local.lastSavedUnixTime.CompareTo(cloud.lastSavedUnixTime);

            // Hòa hoàn toàn thì giữ bản trên máy: không cần ghi lại dữ liệu đang dùng.
            return cmp >= 0 ? CloudSaveChoice.KeepLocal : CloudSaveChoice.UseCloud;
        }

        /// <summary>Thêm vào <paramref name="target"/> các transaction IAP mà <paramref name="other"/> đã xử lý.</summary>
        public static void MergeProcessedTransactions(SaveData target, SaveData other)
        {
            if (target == null)
                return;

            if (target.processedIapTransactions == null)
                target.processedIapTransactions = new List<string>();

            if (other?.processedIapTransactions == null)
                return;

            foreach (string id in other.processedIapTransactions)
            {
                if (!string.IsNullOrEmpty(id) && !target.processedIapTransactions.Contains(id))
                    target.processedIapTransactions.Add(id);
            }
        }
    }
}
