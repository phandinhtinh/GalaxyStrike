using UnityEngine;

namespace GalaxyStrike.Ads
{
    /// <summary>
    /// Lựa chọn của người chơi về quảng cáo cá nhân hoá (GDPR consent / CCPA opt-out).
    /// Lưu trong PlayerPrefs, hỏi một lần ở lần mở game đầu tiên.
    /// </summary>
    public static class AdsConsent
    {
        private const string Key = "GalaxyStrike_AdsConsent";   // 1 = đồng ý, 0 = từ chối, không có = chưa hỏi

        public static bool HasDecision => PlayerPrefs.HasKey(Key);

        /// <summary>Người chơi đồng ý quảng cáo cá nhân hoá.</summary>
        public static bool Granted => PlayerPrefs.GetInt(Key, 0) == 1;

        public static void Set(bool granted)
        {
            PlayerPrefs.SetInt(Key, granted ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
