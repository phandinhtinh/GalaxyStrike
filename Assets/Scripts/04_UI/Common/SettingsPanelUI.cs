using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using GalaxyStrike.UI.Loading;

namespace GalaxyStrike.UI
{
    public class SettingsPanelUI : MonoBehaviour
    {
        [Header("--- BGM Controls ---")]
        [SerializeField] private Slider bgmSlider;
        [SerializeField] private Toggle bgmToggle;

        [Header("--- SFX Controls ---")]
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Toggle sfxToggle;

        [Header("--- Haptics ---")]
        [Tooltip("Toggle bật/tắt rung (tuỳ chọn). Lưu qua Haptics.Enabled.")]
        [SerializeField] private Toggle vibrationToggle;

        [Header("--- Navigation Buttons ---")]
        [SerializeField] private Button resumeBtn;
        [SerializeField] private Button mainMenuBtn;
        [SerializeField] private Button closeBtn;

        [Header("--- Legal ---")]
        [Tooltip("Nút mở trang Privacy Policy. Để trống thì tự dựng một link chữ ở chỗ nút Resume (ẩn ở HomeScene).")]
        [SerializeField] private Button privacyPolicyBtn;

        /// <summary>Trang chính sách quyền riêng tư (Play Console bắt buộc phải mở được từ trong game).</summary>
        public const string PrivacyPolicyUrl = "https://phandinhtinh.github.io/GalaxyStrike/privacy-policy/";

        private void Awake()
        {
            if (privacyPolicyBtn == null)
                privacyPolicyBtn = BuildPrivacyPolicyLink();

            RegisterEvents();
        }

        private void OnEnable()
        {
            SyncUIWithSavedSettings();
            ConfigureButtonsByScene();
        }

        private void RegisterEvents()
        {
            // Bắt sự kiện kéo thanh âm lượng
            if (bgmSlider != null) bgmSlider.onValueChanged.AddListener(OnBGMVolumeChanged);
            if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(OnSFXVolumeChanged);

            // Bắt sự kiện Bật/Tắt Toggle
            if (bgmToggle != null) bgmToggle.onValueChanged.AddListener(OnBGMToggled);
            if (sfxToggle != null) sfxToggle.onValueChanged.AddListener(OnSFXToggled);
            if (vibrationToggle != null) vibrationToggle.onValueChanged.AddListener(OnVibrationToggled);

            // Bắt sự kiện nút bấm
            if (closeBtn != null) closeBtn.onClick.AddListener(ClosePanel);
            if (resumeBtn != null) resumeBtn.onClick.AddListener(OnResumeClicked);
            if (mainMenuBtn != null) mainMenuBtn.onClick.AddListener(OnMainMenuClicked);
            if (privacyPolicyBtn != null) privacyPolicyBtn.onClick.AddListener(OnPrivacyPolicyClicked);
        }

        public void SyncUIWithSavedSettings()
        {
            float bgmVol = PlayerPrefs.GetFloat("BGM_Volume", 0.8f);
            float sfxVol = PlayerPrefs.GetFloat("SFX_Volume", 0.8f);
            bool bgmOn = PlayerPrefs.GetInt("BGM_Mute", 1) == 1;
            bool sfxOn = PlayerPrefs.GetInt("SFX_Mute", 1) == 1;

            if (bgmSlider != null) bgmSlider.value = bgmVol;
            if (sfxSlider != null) sfxSlider.value = sfxVol;
            if (bgmToggle != null) bgmToggle.isOn = bgmOn;
            if (sfxToggle != null) sfxToggle.isOn = sfxOn;
            if (vibrationToggle != null) vibrationToggle.SetIsOnWithoutNotify(Haptics.Enabled);
        }

