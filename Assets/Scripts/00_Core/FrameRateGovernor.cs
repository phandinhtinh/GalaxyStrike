using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Giới hạn FPS theo ngữ cảnh để đỡ nóng máy / hao pin:
/// GameScene luôn 60; menu (Home, Loading...) 30 khi đứng yên, lên 60 khi đang chạm
/// và thêm một lúc sau khi nhả tay để cuộn quán tính vẫn mượt.
/// Tạo một lần bởi <see cref="GameBootstrap"/>.
/// </summary>
public sealed class FrameRateGovernor : MonoBehaviour
{
    private const int FullFps = 60;
    private const int IdleFps = 30;
    private const float HoldAfterInput = 1f;
    private const string GameplayScene = "GameScene";

    private bool gameplay;
    private float lastInputTime = -10f;

    public static void Create()
    {
        var go = new GameObject("[FrameRateGovernor]");
        DontDestroyOnLoad(go);
        go.AddComponent<FrameRateGovernor>();
    }

    private void Awake()
    {
        gameplay = SceneManager.GetActiveScene().name == GameplayScene;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        Application.targetFrameRate = FullFps;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            gameplay = scene.name == GameplayScene;
    }

    private void Update()
    {
        if (Input.touchCount > 0 || Input.GetMouseButton(0))
            lastInputTime = Time.unscaledTime;

        int target = gameplay || Time.unscaledTime - lastInputTime < HoldAfterInput ? FullFps : IdleFps;
        if (Application.targetFrameRate != target)
            Application.targetFrameRate = target;
    }
}
