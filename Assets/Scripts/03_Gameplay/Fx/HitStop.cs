using System.Collections;
using UnityEngine;

/// <summary>
/// Khựng hình ngắn (hit-stop) cho khoảnh khắc lớn: hạ boss, boss đổi phase.
/// Chỉ trả timeScale về 1 nếu không ai đổi nó trong lúc khựng (pause, revive, victory giữ nguyên).
/// </summary>
public sealed class HitStop : MonoBehaviour
{
    private const float SlowScale = 0.05f;

    private static HitStop instance;
    private Coroutine routine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    public static void Play(float seconds)
    {
        // Đang pause hoặc đang khựng sẵn: không chồng thêm.
        if (Time.timeScale <= 0f || Mathf.Approximately(Time.timeScale, SlowScale))
            return;

        if (instance == null)
        {
            var go = new GameObject("[HitStop]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HitStop>();
        }

        instance.routine = instance.StartCoroutine(instance.Run(seconds));
    }

    private IEnumerator Run(float seconds)
    {
        float previous = Time.timeScale;
        Time.timeScale = SlowScale;
        yield return new WaitForSecondsRealtime(seconds);
        if (Mathf.Approximately(Time.timeScale, SlowScale))
            Time.timeScale = previous;
        routine = null;
    }

    private void OnDestroy()
    {
        // Bị hủy giữa chừng (đổi scene) thì không để game kẹt ở chế độ chậm.
        if (routine != null && Mathf.Approximately(Time.timeScale, SlowScale))
            Time.timeScale = 1f;
    }
}