        // Tự động ẩn/hiện nút tùy theo đang ở HomeScene hay GameScene
        private void ConfigureButtonsByScene()
        {
            bool isInGameplay = SceneManager.GetActiveScene().name != "HomeScene";

            if (resumeBtn != null) resumeBtn.gameObject.SetActive(isInGameplay);
            if (mainMenuBtn != null) mainMenuBtn.gameObject.SetActive(isInGameplay);

            // Chỉ hiện ở menu chính; trong trận, chỗ này là nút Resume.
            if (privacyPolicyBtn != null) privacyPolicyBtn.gameObject.SetActive(!isInGameplay);
        }

        /// <summary>
        /// Dựng link chữ "Privacy Policy" đúng vị trí và kích thước nút Resume,
        /// dùng font của chữ có sẵn trong panel để hợp phong cách.
        /// </summary>
        private Button BuildPrivacyPolicyLink()
        {
            RectTransform slot = resumeBtn != null ? resumeBtn.transform as RectTransform : null;
            if (slot == null || slot.parent == null)
                return null;

            var go = new GameObject("PrivacyPolicyLink", typeof(RectTransform));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(slot.parent, false);
            rect.anchorMin = slot.anchorMin;
            rect.anchorMax = slot.anchorMax;
            rect.pivot = slot.pivot;
            rect.anchoredPosition = slot.anchoredPosition;
            rect.sizeDelta = slot.sizeDelta;
            rect.localScale = Vector3.one;

            // Image trong suốt để cả vùng chữ nhận được chạm.
            Image hit = go.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);

            var labelGo = new GameObject("Label", typeof(RectTransform));
            RectTransform labelRect = (RectTransform)labelGo.transform;
            labelRect.SetParent(rect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            TextMeshProUGUI label = labelGo.AddComponent<TextMeshProUGUI>();
            TMP_Text styleSource = GetComponentInChildren<TMP_Text>(true);
            if (styleSource != null && styleSource.font != null)
                label.font = styleSource.font;
            label.text = "<u>Privacy Policy</u>";
            label.fontSize = 32f;
            label.enableAutoSizing = true;
            label.fontSizeMin = 18f;
            label.fontSizeMax = 32f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.55f, 0.85f, 1f, 1f);
            label.raycastTarget = false;

            Button button = go.AddComponent<Button>();
            button.targetGraphic = hit;
            return button;
        }

        #region UI Event Callbacks
        private void OnBGMVolumeChanged(float value)
        {
            PlayerPrefs.SetFloat("BGM_Volume", value);
            if (AudioManager.Instance != null) AudioManager.Instance.SetBGMVolume(value);
        }

        private void OnSFXVolumeChanged(float value)
        {
            PlayerPrefs.SetFloat("SFX_Volume", value);
            if (AudioManager.Instance != null) AudioManager.Instance.SetSFXVolume(value);
        }

        private void OnBGMToggled(bool isOn)
        {
            PlayerPrefs.SetInt("BGM_Mute", isOn ? 1 : 0);
            if (AudioManager.Instance != null) AudioManager.Instance.ToggleBGM(isOn);
        }

        private void OnSFXToggled(bool isOn)
        {
            PlayerPrefs.SetInt("SFX_Mute", isOn ? 1 : 0);
            if (AudioManager.Instance != null) AudioManager.Instance.ToggleSFX(isOn);
        }

        private void OnVibrationToggled(bool isOn)
        {
            Haptics.Enabled = isOn;
            // Rung thử một nhịp khi bật để người chơi biết đã có tác dụng.
            if (isOn)
                Haptics.Light();
        }

        private void ClosePanel()
        {
            if (PanelManager.Instance != null)
            {
                PanelManager.Instance.CloseSettingsPanel();
            }
            else
            {
                PopupTransition.Close(gameObject);
            }
        }

        private void OnResumeClicked()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.ResumeGame();
            }
            else
            {
                Time.timeScale = 1f;
                gameObject.SetActive(false);
            }
        }

        private void OnPrivacyPolicyClicked()
        {
            Application.OpenURL(PrivacyPolicyUrl);
        }

        private void OnMainMenuClicked()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.LoadMainMenu();
            }
            else
            {
                Time.timeScale = 1f;
                LoadingSceneController.LoadScene("HomeScene");
            }
        }
        #endregion
    }
}
