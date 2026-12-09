using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using GalaxyStrike.Data;
using GalaxyStrike.Save;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GalaxyStrike.UI.Tasks
{
    public enum TaskPopupRewardType
    {
        None,
        Coins,
        Gems,
        Energy
    }

    /// <summary>
    /// Dữ liệu hiển thị của một dòng do editor builder sinh ra. Từ khi có <see cref="TaskCatalog"/>,
    /// popup chỉ còn dùng các Sprite ở đây (icon dòng, icon phần thưởng); tiêu đề, mục tiêu,
    /// tiến độ và phần thưởng lấy từ catalog + save.
    /// </summary>
    [Serializable]
    public sealed class TaskPopupEntry
    {
        public Sprite icon;
        public string title;
        [Range(0f, 1f)] public float progress;
        public string progressLabel;
        public Sprite rewardOneIcon;
        public string rewardOneAmount;
        public TaskPopupRewardType rewardOneType;
        public Sprite rewardTwoIcon;
        public string rewardTwoAmount;
        public TaskPopupRewardType rewardTwoType;
        public string actionLabel = "CLAIM";
        public bool claimAvailable;
        public bool isDailyLoginReward;
    }

    [Serializable]
    public sealed class TaskPopupCategory
    {
        public TaskPopupEntry[] entries;
    }

    /// <summary>
    /// Popup TASK ở HomeScene với 3 tab Daily / Weekly / Achievements.
    /// Nhiệm vụ lấy từ <see cref="TaskCatalog"/>, tiến độ và trạng thái đã nhận lấy từ
    /// <see cref="SaveManager"/> (đếm thật trong trận, tự reset theo ngày/tuần UTC).
    /// </summary>
    public sealed class TaskPopupController : MonoBehaviour
    {
        [SerializeField] private GameObject popupRoot;
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private Button[] tabButtons;
        [SerializeField] private Image[] tabBackgrounds;
        [Tooltip("Ảnh tab đang chọn / chưa chọn (để trống thì tô màu như cũ)")]
        [SerializeField] private Sprite selectedTabSprite;
        [SerializeField] private Sprite idleTabSprite;
        [SerializeField] private TMP_Text[] tabLabels;
        [SerializeField] private TaskPopupRowView[] rows;
        [SerializeField] private TaskPopupCategory[] categories;

        [SerializeField] private Sprite goButtonSprite;
        [SerializeField] private Sprite claimButtonSprite;

        [Header("Reward icons (để trống thì lấy từ layout builder)")]
        [SerializeField] private Sprite coinRewardIcon;
        [SerializeField] private Sprite gemRewardIcon;
        [SerializeField] private Sprite energyRewardIcon;

        private UnityAction[] tabCallbacks;
        private readonly Dictionary<Button, UnityAction> actionCallbacks = new Dictionary<Button, UnityAction>();
        private int selectedCategoryIndex;
        private float refreshAt;

        private const string ClaimLabel = "CLAIM";
        private const string ClaimedLabel = "CLAIMED";
        private const string GoLabel = "GO";

        private static readonly Color32 SelectedTabColor = new Color32(255, 179, 24, 255);
        private static readonly Color32 IdleTabColor = new Color32(45, 95, 180, 255);
        private static readonly Color32 DisabledActionColor = new Color32(158, 185, 210, 255);

        /// <summary>Called by the HomeScene editor builder to connect generated UI objects.</summary>
        public void Configure(
            GameObject root,
            Button open,
            Button close,
            ScrollRect listScrollRect,
            Sprite goSprite,
            Sprite claimSprite,
            Button[] tabs,
            Image[] tabImages,
            TMP_Text[] tabTitles,
            TaskPopupRowView[] rowViews,
            TaskPopupCategory[] taskCategories)
        {
            UnbindButtons();
            popupRoot = root;
            openButton = open;
            closeButton = close;
            scrollRect = listScrollRect;
            goButtonSprite = goSprite;
            claimButtonSprite = claimSprite;
            tabButtons = tabs;
            tabBackgrounds = tabImages;
            tabLabels = tabTitles;
            rows = rowViews;
            categories = taskCategories;
        }

        private void Awake()
        {
            ResolveRewardIcons();
            BindButtons();
            if (popupRoot != null)
                popupRoot.SetActive(false);
            SelectTab(0);
        }

        private void OnDestroy()
        {
            UnbindButtons();
        }

        private void Update()
        {
            // Popup mở qua 00:00 UTC thì tự reset; cũng cập nhật khi Daily Reward được nhận ở popup khác.
            if (popupRoot == null || !popupRoot.activeInHierarchy || Time.unscaledTime < refreshAt)
                return;

            refreshAt = Time.unscaledTime + 1f;
            RenderRows();
        }

        public void OpenPopup()
        {
            if (popupRoot == null)
                return;

            popupRoot.transform.SetAsLastSibling();
            popupRoot.SetActive(true);
            SelectTab(0);
        }

        public void ClosePopup()
        {
            PopupTransition.Close(popupRoot);
        }

        /// <summary>
        /// Builder cũ không gắn loại phần thưởng cho icon; suy ra từ layout đã biết:
        /// dòng "Login today" có Coin + Gem, dòng "Destroy 50 enemies" có Energy ở ô thứ hai.
        /// </summary>
        private void ResolveRewardIcons()
        {
            TaskPopupEntry[] daily = categories != null && categories.Length > 0 && categories[0] != null
                ? categories[0].entries
                : null;
            if (daily == null)
                return;

            foreach (TaskPopupEntry entry in daily)
            {
                if (entry == null || !entry.isDailyLoginReward)
                    continue;
                if (coinRewardIcon == null) coinRewardIcon = entry.rewardOneIcon;
                if (gemRewardIcon == null) gemRewardIcon = entry.rewardTwoIcon;
            }

            if (energyRewardIcon == null && daily.Length > 1 && daily[1] != null)
                energyRewardIcon = daily[1].rewardTwoIcon;
        }

        private void BindButtons()
        {
            if (openButton != null)
                openButton.onClick.AddListener(OpenPopup);
            if (closeButton != null)
                closeButton.onClick.AddListener(ClosePopup);

            if (tabButtons != null)
            {
                tabCallbacks = new UnityAction[tabButtons.Length];
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    int tabIndex = i;
                    tabCallbacks[i] = () => SelectTab(tabIndex);
                    if (tabButtons[i] != null)
                        tabButtons[i].onClick.AddListener(tabCallbacks[i]);
                }
            }

            BindActionButtons();
        }

        private void UnbindButtons()
        {
            if (openButton != null)
                openButton.onClick.RemoveListener(OpenPopup);
            if (closeButton != null)
                closeButton.onClick.RemoveListener(ClosePopup);

            if (tabButtons != null && tabCallbacks != null)
            {
                int count = Mathf.Min(tabButtons.Length, tabCallbacks.Length);
                for (int i = 0; i < count; i++)
                {
                    if (tabButtons[i] != null && tabCallbacks[i] != null)
                        tabButtons[i].onClick.RemoveListener(tabCallbacks[i]);
                }
            }
            tabCallbacks = null;

            foreach (KeyValuePair<Button, UnityAction> binding in actionCallbacks)
            {
                if (binding.Key != null)
                    binding.Key.onClick.RemoveListener(binding.Value);
            }
            actionCallbacks.Clear();
        }

        private void SelectTab(int index)
        {
            int tabCount = tabButtons != null ? tabButtons.Length : 3;
            index = Mathf.Clamp(index, 0, Mathf.Max(0, tabCount - 1));
            selectedCategoryIndex = index;

            for (int i = 0; tabButtons != null && i < tabButtons.Length; i++)
            {
                bool selected = i == index;
                if (tabBackgrounds != null && i < tabBackgrounds.Length && tabBackgrounds[i] != null)
                {
                    Sprite sprite = selected ? selectedTabSprite : idleTabSprite;
                    if (sprite != null)
                    {
                        tabBackgrounds[i].sprite = sprite;
                        tabBackgrounds[i].color = Color.white;
                    }
                    else
                        tabBackgrounds[i].color = selected ? SelectedTabColor : IdleTabColor;
                }
                if (tabLabels != null && i < tabLabels.Length && tabLabels[i] != null)
                    tabLabels[i].color = selected ? Color.white : new Color32(183, 218, 255, 255);
            }

            EnsureRowCapacity(TaskCatalog.ForTab(index).Count);
            BindActionButtons();
            RenderRows();
            ResetScrollPosition();
        }

        /// <summary>Vẽ lại toàn bộ dòng của tab đang chọn theo tiến độ thật.</summary>
        private void RenderRows()
        {
            if (rows == null)
                return;

            IReadOnlyList<TaskDefinition> tasks = TaskCatalog.ForTab(selectedCategoryIndex);
            SaveManager save = SaveManager.Instance;

            for (int i = 0; i < rows.Length; i++)
            {
                TaskPopupRowView row = rows[i];
                if (row == null || row.root == null)
                    continue;

                TaskDefinition task = i < tasks.Count ? tasks[i] : null;
                row.root.SetActive(task != null);
                if (task == null)
                    continue;

                int progress = save != null ? Mathf.Min(save.GetTaskProgress(task), task.target) : 0;
                bool claimed = save != null && save.IsTaskClaimed(task);
                bool complete = progress >= task.target;

                if (row.icon != null)
                {
                    Sprite icon = GetIconForMetric(task.metric) ?? GetLayoutEntry(selectedCategoryIndex, i)?.icon;
                    if (icon != null)
                        row.icon.sprite = icon;
                }
                FitTitle(row);
                if (row.title != null)
                    row.title.text = task.isDailyLoginReward && save != null
                        ? $"Login Day {save.DailyLoginDayIndex + 1}/{DailyLoginRewards.Count}"
                        : task.title;

                if (row.progressFill != null)
                {
                    row.progressFill.fillAmount = claimed ? 1f : (float)progress / task.target;
                    Transform track = row.progressFill.transform.parent;
                    if (track != null && track.name == "Progress_Track")
                        track.gameObject.SetActive(true);
                }
                if (row.progressLabel != null)
                    row.progressLabel.text = string.Format(CultureInfo.InvariantCulture, "{0:N0}/{1:N0}",
                        claimed ? task.target : progress, task.target);

                GetRewards(task, save, out TaskReward rewardOne, out TaskReward rewardTwo);
                SetReward(row.rewardOneIcon, row.rewardOneAmount, rewardOne);
                SetReward(row.rewardTwoIcon, row.rewardTwoAmount, rewardTwo);

                RenderActionButton(row, complete, claimed);
            }
        }

        private readonly HashSet<TaskPopupRowView> fittedTitles = new HashSet<TaskPopupRowView>();

        /// <summary>
        /// Tên nhiệm vụ dài ("Destroy 500 enemies") không được chạm icon thưởng: chặn mép phải trước icon
        /// đầu tiên và cho chữ tự co tới 70%. Làm một lần cho mỗi dòng.
        /// </summary>
        private void FitTitle(TaskPopupRowView row)
        {
            TMP_Text title = row.title;
            if (title == null || !fittedTitles.Add(row))
                return;

            title.enableAutoSizing = true;
            title.fontSizeMax = title.fontSize;
            title.fontSizeMin = title.fontSize * 0.7f;
            if (row.rewardOneIcon == null)
                return;

            RectTransform titleRect = title.rectTransform;
            RectTransform icon = row.rewardOneIcon.rectTransform;
            Vector3 iconLeftWorld = icon.TransformPoint(new Vector3(icon.rect.xMin, 0f, 0f));
            float iconLeft = titleRect.parent.InverseTransformPoint(iconLeftWorld).x - 12f;
            float titleRight = titleRect.localPosition.x + titleRect.rect.xMax;
            if (titleRight > iconLeft)
                titleRect.offsetMax -= new Vector2(titleRight - iconLeft, 0f);
        }

        /// <summary>
        /// Icon theo loại chỉ số. Tab Weekly của layout khớp 1-1 với <see cref="TaskCatalog.Weekly"/>,
        /// nên dùng nó làm nguồn icon chuẩn: tránh việc dòng "Clear 1 stage" ở tab Daily
        /// hiện icon quảng cáo của dòng "Watch 1 Ad" cũ.
        /// </summary>
        private Sprite GetIconForMetric(TaskMetric metric)
        {
            IReadOnlyList<TaskDefinition> weekly = TaskCatalog.Weekly;
            for (int i = 0; i < weekly.Count; i++)
            {
                if (weekly[i].metric == metric)
                    return GetLayoutEntry(1, i)?.icon;
            }
            return null;
        }

        private TaskPopupEntry GetLayoutEntry(int categoryIndex, int rowIndex)
        {
            if (categories == null || categoryIndex < 0 || categoryIndex >= categories.Length)
                return null;

            TaskPopupEntry[] entries = categories[categoryIndex]?.entries;
            return entries != null && rowIndex >= 0 && rowIndex < entries.Length ? entries[rowIndex] : null;
        }

        private void BindActionButtons()
        {
            if (rows == null)
                return;

            foreach (TaskPopupRowView row in rows)
            {
                if (row == null || row.actionButton == null || actionCallbacks.ContainsKey(row.actionButton))
                    continue;

                TaskPopupRowView capturedRow = row;
                UnityAction callback = () => HandleActionClick(capturedRow);
                actionCallbacks.Add(row.actionButton, callback);
                row.actionButton.onClick.AddListener(callback);
            }
        }

        /// <summary>
        /// Nút của dòng: đã xong -> nhận thưởng; chưa xong -> "GO" đóng popup để người chơi vào trận.
        /// </summary>
        private void HandleActionClick(TaskPopupRowView row)
        {
            int rowIndex = rows != null ? Array.IndexOf(rows, row) : -1;
            IReadOnlyList<TaskDefinition> tasks = TaskCatalog.ForTab(selectedCategoryIndex);
            if (rowIndex < 0 || rowIndex >= tasks.Count)
                return;

            TaskDefinition task = tasks[rowIndex];
            SaveManager save = SaveManager.Instance;
            if (save == null || save.IsTaskClaimed(task))
                return;

            if (!save.IsTaskComplete(task))
            {
                ClosePopup();
                return;
            }

            GetRewards(task, save, out TaskReward rewardOne, out TaskReward rewardTwo);
            if (save.TryClaimTask(task))
            {
                AudioManager.Play(SfxCue.Reward);
                Toast.Show("Reward claimed!\n" + DescribeReward(rewardOne) +
                           (rewardTwo.amount > 0 ? "   " + DescribeReward(rewardTwo) : string.Empty),
                    ToastKind.Success);
            }

            RenderRows();
        }

        /// <summary>Phần thưởng hiển thị: dòng "Login today" lấy theo ngày hiện tại của lịch 7 ngày.</summary>
        private static void GetRewards(TaskDefinition task, SaveManager save, out TaskReward one, out TaskReward two)
        {
            if (task.isDailyLoginReward && save != null)
            {
                DailyLoginRewards.Day today = save.TodayDailyLoginReward;
                one = TaskReward.Coins(today.Coins);
                two = TaskReward.Gems(today.Gems);
                return;
            }

            one = task.rewardOne;
            two = task.rewardTwo;
        }

        private static string DescribeReward(TaskReward reward)
        {
            string unit = reward.type == TaskRewardType.Gems ? "Gems"
                : reward.type == TaskRewardType.Energy ? "Energy" : "Coins";
            return $"+{reward.amount.ToString("N0", CultureInfo.InvariantCulture)} {unit}";
        }

        private void RenderActionButton(TaskPopupRowView row, bool complete, bool claimed)
        {
            bool canClaim = complete && !claimed;
            if (row.actionLabel != null)
                row.actionLabel.text = claimed ? ClaimedLabel : canClaim ? ClaimLabel : GoLabel;

            if (row.actionButton != null)
            {
                row.actionButton.interactable = !claimed;
                if (row.actionButton.image != null)
                {
                    if (goButtonSprite != null)
                        row.actionButton.image.sprite = canClaim && claimButtonSprite != null ? claimButtonSprite : goButtonSprite;
                    row.actionButton.image.type = Image.Type.Simple;
                    row.actionButton.image.preserveAspect = false;
                    row.actionButton.image.color = claimed ? (Color)DisabledActionColor : Color.white;
                }
            }

            if (row.actionFace != null)
                row.actionFace.enabled = false;
        }

        private void SetReward(Image icon, TMP_Text amount, TaskReward reward)
        {
            Sprite sprite = null;
            switch (reward.type)
            {
                case TaskRewardType.Coins: sprite = coinRewardIcon; break;
                case TaskRewardType.Gems: sprite = gemRewardIcon; break;
                case TaskRewardType.Energy: sprite = energyRewardIcon; break;
            }

            bool visible = reward.type != TaskRewardType.None && reward.amount > 0;
            if (icon != null)
            {
                icon.sprite = sprite;
                icon.gameObject.SetActive(visible && sprite != null);
            }

            if (amount != null)
            {
                amount.text = visible ? "x" + reward.amount.ToString("N0", CultureInfo.InvariantCulture) : string.Empty;
                amount.gameObject.SetActive(visible);
            }
        }

        private void EnsureRowCapacity(int requiredCount)
        {
            if (rows == null || rows.Length == 0 || rows[0] == null || requiredCount <= rows.Length)
                return;

            List<TaskPopupRowView> expandedRows = new List<TaskPopupRowView>(rows);
            TaskPopupRowView template = rows[0];
            Transform parent = scrollRect != null && scrollRect.content != null
                ? scrollRect.content
                : template.transform.parent;

            while (expandedRows.Count < requiredCount)
            {
                GameObject clone = Instantiate(template.gameObject, parent, false);
                clone.name = "Task_Row_" + (expandedRows.Count + 1);
                TaskPopupRowView row = clone.GetComponent<TaskPopupRowView>();
                if (row == null)
                {
                    Destroy(clone);
                    break;
                }

                row.root = clone;
                expandedRows.Add(row);
            }

            rows = expandedRows.ToArray();
        }

        private void ResetScrollPosition()
        {
            if (scrollRect == null)
                return;

            scrollRect.StopMovement();
            Canvas.ForceUpdateCanvases();
            if (scrollRect.content != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
            scrollRect.verticalNormalizedPosition = 1f;
        }
    }
}
