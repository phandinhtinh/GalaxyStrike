using System.Globalization;
using TMPro;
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

    [Header("Game Over Summary")]
    [Tooltip("Nhóm Replay/Main Menu/Stats — ẩn khi đang mời hồi sinh")]
    [SerializeField] private GameObject gameOverActions;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI enemiesText;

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

        if (gameOverActions != null)
            gameOverActions.SetActive(false);

        GalaxyStrike.UI.PopupTransition.Attach(gameObject);
        gameObject.SetActive(true);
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

        if (gameOverActions != null)
            gameOverActions.SetActive(true);
        RefreshSummary();

        GalaxyStrike.UI.PopupTransition.Attach(gameObject);
        gameObject.SetActive(true);
        Time.timeScale = 0f;
    }

    /// <summary>Ghi điểm và số quái đã hạ của lượt vừa thua lên bảng tổng kết.</summary>
    private void RefreshSummary()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return;

        if (scoreText != null)
            scoreText.text = gm.score.ToString("N0", CultureInfo.InvariantCulture);

        if (enemiesText != null)
            enemiesText.text = $"{gm.enemiesDefeated}/{Mathf.Max(gm.enemiesDefeated, gm.totalEnemiesInLevel)}";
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
