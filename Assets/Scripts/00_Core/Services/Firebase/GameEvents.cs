using Firebase.Analytics;
using Unity.Services.LevelPlay;

namespace GalaxyStrike.Telemetry
{
    /// <summary>
    /// Các sự kiện Analytics của Galaxy Strike, gom một chỗ để tên và tham số nhất quán.
    /// Dùng tên sự kiện chuẩn của Firebase khi có (level_start, level_end, ad_impression).
    /// </summary>
    public static class GameEvents
    {
        public static void LevelStart(int level, bool challenge)
        {
            FirebaseService.LogEvent(FirebaseAnalytics.EventLevelStart,
                new Parameter(FirebaseAnalytics.ParameterLevelName, LevelName(level, challenge)),
                new Parameter(FirebaseAnalytics.ParameterLevel, level),
                new Parameter("mode", challenge ? "challenge" : "campaign"));
        }

        public static void LevelEnd(int level, bool challenge, bool success, int score, int kills, bool usedRevive)
        {
            FirebaseService.LogEvent(FirebaseAnalytics.EventLevelEnd,
                new Parameter(FirebaseAnalytics.ParameterLevelName, LevelName(level, challenge)),
                new Parameter(FirebaseAnalytics.ParameterLevel, level),
                new Parameter(FirebaseAnalytics.ParameterSuccess, success ? 1L : 0L),
                new Parameter(FirebaseAnalytics.ParameterScore, score),
                new Parameter("kills", kills),
                new Parameter("used_revive", usedRevive ? 1L : 0L),
                new Parameter("mode", challenge ? "challenge" : "campaign"));
        }

        /// <summary>method: "coins" hoặc "ad".</summary>
        public static void Revive(int level, string method, int coinCost)
        {
            FirebaseService.LogEvent("revive",
                new Parameter(FirebaseAnalytics.ParameterLevel, level),
                new Parameter("method", method),
                new Parameter("coin_cost", coinCost));
        }

        /// <summary>
        /// Doanh thu quảng cáo từng lượt hiển thị (ILRD của LevelPlay) theo sự kiện chuẩn ad_impression,
        /// để Firebase/Google Analytics tính doanh thu quảng cáo theo người chơi.
        /// </summary>
        public static void AdImpression(LevelPlayImpressionData data)
        {
            if (data == null || !data.Revenue.HasValue)
                return;

            FirebaseService.LogEvent(FirebaseAnalytics.EventAdImpression,
                new Parameter(FirebaseAnalytics.ParameterAdPlatform, "ironSource"),
                new Parameter(FirebaseAnalytics.ParameterAdSource, data.AdNetwork ?? string.Empty),
                new Parameter(FirebaseAnalytics.ParameterAdFormat, data.AdFormat ?? string.Empty),
                new Parameter(FirebaseAnalytics.ParameterAdUnitName, data.MediationAdUnitName ?? data.InstanceName ?? string.Empty),
                new Parameter(FirebaseAnalytics.ParameterCurrency, "USD"),
                new Parameter(FirebaseAnalytics.ParameterValue, data.Revenue.Value));
        }

        private static string LevelName(int level, bool challenge) => (challenge ? "challenge_" : "stage_") + level;
    }
}
