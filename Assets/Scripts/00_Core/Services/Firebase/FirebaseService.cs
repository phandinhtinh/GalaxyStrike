// Galaxy Strike - Firebase (Analytics, Crashlytics, Remote Config, Cloud Messaging).
//
// Gói: Packages/Firebase/*.tgz (Firebase Unity SDK 14.2.0).
// Cấu hình: Assets/google-services.json (tải từ Firebase console → Project settings → app Android).
// Thiếu file cấu hình hoặc khởi tạo lỗi -> service tắt hẳn, game vẫn chạy bình thường.

using System;
using System.Collections.Generic;
using UnityEngine;
using Firebase;
using Firebase.Analytics;
using Firebase.Crashlytics;
using Firebase.Extensions;
using Firebase.Messaging;
using Firebase.RemoteConfig;

namespace GalaxyStrike.Telemetry
{
    [DefaultExecutionOrder(-115)]
    public sealed class FirebaseService : SingletonBehaviour<FirebaseService>
    {
        // ---- Remote Config: khoá và giá trị mặc định (khớp với Inspector của GameManager) ----
        public const string KeyReviveBaseCost = "revive_base_cost";
        public const string KeyReviveCostStep = "revive_cost_step";
        public const string KeyReviveShieldSeconds = "revive_shield_seconds";

        private static readonly Dictionary<string, object> RemoteDefaults = new Dictionary<string, object>
        {
            { KeyReviveBaseCost, 900L },
            { KeyReviveCostStep, 500L },
            { KeyReviveShieldSeconds, 3.0 },
        };

        /// <summary>Firebase đã khởi tạo xong và dùng được.</summary>
        public static bool IsReady { get; private set; }

        /// <summary>Remote Config đã tải và áp giá trị từ server.</summary>
        public static bool RemoteConfigActivated { get; private set; }

        /// <summary>Phát khi Remote Config vừa áp giá trị mới.</summary>
        public static event Action OnRemoteConfigUpdated;

        private bool initStarted;

        private void Start()
        {
            Initialize();
        }

        protected override void OnSingletonDestroyed()
        {
            if (!IsReady)
                return;

            FirebaseMessaging.MessageReceived -= HandleMessageReceived;
        }

        private void Initialize()
        {
            if (initStarted)
                return;
            initStarted = true;

            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.Result != DependencyStatus.Available)
                {
                    Debug.LogWarning($"[Firebase] Thiếu thư viện Google Play services: {(task.IsFaulted ? task.Exception?.Message : task.Result.ToString())}");
                    return;
                }

                try
                {
                    // Tạo app mặc định từ google-services.json; ném lỗi nếu thiếu file cấu hình.
                    FirebaseApp app = FirebaseApp.DefaultInstance;
                    Debug.Log($"[Firebase] Sẵn sàng (project: {app.Options.ProjectId})");
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Firebase] Không khởi tạo được (thiếu google-services.json?): " + e.Message);
                    return;
                }

                IsReady = true;
                SetupCrashlytics();
                SetupAnalytics();
                SetupRemoteConfig();
                SetupMessaging();
            });
        }

        // =====================================================================
        // CRASHLYTICS
        // =====================================================================
        private static void SetupCrashlytics()
        {
            // Exception C# không bắt được cũng được báo như crash để thấy trên dashboard.
            Crashlytics.ReportUncaughtExceptionsAsFatal = true;
        }

        // =====================================================================
        // ANALYTICS
        // =====================================================================
        private static void SetupAnalytics()
        {
            FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
            ApplyConsent(GalaxyStrike.Ads.AdsConsent.HasDecision && GalaxyStrike.Ads.AdsConsent.Granted);
        }

        /// <summary>
        /// Consent mode: số liệu sử dụng game luôn được đo; dữ liệu cho quảng cáo
        /// (ad storage / user data / personalization) theo lựa chọn ở hộp thoại quyền riêng tư.
        /// </summary>
        public static void ApplyConsent(bool adsPersonalizationGranted)
        {
            if (!IsReady)
                return;

            ConsentStatus ads = adsPersonalizationGranted ? ConsentStatus.Granted : ConsentStatus.Denied;
            FirebaseAnalytics.SetConsent(new Dictionary<ConsentType, ConsentStatus>
            {
                { ConsentType.AnalyticsStorage, ConsentStatus.Granted },
                { ConsentType.AdStorage, ads },
                { ConsentType.AdUserData, ads },
                { ConsentType.AdPersonalization, ads },
            });
        }

        /// <summary>Ghi một sự kiện Analytics. Bỏ qua yên lặng khi Firebase chưa sẵn sàng.</summary>
        public static void LogEvent(string name, params Parameter[] parameters)
        {
            if (!IsReady)
                return;

            try
            {
                FirebaseAnalytics.LogEvent(name, parameters);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Firebase] LogEvent '{name}' lỗi: {e.Message}");
            }
        }

        // =====================================================================
        // REMOTE CONFIG
        // =====================================================================
        private static void SetupRemoteConfig()
        {
            FirebaseRemoteConfig config = FirebaseRemoteConfig.DefaultInstance;
            config.SetDefaultsAsync(RemoteDefaults).ContinueWithOnMainThread(_ =>
                config.FetchAndActivateAsync().ContinueWithOnMainThread(task =>
                {
                    if (task.IsFaulted || task.IsCanceled)
                    {
                        Debug.LogWarning("[Firebase] Remote Config tải lỗi, dùng giá trị mặc định.");
                        return;
                    }

                    RemoteConfigActivated = true;
                    Debug.Log($"[Firebase] Remote Config đã áp dụng (thay đổi: {task.Result}).");
                    OnRemoteConfigUpdated?.Invoke();
                }));
        }

        /// <summary>
        /// Giá trị Remote Config dạng số nguyên. Chỉ dùng giá trị từ server; chưa tải được
        /// hoặc khoá chưa đặt trên console thì trả <paramref name="fallback"/> (giá trị trong Inspector).
        /// </summary>
        public static int GetInt(string key, int fallback)
        {
            if (!TryGetRemote(key, out ConfigValue value))
                return fallback;

            try
            {
                return (int)value.LongValue;
            }
            catch (FormatException)
            {
                return fallback;
            }
        }

        public static float GetFloat(string key, float fallback)
        {
            if (!TryGetRemote(key, out ConfigValue value))
                return fallback;

            try
            {
                return (float)value.DoubleValue;
            }
            catch (FormatException)
            {
                return fallback;
            }
        }

        private static bool TryGetRemote(string key, out ConfigValue value)
        {
            value = default;
            if (!IsReady || !RemoteConfigActivated)
                return false;

            value = FirebaseRemoteConfig.DefaultInstance.GetValue(key);
            return value.Source == ValueSource.RemoteValue;
        }

        // =====================================================================
        // CLOUD MESSAGING
        // =====================================================================
        private static void SetupMessaging()
        {
            FirebaseMessaging.MessageReceived += HandleMessageReceived;

            // Android 13+ cần người chơi cho phép hiện thông báo.
            FirebaseMessaging.RequestPermissionAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted)
                    Debug.LogWarning("[Firebase] Xin quyền thông báo lỗi: " + task.Exception?.Message);
            });
        }

        private static void HandleMessageReceived(object sender, MessageReceivedEventArgs e)
        {
            // Khi game đang mở, Android không tự hiện thông báo: chỉ ghi log.
            Debug.Log($"[Firebase] Nhận thông báo: {e.Message?.Notification?.Title}");
        }
    }
}
