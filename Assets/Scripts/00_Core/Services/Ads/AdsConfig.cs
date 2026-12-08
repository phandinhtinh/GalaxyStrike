using UnityEngine;

namespace GalaxyStrike.Ads
{
    /// <summary>
    /// Thông tin LevelPlay của game (dashboard: platform.ironsrc.com → Galaxy Strike).
    ///
    /// Asset nằm ở Resources/Config/AdsConfig để chỉnh trong Inspector.
    /// Thiếu asset thì <see cref="AdsService"/> dùng giá trị mặc định bên dưới.
    /// </summary>
    [CreateAssetMenu(fileName = "AdsConfig", menuName = "Galaxy Strike/Ads Config")]
    public sealed class AdsConfig : ScriptableObject
    {
        public const string ResourcePath = "Config/AdsConfig";

        [Header("--- LevelPlay (Android) ---")]
        [Tooltip("App Key của app Android trên dashboard LevelPlay")]
        public string androidAppKey = "2a050268d";

        [Tooltip("Ad Unit ID của rewarded ad dùng cho hồi sinh (Revive_Rewarded)")]
        public string androidRewardedAdUnitId = "gbgq3rp0jegq48f9";

        [Tooltip("Ad Unit ID của interstitial hiện sau Victory (tạo trên dashboard LevelPlay). Để trống = tắt.")]
        public string androidInterstitialAdUnitId = "";

        [Header("--- Interstitial sau Victory ---")]
        [Tooltip("Giây chờ (thời gian thực) sau khi bảng Victory hiện rồi mới chiếu quảng cáo")]
        [Min(0f)] public float interstitialDelayAfterVictory = 2.5f;

        [Tooltip("Khoảng cách tối thiểu (giây) giữa hai quảng cáo toàn màn hình, tính cả rewarded")]
        [Min(0f)] public float interstitialCooldownSeconds = 90f;

        [Tooltip("Chỉ chiếu interstitial từ màn này trở đi, để người chơi mới không bị làm phiền")]
        [Min(1)] public int interstitialMinLevel = 3;

        [Header("--- Debug ---")]
        [Tooltip("Mở LevelPlay Test Suite sau khi khởi tạo (chỉ trong Development Build). TẮT trước khi phát hành.")]
        public bool launchTestSuite;

        [Tooltip("Giây chờ trước khi thử tải lại rewarded ad sau khi tải lỗi")]
        [Min(5f)] public float reloadDelaySeconds = 30f;

        public string AppKey => androidAppKey;
        public string RewardedAdUnitId => androidRewardedAdUnitId;
        public string InterstitialAdUnitId => androidInterstitialAdUnitId;
    }
}
