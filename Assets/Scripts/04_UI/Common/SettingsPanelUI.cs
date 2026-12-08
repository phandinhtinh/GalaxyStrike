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

        [Tooltip("Dòng phiên bản game (tuỳ chọn), tự ghi Application.version.")]
        [SerializeField] private TMP_Text versionText;

        [Header("--- Navigation Buttons ---")]
        [SerializeField] private Button resumeBtn;
        [SerializeField] private Button mainMenuBtn;
        [SerializeField] private Button closeBtn;

        [Header("--- Legal ---")]
        [Tooltip("Nút mở trang Privacy Policy. Để trống thì tự dựng một link chữ ở chỗ nút Resume (ẩn ở HomeScene).")]
        [SerializeField] private Button privacyPolicyBtn;
        [Tooltip("Nút mở lại hộp thoại quyền riêng tư quảng cáo. Để trống thì tự dựng cạnh link Privacy Policy.")]
        [SerializeField] private Button adChoicesBtn;

        /// <summary>Trang chính sách quyền riêng tư (Play Console bắt buộc phải mở được từ trong game).</summary>
        public const string PrivacyPolicyUrl = "https://phandinhtinh.github.io/GalaxyStrike/privacy-policy/";

        private void Awake()
        {
            // Hai link chữ chia đôi chỗ của nút Resume (nút này ẩn ở HomeScene).
            bool buildBoth = privacyPolicyBtn == null && adChoicesBtn == null;
            if (privacyPolicyBtn == null)
                privacyPolicyBtn = BuildTextLink("PrivacyPolicyLink", "Privacy Policy", 0f, buildBoth ? 0.5f : 1f);
            if (adChoicesBtn == null)
                adChoicesBtn = BuildTextLink("AdChoicesLink", "Ad Choices", buildBoth ? 0.5f : 0f, 1f);

            RegisterEvents();
        }

        // Bấm MAIN MENU lần 1 chỉ cảnh báo; bấm lại trong vài giây mới thoát trận.
        private const float QuitConfirmSeconds = 3f;
        private float quitArmedUntil = -1f;

        private void OnEnable()
        {
            quitArmedUntil = -1f;
            if (versionText != null) versionText.text = "v" + Application.version;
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
            if (mainMenuBtn != null)
            {
                // Prefab gắn sẵn GameManager.LoadMainMenu trong Inspector -> thoát ngay, bỏ qua bước xác nhận.
                mainMenuBtn.onClick = new Button.ButtonClickedEvent();
                mainMenuBtn.onClick.AddListener(OnMainMenuClicked);
            }
            if (privacyPolicyBtn != null) privacyPolicyBtn.onClick.AddListener(OnPrivacyPolicyClicked);
            if (adChoicesBtn != null) adChoicesBtn.onClick.AddListener(OnAdChoicesClicked);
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
            if (adChoicesBtn != null) adChoicesBtn.gameObject.SetActive(!isInGameplay);
        }

        /// <summary>
        /// Dựng một link chữ ngay dưới thanh trượt SFX (cùng bề rộng), chiếm phần ngang [xMin, xMax].
        /// Thiếu thanh SFX thì dùng ô của nút Resume. Dùng font của chữ có sẵn trong panel cho hợp phong cách.
        /// </summary>
        private Button BuildTextLink(string objectName, string text, float xMin, float xMax)
        {
            const float LinkHeight = 60f;
            const float GapBelowSlider = 18f;

            RectTransform anchorRect = sfxSlider != null ? sfxSlider.transform as RectTransform
                : resumeBtn != null ? resumeBtn.transform as RectTransform : null;
            if (anchorRect == null || anchorRect.parent == null)
                return null;

            Rect area = anchorRect.rect;
            float width = area.width * (xMax - xMin);
            // Tâm ô tham chiếu theo toạ độ của parent (không phụ thuộc pivot/anchor của nó).
            Vector2 center = (Vector2)anchorRect.localPosition + area.center;
            float x = center.x + (xMin + xMax - 1f) * 0.5f * area.width;
            float bottom = center.y - area.height * 0.5f;
            // Có hàng Vibration nằm dưới thanh SFX -> đặt link dưới hàng đó.
            if (sfxSlider != null && vibrationToggle != null && vibrationToggle.transform.parent == anchorRect.parent)
            {
                var vib = (RectTransform)vibrationToggle.transform;
                bottom = Mathf.Min(bottom, vib.localPosition.y + vib.rect.yMin);
            }
            float y = sfxSlider != null
                ? bottom - GapBelowSlider - LinkHeight * 0.5f
                : center.y;

            var go = new GameObject(objectName, typeof(RectTransform));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(anchorRect.parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, sfxSlider != null ? LinkHeight : area.height);
            rect.localPosition = new Vector3(x, y, 0f);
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
            label.text = "<u>" + text + "</u>";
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

        /// <summary>Mở lại hộp thoại quyền riêng tư quảng cáo để người chơi đổi lựa chọn.</summary>
        private void OnAdChoicesClicked()
        {
            GalaxyStrike.Ads.AdsConsentPrompt.Show(granted =>
            {
                if (GalaxyStrike.Ads.AdsService.Instance != null)
                    GalaxyStrike.Ads.AdsService.Instance.SetConsent(granted);
                else
                    GalaxyStrike.Ads.AdsConsent.Set(granted);
            });
        }

        private void OnMainMenuClicked()
        {
            if (Time.unscaledTime > quitArmedUntil)
            {
                quitArmedUntil = Time.unscaledTime + QuitConfirmSeconds;
                Toast.Show("Leave the battle? This run's progress will be lost. Tap MAIN MENU again to quit.", ToastKind.Warning, QuitConfirmSeconds);
                return;
            }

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
