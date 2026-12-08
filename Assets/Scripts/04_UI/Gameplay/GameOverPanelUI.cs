using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using GalaxyStrike.UI.Loading;

public class GameOverPanelUI : MonoBehaviour
{
    public static GameOverPanelUI Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private Button replayButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private RevivePanelUI reviveOffer;

    [Tooltip("Nhóm Replay/Main Menu/Stats cũ — ẩn khi đang mời hồi sinh")]
    [SerializeField] private GameObject gameOverActions;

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

        if (replayButton != null)
        {
            replayButton.onClick.AddListener(OnClickReplay);
        }
        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.AddListener(OnClickMainMenu);
        }
    }

    public bool TryShowReviveOffer(int coinCost, float shieldSeconds)
    {
        if (reviveOffer == null)
            return false;

        // Lời mời hồi sinh nằm ngay trên bảng "Battle Defeat" (xám): số liệu trận ở trên,
        // nút Revive / Watch Ad / Skip thay chỗ Confirm / Replay cho tới khi người chơi chọn.
        GalaxyStrike.UI.PopupTransition.Attach(gameObject);
        gameObject.SetActive(true);
        RefreshSummary();
        BattleResultView view = GetComponentInChildren<BattleResultView>(true);
        if (view != null) view.SetReviveMode(true);
        reviveOffer.ShowRevive(coinCost, shieldSeconds);
        return true;
    }

    /// <summary>
    /// Hiển thị bảng Game Over và dừng thời gian của game lại
    /// </summary>
    public void ShowGameOver()
    {
        if (reviveOffer != null)
            reviveOffer.gameObject.SetActive(false);

        GalaxyStrike.UI.PopupTransition.Attach(gameObject);
        gameObject.SetActive(true);
        RefreshSummary(); // sau SetActive: bảng cần đang bật để chạy hiệu ứng bật lên
        Time.timeScale = 0f;
    }

    /// <summary>Dựng bảng "Battle Defeat": wave đã tới, quái đã hạ, Coin/EXP kiếm được trong lượt.</summary>
    private void RefreshSummary()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return;

        EnemySpawner spawner = FindAnyObjectByType<EnemySpawner>();
        BattleResultView.Show(gameObject, new BattleResultView.Data
        {
            victory = false,
            chapter = LevelManager.Instance != null ? LevelManager.Instance.CurrentLevel : LevelManager.SavedLevel,
            wave = spawner != null ? spawner.CurrentWaveNumber : 0,
            kills = gm.enemiesDefeated,
            coins = Mathf.Max(0, gm.coins - gm.RunStartCoins),
            exp = gm.enemiesDefeated * 2, // khớp GameManager.GameOver
        }, OnClickMainMenu, null, "Replay", OnClickReplay);
    }

    public void OnClickReplay()
    {
        FinalizeReviveOffer();
        Time.timeScale = 1f;

        // Đi qua GameManager để trừ năng lượng và reset điểm như mọi lượt chơi mới.
        if (GameManager.Instance != null)
            GameManager.Instance.Replay();
        else
            LoadingSceneController.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void OnClickMainMenu()
    {
        FinalizeReviveOffer();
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

    private void FinalizeReviveOffer()
    {
        if (reviveOffer != null && reviveOffer.gameObject.activeSelf)
            GameManager.Instance?.DeclineRevive();
    }
}
