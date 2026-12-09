using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.SceneManagement; 
using GalaxyStrike.UI.Loading;

/// <summary>
/// Pop-up Chiến Thắng khi hoàn thành màn: dựng bảng "Battle Victory" (<see cref="BattleResultView"/>),
/// nút Confirm về Home và nút Next Level sang màn kế (ẩn khi hết chiến dịch/Challenge).
/// </summary>
public class VictoryPanelUI : MonoBehaviour
{
    public static VictoryPanelUI Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private Button nextLevelButton;
    [SerializeField] private Button replayButton;
    [SerializeField] private Button mainMenuButton;

    [Header("Celebration")]
    [SerializeField] private VictoryCelebration celebration;
    private bool transitionStarted;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        SetupButtons();
    }

    private void SetupButtons()
    {
        BindButton(nextLevelButton, OnClickNextLevel);
        BindButton(replayButton, OnClickReplay);
        BindButton(mainMenuButton, OnClickMainMenu);
    }

    private static void BindButton(Button button, UnityAction action)
    {
        if (button == null) return;
        button.onClick.RemoveAllListeners();
        // Inspector callbacks survive RemoveAllListeners. Reuse an existing active binding.
        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
        {
            if (button.onClick.GetPersistentTarget(i) == (action.Target as Object) &&
                button.onClick.GetPersistentMethodName(i) == action.Method.Name &&
                button.onClick.GetPersistentListenerState(i) != UnityEventCallState.Off)
                return;
        }
        button.onClick.AddListener(action);
    }

    private bool TryBeginTransition()
    {
        if (transitionStarted) return false;
        transitionStarted = true;
        if (nextLevelButton != null) nextLevelButton.interactable = false;
        if (replayButton != null) replayButton.interactable = false;
        if (mainMenuButton != null) mainMenuButton.interactable = false;
        return true;
    }

    /// <summary>
    /// Hiển thị Pop-up Chiến thắng cùng các thông số và nút Next Level
    /// </summary>
    public void ShowVictory(int levelNum, int score, int coins, int enemiesDefeated)
    {
        gameObject.SetActive(true);
        Time.timeScale = 0f; // Tạm dừng game để người chơi xem kết quả

        if (celebration != null) celebration.Play();

        // Màn cuối chiến dịch hoặc Challenge: không có màn kế -> chỉ còn Confirm (về Home).
        LevelManager levels = LevelManager.Instance;
        bool hasNextLevel = levels != null && !levels.IsChallengeMode && levelNum < levels.MaxLevels;
        GameManager gm = GameManager.Instance;
        EnemySpawner spawner = FindAnyObjectByType<EnemySpawner>();
        BattleResultView view = BattleResultView.Show(gameObject, new BattleResultView.Data
        {
            victory = true,
            chapter = levelNum,
            wave = spawner != null ? spawner.WaveCount : 0,
            stars = gm != null && gm.LastStageStars > 0 ? gm.LastStageStars : 1,
            kills = enemiesDefeated,
            coins = coins,
            exp = levelNum * 20, // khớp GameManager.GrantLevelReward
            gems = gm != null ? gm.LastRewardGems : 0,
            clearSeconds = Time.timeSinceLevelLoad,
        }, OnClickMainMenu, celebration != null ? celebration.transform : null,
            hasNextLevel ? "Next Level" : null, OnClickNextLevel);
        PlayCoinFly(view, coins);

        StartCoroutine(ShowInterstitialAfterDelay(levelNum));
    }

    private CoinFlyEffect coinFly;

    /// <summary>Coin văng từ ô Coin thưởng rồi bay về khung Coin của HUD (<see cref="CoinFlyEffect"/>).</summary>
    private void PlayCoinFly(BattleResultView view, int rewardCoins)
    {
        GameManager gm = GameManager.Instance;
        TMP_Text hudCoinText = gm != null ? gm.HudCoinText : null;
        if (rewardCoins <= 0 || hudCoinText == null || view == null) return;

        RectTransform source = null;
        foreach (RectTransform t in view.GetComponentsInChildren<RectTransform>())
            if (t.name == "Coin" && t.parent != null && t.parent.name == "RewardsBox") { source = t; break; }
        if (source == null) return;

        if (coinFly == null && !TryGetComponent(out coinFly)) coinFly = gameObject.AddComponent<CoinFlyEffect>();
        int total = GalaxyStrike.Save.SaveManager.Instance != null ? GalaxyStrike.Save.SaveManager.Instance.Coins : gm.coins;
        coinFly.Play(hudCoinText, source, (RectTransform)transform, total, rewardCoins);
    }

    /// <summary>Cho người chơi xem kết quả một lúc rồi mới chiếu interstitial (nếu đủ điều kiện).</summary>
    private System.Collections.IEnumerator ShowInterstitialAfterDelay(int levelNum)
    {
        GalaxyStrike.Ads.AdsService ads = GalaxyStrike.Ads.AdsService.Instance;
        if (ads == null) yield break;

        // Thời gian thực vì bảng Victory đặt timeScale = 0.
        yield return new WaitForSecondsRealtime(ads.InterstitialDelayAfterVictory);

        // Người chơi đã bấm chuyển màn thì thôi, không chen quảng cáo vào lúc đang load.
        if (!transitionStarted && isActiveAndEnabled)
            ads.TryShowInterstitialAfterVictory(levelNum);
    }

    public void OnClickNextLevel()
    {
        if (!TryBeginTransition()) return;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.NextLevel();
            return;
        }

        Time.timeScale = 1f;
        LevelManager levels = LevelManager.Instance;
        if (levels.IsChallengeMode || levels.CurrentLevel >= levels.MaxLevels)
        {
            LoadingSceneController.LoadScene("HomeScene");
            return;
        }

        levels.AdvanceToNextLevel();
        LoadingSceneController.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void OnClickReplay()
    {
        if (!TryBeginTransition()) return;

        Time.timeScale = 1f;

        // Đi qua GameManager để trừ năng lượng và reset điểm như mọi lượt chơi mới.
        if (GameManager.Instance != null)
        {
            GameManager.Instance.Replay();
            return;
        }

        LoadingSceneController.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void OnClickMainMenu()
    {
        if (!TryBeginTransition()) return;

        Time.timeScale = 1f;
        
        if (GameManager.Instance != null)
        {
            GameManager.Instance.LoadMainMenu();
        }
        else
        {
            LoadingSceneController.LoadScene("HomeScene");
        }
    }
}
