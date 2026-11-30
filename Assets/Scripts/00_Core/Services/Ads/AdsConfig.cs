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

        [Header("--- Debug ---")]
        [Tooltip("Mở LevelPlay Test Suite sau khi khởi tạo (chỉ trong Development Build). TẮT trước khi phát hành.")]
        public bool launchTestSuite;

        [Tooltip("Giây chờ trước khi thử tải lại rewarded ad sau khi tải lỗi")]
        [Min(5f)] public float reloadDelaySeconds = 30f;

        public string AppKey => androidAppKey;
        public string RewardedAdUnitId => androidRewardedAdUnitId;
    }
}
