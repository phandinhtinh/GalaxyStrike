// Galaxy Strike - Quảng cáo có thưởng qua Unity LevelPlay (gói com.unity.services.levelplay).
//
// Luồng:
//  1. GameBootstrap tạo service này ở mọi Scene.
//  2. Chưa có lựa chọn quyền riêng tư -> AdsConsentPrompt hỏi người chơi ở HomeScene.
//     Có lựa chọn rồi -> áp GDPR/CCPA rồi mới LevelPlay.Init (LevelPlay yêu cầu thứ tự này).
//  3. Init xong -> tạo rewarded ad và tải sẵn, tải lại sau mỗi lần xem / lỗi.
//  4. GameManager gọi ShowRewarded khi người chơi bấm WATCH AD để hồi sinh.
//
// Chỉ chạy quảng cáo thật trên Android/iOS. Trong Editor, LevelPlay trả quảng cáo giả (mock)
// nếu build target đang là Android/iOS.

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Services.LevelPlay;

namespace GalaxyStrike.Ads
{
    [DefaultExecutionOrder(-110)]
    public sealed class AdsService : SingletonBehaviour<AdsService>
    {
        private AdsConfig config;
        private LevelPlayRewardedAd rewardedAd;
        private LevelPlayInterstitialAd interstitialAd;
        private bool interstitialShowing;
        private bool interstitialRetryPending;
        // Mốc thời gian thực của quảng cáo toàn màn hình gần nhất (rewarded hoặc interstitial), để giãn cách.
        private float lastFullscreenAdTime = float.NegativeInfinity;

        private bool initStarted;
        private bool initialized;
        private bool isShowing;
        private bool rewardEarned;
        private bool loadRetryPending;
        private Action<bool> pendingCallback;
#if UNITY_EDITOR
        // Quảng cáo giả của LevelPlay trong Editor đếm ngược bằng WaitForSeconds (thời gian game),
        // nên đứng yên khi bảng hồi sinh đặt timeScale = 0. Tạm chạy lại thời gian trong lúc hiện.
        private float editorTimeScaleBeforeAd = -1f;
#endif

        /// <summary>Phát khi trạng thái "có rewarded ad sẵn sàng" có thể đã thay đổi.</summary>
        public event Action OnRewardedAvailabilityChanged;

        /// <summary>Đã có rewarded ad tải xong và có thể hiện ngay.</summary>
        public bool IsRewardedReady => initialized && !isShowing && rewardedAd != null && rewardedAd.IsAdReady();

        protected override void OnSingletonAwake()
        {
            config = Resources.Load<AdsConfig>(AdsConfig.ResourcePath);
            if (config == null)
                config = ScriptableObject.CreateInstance<AdsConfig>();

            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void Start()
        {
            if (AdsConsent.HasDecision)
                Initialize();
            else
                TryShowConsentPrompt(SceneManager.GetActiveScene());
        }

        protected override void OnSingletonDestroyed()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            LevelPlay.OnInitSuccess -= HandleInitSuccess;
            LevelPlay.OnInitFailed -= HandleInitFailed;
            DestroyRewardedAd();
            DestroyInterstitialAd();
        }

