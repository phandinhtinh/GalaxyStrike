using UnityEngine;

/// <summary>
/// Rung phản hồi (haptic) gộp một chỗ cho mobile.
///
/// - Android : <see cref="Handheld.Vibrate"/> (mọi máy đều có).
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
    public static void Light() => Vibrate(0.6f);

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

        // Chống rung dồn dập khi nhiều va chạm cùng frame/liền nhau.
        if (Time.unscaledTime - lastVibrateTime < MinIntervalSeconds)
            return;

        lastVibrateTime = Time.unscaledTime;

#if UNITY_ANDROID || UNITY_IOS
        Handheld.Vibrate();
#else
        if (debugLog)
            Debug.Log($"[Haptics] Vibrate({intensity:0.00}) (nền tảng này không rung)");
#endif
    }
}
