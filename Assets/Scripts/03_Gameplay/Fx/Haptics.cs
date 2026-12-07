using UnityEngine;

/// <summary>
/// Rung phản hồi (haptic) gộp một chỗ cho mobile.
///
/// - Android : rung theo cường độ (VibrationEffect, API 26+): nhịp ngắn/nhẹ cho va chạm,
///             dài/mạnh cho nổ boss. Máy cũ hơn rung theo thời lượng; lỗi JNI thì về Handheld.Vibrate.
/// - iOS     : tạm gọi cùng API; khi tích hợp plugin rung riêng thì thay phần
///             inside <see cref="Vibrate"/> (điểm nối duy nhất).
/// - Editor  : không rung, chỉ log khi bật <see cref="debugLog"/>.
///
/// Thiết kế "fire-and-forget": không cấp phát, không chặn frame; giới hạn tần suất
/// để chùm va chạm liên tiếp không làm rung liên tục.
/// </summary>
public static class Haptics
{
    // Handheld.Vibrate rung cố định ~0.4s, nên khoảng nghỉ ngắn hơn sẽ thành rung liên tục.
    private const float MinIntervalSeconds = 0.3f;
    // Nhịp rung ngắn (Android) chỉ vài chục ms nên cho phép dày hơn.
    private const float MinIntervalGraded = 0.07f;
    private const string EnabledPrefKey = "GalaxyStrike_Vibration";
    private static float lastVibrateTime = float.NegativeInfinity;
    private static bool? enabled;

    /// <summary>
    /// Có bật rung không (cài đặt người dùng, lưu trong PlayerPrefs). Mặc định bật.
    /// </summary>
    public static bool Enabled
    {
        get
        {
            if (!enabled.HasValue)
                enabled = PlayerPrefs.GetInt(EnabledPrefKey, 1) == 1;
            return enabled.Value;
        }
        set
        {
            enabled = value;
            PlayerPrefs.SetInt(EnabledPrefKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    [Tooltip("Bật log ra Console khi không rung được (Editor).")]
    public static bool debugLog;

    /// <summary>Rung một nhịp nhẹ dùng cho va chạm/đạn trúng.</summary>
    public static void Light() => Vibrate(0.35f);

    /// <summary>Rung mạnh hơn dùng cho nổ/nổ boss.</summary>
    public static void Heavy() => Vibrate(1f);

    /// <summary>
    /// Rung theo cường độ 0..1. Hiện Unity không cho điều khiển cường độ trên
    /// Android bằng API mặc định nên chỉ rung khi intensity vượt ngưỡng nhẹ.
    /// </summary>
    public static void Vibrate(float intensity = 1f)
    {
        if (!Enabled || intensity <= 0.05f)
            return;

        intensity = Mathf.Clamp01(intensity);

        // Chống rung dồn dập khi nhiều va chạm cùng frame/liền nhau.
        float interval = GradedSupported ? MinIntervalGraded : MinIntervalSeconds;
        if (Time.unscaledTime - lastVibrateTime < interval)
            return;

        lastVibrateTime = Time.unscaledTime;

#if UNITY_ANDROID && !UNITY_EDITOR
        if (!TryVibrateAndroid(intensity))
            Handheld.Vibrate();
#elif UNITY_IOS && !UNITY_EDITOR
        // shortcut: iOS chỉ có rung cố định của Unity; cần plugin UIImpactFeedbackGenerator để rung nhẹ/mạnh.
        if (intensity >= 0.8f)
            Handheld.Vibrate();
#else
        if (debugLog)
            Debug.Log($"[Haptics] Vibrate({intensity:0.00}) (nền tảng này không rung)");
#endif
    }

    private static bool GradedSupported
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return androidVibrator != null || !androidInitTried;
#else
            return false;
#endif
        }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject androidVibrator;
    private static AndroidJavaClass vibrationEffect;
    private static int sdkInt;
    private static bool androidInitTried;

    /// <summary>Cường độ 0..1 → nhịp 15–70 ms, biên độ 60–255. Trả false nếu JNI lỗi.</summary>
    private static bool TryVibrateAndroid(float intensity)
    {
        try
        {
            if (!androidInitTried)
            {
                androidInitTried = true;
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                    androidVibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    sdkInt = version.GetStatic<int>("SDK_INT");
                if (sdkInt >= 26)
                    vibrationEffect = new AndroidJavaClass("android.os.VibrationEffect");
            }

            if (androidVibrator == null)
                return false;

            long millis = (long)Mathf.Lerp(15f, 70f, intensity);
            if (vibrationEffect != null)
            {
                int amplitude = Mathf.RoundToInt(Mathf.Lerp(60f, 255f, intensity));
                using (AndroidJavaObject effect = vibrationEffect.CallStatic<AndroidJavaObject>("createOneShot", millis, amplitude))
                    androidVibrator.Call("vibrate", effect);
            }
            else
            {
                androidVibrator.Call("vibrate", millis);
            }
            return true;
        }
        catch (System.Exception)
        {
            androidVibrator = null;
            return false;
        }
    }
#endif
}
