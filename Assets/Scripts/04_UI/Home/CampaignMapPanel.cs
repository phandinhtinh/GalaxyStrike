using System;
using GalaxyStrike.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GalaxyStrike.UI.Home
{
    public sealed class CampaignMapPanel : MonoBehaviour
    {
        public const int StagesPerZone = 10;
        public const float StageSpacing = 350f;

        private static readonly string[] ZoneNames =
        {
            "EARTH ORBIT", "ASTEROID BELT", "DEEP SPACE", "ALIEN VOID", "MOTHERSHIP CORE"
        };

        public static int ZoneCount => ZoneNames.Length;

        private static readonly Color ActiveColor = new Color32(111, 228, 255, 255);
        private static readonly Color ClearedColor = new Color32(255, 211, 124, 255);
        private static readonly Color LockedColor = new Color32(167, 190, 221, 255);

        [Serializable]
        private sealed class StageNode
        {
            public Button button;
            public Image planet;
            public Image focus;
            public Image badge;
            public TMP_Text number;
            [NonSerialized] public Image[] stars;
        }

        private const string StarFullSprite = "UI/Victory/Star_Full";
        private const string StarEmptySprite = "UI/Victory/Star_Empty";
        private const float StarSize = 40f;
        private const float StarSpacing = 40f;
        private const float StarRowY = -116f; // ngay dưới nhãn số màn

        private Sprite starFull;
        private Sprite starEmpty;

        [SerializeField] private HomeSceneManager home;
        [SerializeField] private ScrollRect route;
        [SerializeField] private StageNode[] nodes;
        [SerializeField] private Image[] connections;
        [SerializeField] private RectTransform progressFill;
        [SerializeField] private TMP_Text progressLabel;
        [SerializeField] private TMP_Text zoneTitle;
        [SerializeField] private TMP_Text zoneNumber;
        [SerializeField] private Button previousZone;
        [SerializeField] private Button nextZone;
        [SerializeField] private TMP_Text missionTitle;
        [SerializeField] private TMP_Text missionStatus;
        [SerializeField] private Button missionButton;
        [SerializeField] private TMP_Text missionAction;
        [SerializeField] private Sprite mainActionSprite;
        [SerializeField] private Sprite secondaryActionSprite;

        private int currentStage;
        private int lastCleared;
        private int zone = -1;
        private int selectedStage;

        private void Awake()
        {
            previousZone.onClick.AddListener(() => ChangeZone(-1));
            nextZone.onClick.AddListener(() => ChangeZone(1));
            missionButton.onClick.AddListener(UseMissionAction);
            route.onValueChanged.AddListener(UpdateVisibleZone);
            starFull = Resources.Load<Sprite>(StarFullSprite);
            starEmpty = Resources.Load<Sprite>(StarEmptySprite);
            for (int i = 0; i < nodes.Length; i++)
            {
                int stage = i + 1;
                nodes[i].button.onClick.AddListener(() => PlayStage(stage));
                nodes[i].stars = BuildStarRow(nodes[i].button.transform);
            }
            LayoutRoute();
        }

        private const float RouteSwing = 170f;

        /// <summary>
        /// Scene đặt các hành tinh thẳng một cột: lệch trái/phải theo hình sin rồi xoay/kéo
        /// từng đoạn nối cho khớp, thành đường đi uốn lượn. Đoạn i nối hành tinh i và i+1.
        /// </summary>
        private void LayoutRoute()
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                var rect = (RectTransform)nodes[i].button.transform;
                rect.anchoredPosition = new Vector2(RouteSwing * Mathf.Sin(i * 1.1f), rect.anchoredPosition.y);
            }
            for (int i = 0; i < connections.Length && i + 1 < nodes.Length; i++)
            {
                Vector2 a = ((RectTransform)nodes[i].button.transform).anchoredPosition;
                Vector2 b = ((RectTransform)nodes[i + 1].button.transform).anchoredPosition;
                RectTransform segment = connections[i].rectTransform;
                Vector2 delta = b - a;
                segment.anchoredPosition = (a + b) * 0.5f;
                segment.sizeDelta = new Vector2(segment.sizeDelta.x, delta.magnitude);
                segment.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg);
            }
        }

        /// <summary>Hàng 3 ngôi sao nhỏ dưới mỗi màn (chỉ hiện khi màn đã qua).</summary>
        private Image[] BuildStarRow(Transform node)
        {
            var row = new GameObject("Stage_Stars", typeof(RectTransform));
            var rowRect = (RectTransform)row.transform;
            rowRect.SetParent(node, false);
            rowRect.anchorMin = rowRect.anchorMax = new Vector2(0.5f, 0.5f);
            rowRect.anchoredPosition = new Vector2(0f, StarRowY);
            rowRect.sizeDelta = new Vector2(StarSpacing * 3f, StarSize);

            var stars = new Image[SaveManager.MaxStageStars];
            for (int i = 0; i < stars.Length; i++)
            {
                var go = new GameObject("Star_" + (i + 1), typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var rect = (RectTransform)go.transform;
                rect.SetParent(rowRect, false);
                rect.anchoredPosition = new Vector2((i - 1) * StarSpacing, i == 1 ? 6f : 0f);
                rect.sizeDelta = new Vector2(StarSize, StarSize);
                stars[i] = go.GetComponent<Image>();
                stars[i].preserveAspect = true;
                stars[i].raycastTarget = false;
            }
            return stars;
        }

        private void OnEnable()
        {
            lastCleared = Mathf.Clamp(SaveManager.Instance.HighestLevel, 0, nodes.Length);
            currentStage = Mathf.Clamp(Mathf.Max(LevelManager.SavedLevel, lastCleared + 1), 1, nodes.Length);
            RefreshRoute();
            FocusStage(currentStage);
        }

        private void RefreshRoute()
        {
            selectedStage = 0;
            zone = -1;
            for (int i = 0; i < nodes.Length; i++)
                UpdateNode(nodes[i], i + 1);

            for (int i = 0; i < connections.Length; i++)
                connections[i].color = i + 1 < currentStage
                    ? new Color32(161, 227, 255, 232)
                    : new Color32(141, 188, 255, 123);
        }

        private void ChangeZone(int step)
        {
            int targetZone = Mathf.Clamp(zone + step, 0, ZoneCount - 1);
            int first = targetZone * StagesPerZone + 1;
            int last = first + StagesPerZone - 1;
            FocusStage(currentStage >= first && currentStage <= last ? currentStage : first);
        }

        private void FocusStage(int stage)
        {
            SelectStage(stage);
            UpdateZone((stage - 1) / StagesPerZone);

            Canvas.ForceUpdateCanvases();
            route.StopMovement();
            float scrollableHeight = route.content.rect.height - route.viewport.rect.height;
            // Màn đang chọn nằm ~40% từ đáy khung nhìn, để thấy cả màn trước lẫn màn kế tiếp.
            float nodeY = ((RectTransform)nodes[stage - 1].button.transform).anchoredPosition.y;
            route.verticalNormalizedPosition = scrollableHeight > 0f
                ? Mathf.Clamp01((nodeY - route.viewport.rect.height * 0.4f) / scrollableHeight)
                : 0f;
        }

        private void UpdateVisibleZone(Vector2 normalizedPosition)
        {
            float scrollableHeight = Mathf.Max(0f, route.content.rect.height - route.viewport.rect.height);
            float offset = Mathf.Clamp01(normalizedPosition.y) * scrollableHeight;
            int firstVisibleIndex = Mathf.Clamp(Mathf.RoundToInt(offset / StageSpacing), 0, nodes.Length - 1);
            UpdateZone(firstVisibleIndex / StagesPerZone);
        }

        private void UseMissionAction()
        {
            if (CanPlayStage(selectedStage))
                home.PlayCampaignStageFromMap(selectedStage);
            else
                FocusStage(currentStage);
        }

        private void UpdateZone(int visibleZone)
        {
            if (zone == visibleZone)
                return;

            zone = visibleZone;
            int zoneStart = zone * StagesPerZone;
            int clearedInZone = Mathf.Clamp(lastCleared - zoneStart, 0, StagesPerZone);
            zoneTitle.text = ZoneNames[zone];
            zoneNumber.text = $"ZONE {zone + 1:00} / {ZoneCount:00}";
            progressLabel.text = $"{clearedInZone:00} / {StagesPerZone:00} CLEARED";
            progressFill.anchorMax = new Vector2((float)clearedInZone / StagesPerZone, 1f);
            progressFill.gameObject.SetActive(clearedInZone > 0);
            previousZone.interactable = zone > 0;
            nextZone.interactable = zone < ZoneCount - 1;
        }

        private bool CanPlayStage(int stage) => stage >= 1 && stage <= currentStage;

        // Chạm lần 1: chọn màn, xem trạng thái + thưởng ở bảng STAGE. Chạm lại màn đang chọn mới vào trận.
        private void PlayStage(int stage)
        {
            bool again = stage == selectedStage;
            SelectStage(stage);
            if (again && CanPlayStage(stage))
                home.PlayCampaignStageFromMap(stage);
        }

        /// <summary>Thưởng khi qua màn, khớp GameManager.GrantLevelReward (chơi lại: 50% coin, đã 3 sao: 30%, không gem).</summary>
        private static string RewardLine(int stage, bool cleared, int stars)
        {
            float rate = !cleared ? 1f : stars >= SaveManager.MaxStageStars ? GameManager.MasteredReplayCoinRate : GameManager.ReplayCoinRate;
            int coins = Mathf.RoundToInt(LevelManager.GetRewardCoins(stage) * rate);
            int gems = !cleared && stage % 10 == 0 ? 10 : 0;
            string line = $"REWARD  <color=#FFE066>{coins:N0} COINS</color>";
            if (gems > 0) line += $"  <color=#D9A6FF>{gems} GEMS</color>";
            return line + $"  <color=#7FE3FF>{stage * 20} EXP</color>";
        }

        private void SelectStage(int stage)
        {
            int previous = selectedStage;
            selectedStage = stage;
            if (previous > 0 && previous != stage)
                UpdateNode(nodes[previous - 1], previous);
            UpdateNode(nodes[stage - 1], stage);

            bool ready = stage == currentStage;
            bool cleared = stage <= lastCleared;
            missionTitle.text = stage % StagesPerZone == 0 ? $"BOSS STAGE {stage:00}" : $"STAGE {stage:00}";
            int stars = SaveManager.Instance.GetCampaignStars(stage);
            missionStatus.text = cleared
                ? (stars > 0 ? $"STAGE CLEARED  ·  {stars}/{SaveManager.MaxStageStars} STARS" : "STAGE CLEARED")
                : ready ? "READY TO LAUNCH" : "LOCKED";
            missionStatus.text += "\n<size=90%><color=#FFFFFF>" + RewardLine(stage, cleared, stars) + "</color></size>";
            missionStatus.color = cleared ? ClearedColor : ready ? ActiveColor : LockedColor;
            missionButton.image.sprite = CanPlayStage(stage) ? mainActionSprite : secondaryActionSprite;
            missionAction.text = cleared ? "REPLAY STAGE" : ready ? "PLAY STAGE" : "GO TO ACTIVE STAGE";
        }

        private void UpdateNode(StageNode node, int stage)
        {
            bool ready = stage == currentStage;
            bool selected = stage == selectedStage;
            Color accent = ready ? ActiveColor : stage <= lastCleared ? ClearedColor : LockedColor;

            node.planet.color = stage <= currentStage ? Color.white : new Color32(151, 173, 203, 255);
            node.planet.rectTransform.localScale = selected ? Vector3.one * 1.10f : Vector3.one;
            node.focus.enabled = selected || ready;
            node.focus.color = accent;
            node.badge.color = ready ? new Color32(123, 225, 255, 255) : accent;
            node.number.color = accent;
            node.number.text = stage.ToString("00");
            UpdateStars(node, stage);
        }

        private void UpdateStars(StageNode node, int stage)
        {
            if (node.stars == null)
                return;

            bool cleared = stage <= lastCleared;
            int earned = cleared && SaveManager.HasInstance ? SaveManager.Instance.GetCampaignStars(stage) : 0;
            Transform row = node.stars[0].transform.parent;
            row.gameObject.SetActive(cleared);
            for (int i = 0; i < node.stars.Length; i++)
            {
                Image star = node.stars[i];
                star.sprite = i < earned ? starFull : starEmpty;
                star.enabled = star.sprite != null;
            }
        }

#if UNITY_EDITOR
        public void PreviewLayout()
        {
            currentStage = 1;
            lastCleared = 0;
            RefreshRoute();
            UpdateZone(0);
            SelectStage(1);
        }
#endif
    }
}