        // =====================================================================
        // QUYỀN RIÊNG TƯ + KHỞI TẠO
        // =====================================================================

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!AdsConsent.HasDecision)
                TryShowConsentPrompt(scene);
        }

        /// <summary>Hỏi quyền riêng tư ở menu chính (không chen vào giữa trận).</summary>
        private void TryShowConsentPrompt(Scene scene)
        {
            if (scene.name != "HomeScene")
                return;

            AdsConsentPrompt.Show(SetConsent);
        }

        /// <summary>
        /// Lưu lựa chọn của người chơi và áp ngay. Lần đầu sẽ khởi tạo LevelPlay;
        /// về sau (đổi ý trong Settings) chỉ áp cho các lượt quảng cáo tiếp theo.
        /// </summary>
        public void SetConsent(bool granted)
        {
            AdsConsent.Set(granted);
            ApplyPrivacySettings();
            GalaxyStrike.Telemetry.FirebaseService.ApplyConsent(granted);
            Initialize();
        }

        /// <summary>GDPR: có đồng ý hay không. CCPA: không đồng ý = từ chối bán dữ liệu.</summary>
        private static void ApplyPrivacySettings()
        {
            bool granted = AdsConsent.Granted;
            LevelPlayPrivacySettings.SetGDPRConsent(granted);
            LevelPlayPrivacySettings.SetCCPA(!granted);
        }

        private void Initialize()
        {
            if (initStarted)
                return;

            if (string.IsNullOrEmpty(config.AppKey))
            {
                Debug.LogWarning("[Ads] Chưa có App Key trong AdsConfig — bỏ qua khởi tạo LevelPlay.");
                return;
            }

            initStarted = true;

            // Bắt buộc gọi TRƯỚC LevelPlay.Init.
            ApplyPrivacySettings();

            bool testSuite = config.launchTestSuite && Debug.isDebugBuild;
            if (testSuite)
                LevelPlay.SetMetaData("is_test_suite", "enable");

            LevelPlay.OnInitSuccess += HandleInitSuccess;
            LevelPlay.OnInitFailed += HandleInitFailed;

            Debug.Log("[Ads] Khởi tạo LevelPlay...");
            LevelPlay.Init(config.AppKey);
        }

        private void HandleInitSuccess(LevelPlayConfiguration configuration)
        {
            Debug.Log("[Ads] LevelPlay SDK initialized successfully");
            initialized = true;

            if (config.launchTestSuite && Debug.isDebugBuild)
                LevelPlay.LaunchTestSuite();

            CreateRewardedAd();
            LoadRewarded();
            CreateInterstitialAd();
            LoadInterstitial();
        }

        private void HandleInitFailed(LevelPlayInitError error)
        {
            Debug.LogWarning($"[Ads] LevelPlay khởi tạo thất bại ({error.ErrorCode}): {error.ErrorMessage}");
            // Cho phép thử lại ở lần mở game sau; game vẫn chạy bình thường không có quảng cáo.
            initStarted = false;
            LevelPlay.OnInitSuccess -= HandleInitSuccess;
            LevelPlay.OnInitFailed -= HandleInitFailed;
        }

        // =====================================================================
        // REWARDED AD
        // =====================================================================

        private void CreateRewardedAd()
        {
            if (rewardedAd != null || string.IsNullOrEmpty(config.RewardedAdUnitId))
                return;

            rewardedAd = new LevelPlayRewardedAd(config.RewardedAdUnitId);
            rewardedAd.OnAdLoaded += HandleAdLoaded;
            rewardedAd.OnAdLoadFailed += HandleAdLoadFailed;
            rewardedAd.OnAdDisplayed += HandleAdDisplayed;
            rewardedAd.OnAdDisplayFailed += HandleAdDisplayFailed;
            rewardedAd.OnAdRewarded += HandleAdRewarded;
            rewardedAd.OnAdClosed += HandleAdClosed;
            rewardedAd.OnAdImpressionDataReady += HandleImpressionData;
        }

        private void DestroyRewardedAd()
        {
            if (rewardedAd == null)
                return;

            rewardedAd.OnAdLoaded -= HandleAdLoaded;
            rewardedAd.OnAdLoadFailed -= HandleAdLoadFailed;
            rewardedAd.OnAdDisplayed -= HandleAdDisplayed;
            rewardedAd.OnAdDisplayFailed -= HandleAdDisplayFailed;
            rewardedAd.OnAdRewarded -= HandleAdRewarded;
            rewardedAd.OnAdClosed -= HandleAdClosed;
            rewardedAd.OnAdImpressionDataReady -= HandleImpressionData;
            rewardedAd.DestroyAd();
            rewardedAd = null;
        }

        private void LoadRewarded()
        {
            if (rewardedAd == null || isShowing)
                return;

            rewardedAd.LoadAd();
        }

        /// <summary>
        /// Hiện rewarded ad. <paramref name="onFinished"/> được gọi đúng MỘT lần sau khi quảng cáo đóng:
        /// true = người chơi đã xem đủ để nhận thưởng, false = đóng sớm / lỗi / không có quảng cáo.
        /// Trả false nếu không hiện được ngay (khi đó callback không được gọi).
        /// </summary>
        public bool ShowRewarded(Action<bool> onFinished)
        {
            if (!IsRewardedReady)
                return false;

            isShowing = true;
            rewardEarned = false;
            pendingCallback = onFinished;
            OnRewardedAvailabilityChanged?.Invoke();

            Debug.Log("[Ads] Hiện rewarded ad (hồi sinh)");
            BeginFullscreenAd();
            rewardedAd.ShowAd();
            return true;
        }

        private void HandleAdLoaded(LevelPlayAdInfo adInfo)
        {
            Debug.Log($"[Ads] Rewarded ad loaded ({adInfo.AdNetwork})");
            OnRewardedAvailabilityChanged?.Invoke();
        }

        private void HandleAdLoadFailed(LevelPlayAdError error)
        {
            Debug.LogWarning($"[Ads] Rewarded ad tải lỗi ({error.ErrorCode}): {error.ErrorMessage}");
            OnRewardedAvailabilityChanged?.Invoke();
            ScheduleReload();
        }

        private void HandleAdDisplayed(LevelPlayAdInfo adInfo)
        {
            Debug.Log("[Ads] Rewarded ad displayed");
        }

        private void HandleAdDisplayFailed(LevelPlayAdInfo adInfo, LevelPlayAdError error)
        {
            Debug.LogWarning($"[Ads] Rewarded ad không hiện được ({error.ErrorCode}): {error.ErrorMessage}");
            Finish(false);
            LoadRewarded();
        }

        private void HandleAdRewarded(LevelPlayAdInfo adInfo, LevelPlayReward reward)
        {
            Debug.Log($"[Ads] Người chơi nhận thưởng: {reward.Amount} {reward.Name}");
            rewardEarned = true;

            // Một số mạng báo thưởng SAU khi đóng quảng cáo -> chốt luôn nếu đang chờ.
            if (!isShowing && pendingCallback != null)
                Finish(true);
        }

        private void HandleAdClosed(LevelPlayAdInfo adInfo)
        {
            Debug.Log("[Ads] Rewarded ad closed");
            isShowing = false;

            if (rewardEarned)
                Finish(true);
            else
                StartCoroutine(FinishAfterLateRewardWindow());

            // Luôn giữ sẵn một quảng cáo cho lượt sau.
            LoadRewarded();
        }

        /// <summary>Chờ ngắn để bắt sự kiện thưởng đến muộn, sau đó coi như đóng sớm.</summary>
        private IEnumerator FinishAfterLateRewardWindow()
        {
            yield return new WaitForSecondsRealtime(1f);
            if (pendingCallback != null)
                Finish(rewardEarned);
        }

        private void Finish(bool rewarded)
        {
            isShowing = false;
            EndFullscreenAd();
            Action<bool> callback = pendingCallback;
            pendingCallback = null;
            OnRewardedAvailabilityChanged?.Invoke();

            if (callback == null)
                return;

            try
            {
                callback(rewarded);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private void ScheduleReload()
        {
            if (loadRetryPending || !isActiveAndEnabled)
                return;

            StartCoroutine(ReloadAfterDelay());
        }

        /// <summary>Dùng thời gian thực vì game đang dừng (timeScale = 0) khi mở bảng hồi sinh.</summary>
        private IEnumerator ReloadAfterDelay()
        {
            loadRetryPending = true;
            yield return new WaitForSecondsRealtime(config.reloadDelaySeconds);
            loadRetryPending = false;
            LoadRewarded();
        }

        // =====================================================================
        // INTERSTITIAL (sau Victory)
        // =====================================================================

        private void CreateInterstitialAd()
        {
            if (interstitialAd != null || string.IsNullOrEmpty(config.InterstitialAdUnitId))
                return;

            interstitialAd = new LevelPlayInterstitialAd(config.InterstitialAdUnitId);
            interstitialAd.OnAdLoaded += HandleInterstitialLoaded;
            interstitialAd.OnAdLoadFailed += HandleInterstitialLoadFailed;
            interstitialAd.OnAdDisplayFailed += HandleInterstitialDisplayFailed;
            interstitialAd.OnAdClosed += HandleInterstitialClosed;
            interstitialAd.OnAdImpressionDataReady += HandleImpressionData;
        }

        private void DestroyInterstitialAd()
        {
            if (interstitialAd == null)
                return;

            interstitialAd.OnAdLoaded -= HandleInterstitialLoaded;
            interstitialAd.OnAdLoadFailed -= HandleInterstitialLoadFailed;
            interstitialAd.OnAdDisplayFailed -= HandleInterstitialDisplayFailed;
            interstitialAd.OnAdClosed -= HandleInterstitialClosed;
            interstitialAd.OnAdImpressionDataReady -= HandleImpressionData;
            interstitialAd.DestroyAd();
            interstitialAd = null;
        }

        private void LoadInterstitial()
        {
            if (interstitialAd != null && !interstitialShowing)
                interstitialAd.LoadAd();
        }

        /// <summary>
        /// Chiếu interstitial sau khi thắng màn <paramref name="level"/> nếu đủ điều kiện:
        /// đã qua màn tối thiểu, đã đủ thời gian giãn cách với quảng cáo trước và đang có quảng cáo sẵn.
        /// Trả true nếu đã bắt đầu chiếu.
        /// </summary>
        public bool TryShowInterstitialAfterVictory(int level)
        {
            if (!initialized || interstitialAd == null || isShowing || interstitialShowing)
                return false;
            if (level < config.interstitialMinLevel)
                return false;
            if (Time.realtimeSinceStartup - lastFullscreenAdTime < config.interstitialCooldownSeconds)
                return false;
            if (!interstitialAd.IsAdReady())
                return false;

            Debug.Log($"[Ads] Hiện interstitial sau Victory (màn {level})");
            interstitialShowing = true;
            BeginFullscreenAd();
            interstitialAd.ShowAd();
            return true;
        }

        /// <summary>Giây chờ sau khi bảng Victory hiện rồi mới gọi <see cref="TryShowInterstitialAfterVictory"/>.</summary>
        public float InterstitialDelayAfterVictory => config.interstitialDelayAfterVictory;

        private void HandleInterstitialLoaded(LevelPlayAdInfo adInfo)
        {
            Debug.Log($"[Ads] Interstitial loaded ({adInfo.AdNetwork})");
        }

        private void HandleInterstitialLoadFailed(LevelPlayAdError error)
        {
            Debug.LogWarning($"[Ads] Interstitial tải lỗi ({error.ErrorCode}): {error.ErrorMessage}");
            if (!interstitialRetryPending && isActiveAndEnabled)
                StartCoroutine(ReloadInterstitialAfterDelay());
        }

        private IEnumerator ReloadInterstitialAfterDelay()
        {
            interstitialRetryPending = true;
            yield return new WaitForSecondsRealtime(config.reloadDelaySeconds);
            interstitialRetryPending = false;
            LoadInterstitial();
        }

        private void HandleInterstitialDisplayFailed(LevelPlayAdInfo adInfo, LevelPlayAdError error)
        {
            Debug.LogWarning($"[Ads] Interstitial không hiện được ({error.ErrorCode}): {error.ErrorMessage}");
            interstitialShowing = false;
            EndFullscreenAd();
            LoadInterstitial();
        }

        private void HandleInterstitialClosed(LevelPlayAdInfo adInfo)
        {
            Debug.Log("[Ads] Interstitial closed");
            interstitialShowing = false;
            EndFullscreenAd();
            LoadInterstitial();
        }

        // =====================================================================
        // DÙNG CHUNG CHO QUẢNG CÁO TOÀN MÀN HÌNH
        // =====================================================================

        private void BeginFullscreenAd()
        {
            lastFullscreenAdTime = Time.realtimeSinceStartup;
#if UNITY_EDITOR
            editorTimeScaleBeforeAd = Time.timeScale;
            Time.timeScale = 1f;
#endif
        }

        private void EndFullscreenAd()
        {
            // Tính giãn cách từ lúc quảng cáo đóng, không phải lúc mở.
            lastFullscreenAdTime = Time.realtimeSinceStartup;
#if UNITY_EDITOR
            if (editorTimeScaleBeforeAd >= 0f)
            {
                Time.timeScale = editorTimeScaleBeforeAd;
                editorTimeScaleBeforeAd = -1f;
            }
#endif
        }

        /// <summary>
        /// ILRD (doanh thu từng lượt hiển thị). Có thể chạy trên luồng nền: chỉ ghi log.
        /// Khi có nền tảng analytics thì chuyển dữ liệu sang đó tại đây.
        /// </summary>
        private static void HandleImpressionData(LevelPlayImpressionData impressionData)
        {
            if (impressionData == null)
                return;

            Debug.Log($"[Ads] ILRD: {impressionData.AdNetwork} / {impressionData.AdFormat} / ${impressionData.Revenue}");
            GalaxyStrike.Telemetry.GameEvents.AdImpression(impressionData);
        }
    }
}
