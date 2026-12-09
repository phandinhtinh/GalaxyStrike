using System;
using System.Collections.Generic;
using GalaxyStrike.Data;
using GalaxyStrike.Save;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GalaxyStrike.UI.Home
{
    /// <summary>
    /// Popup Battle Pass: danh sách cuộn các mốc XP trong <see cref="BattlePassRewards"/>.
    /// Scene chỉ có sẵn vài dòng mốc; khi mở lần đầu, các dòng đó được chuyển vào một ScrollRect
    /// và nhân bản dòng đầu cho đủ số mốc. Thanh XP hiện tiến độ tới mốc kế tiếp.
    /// </summary>
    public sealed class BattlePassPopupController : MonoBehaviour
    {
        [Serializable]
        private sealed class TierView
        {
            public Button claimButton;
            public TMP_Text claimLabel;
            public TMP_Text milestoneLabel;
            public TMP_Text rewardLabel;
            [NonSerialized] public Image icon;
            [NonSerialized] public RectTransform root;
            [NonSerialized] public Button premiumButton;
            [NonSerialized] public TMP_Text premiumLabel;
            [NonSerialized] public TMP_Text premiumReward;
            [NonSerialized] public Image premiumIcon;
            [NonSerialized] public Image premiumCard;
            [NonSerialized] public Image node;
            [NonSerialized] public TMP_Text nodeText;
        }

        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Image xpFill;
        [SerializeField] private TMP_Text xpLabel;
        [SerializeField] private Sprite inactiveClaimSprite;
        [SerializeField] private TierView[] tiers;
        [SerializeField] private Sprite gemIcon;
        [SerializeField] private Sprite energyIcon;

        private const float RowSpacing = 16f;
        private const float ListTop = 172f;     // dưới thanh XP + hàng tiêu đề FREE/PREMIUM
        private const float RowHeight = 192f;
        private const float CellOffset = 190f;  // tâm thẻ Free = -190, thẻ Premium = +190 (nút mốc ở giữa)
        private const float CardWidth = 288f;
        private static readonly Color NodeIdle = new Color(0.35f, 0.45f, 0.6f);
        private static readonly Color NodeReached = new Color(0.3f, 0.9f, 1f);
        private static readonly Color PremiumGold = new Color(1f, 0.8f, 0.25f);
        private const float ListBottom = -350f; // chừa chỗ cho dòng gợi ý + nút mở Premium

        private readonly List<TierView> views = new List<TierView>();
        private Sprite readyClaimSprite;
        private Sprite coinIcon;
        private ScrollRect scroll;
        private TMP_Text seasonTitle;
        private TMP_Text seasonHint;
        private float refreshAt;
        private Button unlockButton;
        private TMP_Text unlockLabel;

        private void Awake()
        {
            if (tiers.Length > 0)
            {
                readyClaimSprite = tiers[0].claimButton.image.sprite;
                Transform icon = tiers[0].claimButton.transform.parent.Find("Coin_Icon");
                coinIcon = icon != null ? icon.GetComponent<Image>().sprite : null;
            }
            BuildList();

            // Nhãn "ACCOUNT XP" và dòng gợi ý dưới cùng chuyển thành thông tin mùa.
            Transform frame = xpLabel != null ? xpLabel.transform.parent : null;
            seasonTitle = frame != null ? frame.Find("Progress_Title")?.GetComponent<TMP_Text>() : null;
            seasonHint = frame != null ? frame.Find("Hint")?.GetComponent<TMP_Text>() : null;
            if (seasonTitle != null)
            {
                seasonTitle.textWrappingMode = TextWrappingModes.NoWrap;
                seasonTitle.overflowMode = TextOverflowModes.Overflow;
            }
            if (seasonHint != null)
            {
                seasonHint.enableAutoSizing = true;
                seasonHint.fontSizeMin = 20f;
                seasonHint.fontSizeMax = seasonHint.fontSize;
            }
            BuildPremiumHeader();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                Close();
            else if (Time.unscaledTime >= refreshAt)
                Refresh(); // đếm ngược thời gian còn lại của mùa
        }

        public void Open()
        {
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            Refresh();
            ScrollToCurrentTier();
            closeButton.Select();
        }

        public void Close()
        {
            PopupTransition.Close(gameObject);
            openButton.Select();
        }

        public void ClaimTier(int index) => Claim(index, false);

        private void Claim(int index, bool premium)
        {
            if (!isActiveAndEnabled || index < 0 || index >= views.Count)
                return;
            Button button = premium ? views[index].premiumButton : views[index].claimButton;
            if (button == null || !button.interactable)
                return;

            bool granted = SaveManager.Instance.TryClaimBattlePassTier(index, premium);
            if (granted)
            {
                AudioManager.Play(SfxCue.Reward);
                IReadOnlyList<BattlePassRewards.Tier> track = premium ? BattlePassRewards.PremiumTiers : BattlePassRewards.Tiers;
                Toast.Show($"{(premium ? "Premium t" : "T")}ier {index + 1} reward claimed!\n+{DescribeReward(track[index], "   +")}",
                    ToastKind.Success);
            }

            Refresh();
            if (granted)
                closeButton.Select();
            else if (button.interactable)
                (premium ? views[index].premiumLabel : views[index].claimLabel).text = "RETRY";
        }

        private void UnlockPremium()
        {
            SaveManager save = SaveManager.Instance;
            if (save.IsBattlePassPremium)
                return;
            if (save.TryUnlockBattlePassPremium())
            {
                AudioManager.Play(SfxCue.Reward);
                Toast.Show("Premium Pass unlocked!", ToastKind.Success);
            }
            else
                Toast.NotEnough(true, BattlePassRewards.PremiumCostGems, save.Gems, "Premium Pass");
            Refresh();
        }

        private void Refresh()
        {
            refreshAt = Time.unscaledTime + 1f;
            SaveManager save = SaveManager.Instance;
            IReadOnlyList<BattlePassRewards.Tier> all = BattlePassRewards.Tiers;
            int xp = save.BattlePassXp;
            int season = save.BattlePassSeason;
            if (seasonTitle != null)
                seasonTitle.text = $"SEASON {season} XP";
            if (seasonHint != null)
                seasonHint.text = $"Season {season} ends in {FormatTimeLeft(save.BattlePassTimeLeft)} · Earn XP in battles";

            // Tiến độ tới mốc kế tiếp chưa đạt (đạt hết thì hiện đầy).
            int next = all.Count - 1;
            for (int i = 0; i < all.Count; i++)
            {
                if (xp < all[i].RequiredExperience)
                {
                    next = i;
                    break;
                }
            }
            int target = all[next].RequiredExperience;
            int from = next > 0 && xp < target ? all[next - 1].RequiredExperience : 0;
            int shown = Mathf.Min(xp, target);
            xpLabel.text = xp >= all[all.Count - 1].RequiredExperience
                ? $"{xp:N0} XP  ·  MAX"
                : $"{shown:N0} / {target:N0} XP";
            xpFill.fillAmount = target > from ? Mathf.Clamp01((float)(shown - from) / (target - from)) : 1f;

            bool premium = save.IsBattlePassPremium;
            if (unlockButton != null)
            {
                unlockButton.gameObject.SetActive(!premium);
                unlockLabel.text = $"UNLOCK PREMIUM  ·  {BattlePassRewards.PremiumCostGems} GEMS";
            }
            for (int i = 0; i < views.Count && i < all.Count; i++)
            {
                BattlePassRewards.Tier tier = all[i];
                TierView view = views[i];
                bool claimed = save.IsBattlePassTierClaimed(i);
                bool unlocked = xp >= tier.RequiredExperience;
                view.milestoneLabel.text = $"{tier.RequiredExperience:N0} XP";
                if (view.node != null) view.node.color = unlocked ? NodeReached : NodeIdle;
                if (view.premiumButton != null && i < BattlePassRewards.PremiumTiers.Count)
                {
                    BattlePassRewards.Tier pTier = BattlePassRewards.PremiumTiers[i];
                    bool pClaimed = save.IsBattlePassTierClaimed(i, true);
                    view.premiumReward.text = DescribeReward(pTier, " + ").ToUpperInvariant();
                    view.premiumButton.interactable = premium && unlocked && !pClaimed;
                    view.premiumLabel.text = !premium ? "PREMIUM" : pClaimed ? "CLAIMED" : unlocked ? "CLAIM" : "LOCKED";
                    if (inactiveClaimSprite != null)
                        view.premiumButton.image.sprite = view.premiumButton.interactable ? readyClaimSprite : inactiveClaimSprite;
                    Sprite pIcon = IconFor(pTier);
                    if (pIcon != null) view.premiumIcon.sprite = pIcon;
                    view.premiumIcon.color = pClaimed || !premium ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
                    view.premiumCard.color = premium ? PremiumGold : new Color(0.55f, 0.5f, 0.4f);
                }
                view.rewardLabel.text = DescribeReward(tier, " + ").ToUpperInvariant();
                view.claimButton.interactable = unlocked && !claimed;
                view.claimLabel.text = claimed ? "CLAIMED" : unlocked ? "CLAIM" : "LOCKED";
                if (inactiveClaimSprite != null)
                    view.claimButton.image.sprite = view.claimButton.interactable ? readyClaimSprite : inactiveClaimSprite;
                if (view.icon != null)
                {
                    Sprite icon = IconFor(tier);
                    if (icon != null)
                        view.icon.sprite = icon;
                    view.icon.color = claimed ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
                }
            }
        }

        private static string FormatTimeLeft(TimeSpan left)
        {
            if (left.TotalDays >= 1)
                return $"{(int)left.TotalDays}d {left.Hours}h";
            if (left.TotalHours >= 1)
                return $"{left.Hours}h {left.Minutes}m";
            return $"{Math.Max(1, left.Minutes)}m";
        }

        private Sprite IconFor(BattlePassRewards.Tier tier)
        {
            if (tier.Coins <= 0 && tier.Gems > 0 && gemIcon != null)
                return gemIcon;
            if (tier.Coins <= 0 && tier.Energy > 0 && energyIcon != null)
                return energyIcon;
            return coinIcon;
        }

        private static string DescribeReward(BattlePassRewards.Tier tier, string separator)
        {
            var parts = new List<string>(3);
            if (tier.Coins > 0) parts.Add($"{tier.Coins:N0} Coins");
            if (tier.Gems > 0) parts.Add($"{tier.Gems:N0} Gems");
            if (tier.Energy > 0) parts.Add($"{tier.Energy:N0} Energy");
            return string.Join(separator, parts);
        }

        /// <summary>Cuộn tới mốc có thể nhận đầu tiên (hoặc mốc chưa mở đầu tiên).</summary>
        private void ScrollToCurrentTier()
        {
            if (scroll == null || views.Count == 0)
                return;

            SaveManager save = SaveManager.Instance;
            int focus = -1;
            for (int i = 0; i < views.Count && focus < 0; i++)
            {
                if (!save.IsBattlePassTierClaimed(i) || (save.IsBattlePassPremium && !save.IsBattlePassTierClaimed(i, true)))
                    focus = i;
            }
            if (focus < 0)
                focus = views.Count - 1;

            Canvas.ForceUpdateCanvases();
            RectTransform content = scroll.content;
            float viewport = ((RectTransform)scroll.viewport).rect.height;
            float max = Mathf.Max(0f, content.rect.height - viewport);
            float rowY = -views[focus].root.anchoredPosition.y - views[focus].root.rect.height * 0.5f;
            float y = Mathf.Clamp(rowY - RowSpacing, 0f, max);
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, y);
            scroll.velocity = Vector2.zero;
        }

        private void BuildList()
        {
            if (tiers == null || tiers.Length == 0)
                return;

            var template = (RectTransform)tiers[0].claimButton.transform.parent;
            var frame = (RectTransform)template.parent;
            template.sizeDelta = new Vector2(template.sizeDelta.x, RowHeight);

            // Vùng cuộn
            var viewportGo = new GameObject("Tier_Scroll", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(RectMask2D), typeof(ScrollRect));
            var viewportRect = (RectTransform)viewportGo.transform;
            viewportRect.SetParent(frame, false);
            viewportRect.SetSiblingIndex(template.GetSiblingIndex());
            float width = template.rect.width + 24f;
            viewportRect.anchoredPosition = new Vector2(0f, (ListTop + ListBottom) * 0.5f);
            viewportRect.sizeDelta = new Vector2(width, ListTop - ListBottom);
            var hitArea = viewportGo.GetComponent<Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0f); // chỉ để bắt thao tác kéo

            var contentGo = new GameObject("Tier_Content", typeof(RectTransform));
            var content = (RectTransform)contentGo.transform;
            content.SetParent(viewportRect, false);
            content.anchorMin = new Vector2(0.5f, 1f);
            content.anchorMax = new Vector2(0.5f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;

            scroll = viewportGo.GetComponent<ScrollRect>();
            scroll.viewport = viewportRect;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;

            // Các dòng có sẵn trong scene + nhân bản dòng đầu cho đủ số mốc.
            var rows = new List<RectTransform>();
            foreach (TierView existing in tiers)
                rows.Add((RectTransform)existing.claimButton.transform.parent);
            for (int i = rows.Count; i < BattlePassRewards.Tiers.Count; i++)
            {
                RectTransform clone = Instantiate(template, content);
                clone.name = "Tier_" + (i + 1);
                rows.Add(clone);
            }

            float rowHeight = template.rect.height;
            float y = -RowSpacing * 0.5f;
            for (int i = 0; i < rows.Count; i++)
            {
                RectTransform row = rows[i];
                bool used = i < BattlePassRewards.Tiers.Count;
                row.gameObject.SetActive(used);
                if (!used)
                    continue;

                row.SetParent(content, false);
                row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, y);
                y -= rowHeight + RowSpacing;

                views.Add(CreateView(row, i));
            }
            content.sizeDelta = new Vector2(width, -y - RowSpacing * 0.5f);

            // Đường nối các nút mốc (sau lưng các hàng).
            if (views.Count > 1)
            {
                var line = new GameObject("Tier_Line", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var lineRect = (RectTransform)line.transform;
                lineRect.SetParent(content, false);
                lineRect.SetAsFirstSibling();
                lineRect.anchorMin = lineRect.anchorMax = lineRect.pivot = new Vector2(0.5f, 1f);
                float first = views[0].root.anchoredPosition.y - rowHeight * 0.5f + 14f;
                float last = views[views.Count - 1].root.anchoredPosition.y - rowHeight * 0.5f + 14f;
                lineRect.anchoredPosition = new Vector2(0f, first);
                lineRect.sizeDelta = new Vector2(8f, first - last);
                var lineImage = line.GetComponent<Image>();
                lineImage.color = new Color(0.3f, 0.9f, 1f, 0.35f);
                lineImage.raycastTarget = false;
            }
        }

        private TierView CreateView(RectTransform row, int index)
        {
            var view = new TierView
            {
                root = row,
                claimButton = row.Find("Claim_Button").GetComponent<Button>(),
                milestoneLabel = row.Find("Milestone").GetComponent<TMP_Text>(),
                rewardLabel = row.Find("Reward").GetComponent<TMP_Text>()
            };
            view.claimLabel = view.claimButton.transform.Find("Label").GetComponent<TMP_Text>();
            Transform icon = row.Find("Coin_Icon");
            view.icon = icon != null ? icon.GetComponent<Image>() : null;

            // Hàng: thẻ Free | nút mốc ở giữa (số tier + XP) | thẻ Premium; nền hàng ẩn để thấy đường nối.
            row.sizeDelta = new Vector2(row.sizeDelta.x, RowHeight);
            var rowImage = row.GetComponent<Image>();
            Sprite cardSprite = rowImage != null ? rowImage.sprite : null;
            if (rowImage != null) rowImage.enabled = false;

            Image freeCard = MakeCard(row, "Free_Card", cardSprite, -CellOffset, Color.white);
            freeCard.transform.SetAsFirstSibling();
            view.node = MakeCard(row, "Node", cardSprite, 0f, NodeIdle);
            Place((RectTransform)view.node.transform, new Vector2(0f, 14f), new Vector2(84f, 84f));
            view.nodeText = Instantiate(view.milestoneLabel, view.node.transform);
            view.nodeText.name = "Number";
            Place(view.nodeText.rectTransform, Vector2.zero, new Vector2(76f, 60f));
            view.nodeText.alignment = TextAlignmentOptions.Center;
            view.nodeText.text = (index + 1).ToString();
            Place(view.milestoneLabel.rectTransform, new Vector2(0f, -50f), new Vector2(124f, 32f));
            view.milestoneLabel.alignment = TextAlignmentOptions.Center;
            LayoutCell(view.icon != null ? (RectTransform)view.icon.transform : null, view.rewardLabel.rectTransform,
                (RectTransform)view.claimButton.transform, -CellOffset);

            view.premiumCard = MakeCard(row, "Premium_Card", cardSprite, CellOffset, PremiumGold);
            if (view.icon != null)
                view.premiumIcon = Instantiate(view.icon, row);
            view.premiumReward = Instantiate(view.rewardLabel, row);
            view.premiumReward.color = PremiumGold;
            view.premiumButton = Instantiate(view.claimButton, row);
            view.premiumIcon.name = "Premium_Icon";
            view.premiumReward.name = "Premium_Reward";
            view.premiumButton.name = "Premium_Button";
            view.premiumLabel = view.premiumButton.transform.Find("Label").GetComponent<TMP_Text>();
            LayoutCell((RectTransform)view.premiumIcon.transform, view.premiumReward.rectTransform,
                (RectTransform)view.premiumButton.transform, CellOffset);

            // Chữ mốc/phần thưởng có thể dài ("TIER 13 · 20,000 XP") -> tự thu nhỏ cho vừa.
            foreach (TMP_Text label in new[] { view.milestoneLabel, view.rewardLabel })
            {
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Overflow;
                label.enableAutoSizing = true;
            }
            view.milestoneLabel.fontSizeMin = 16f;
            view.milestoneLabel.fontSizeMax = 24f;
            view.nodeText.enableAutoSizing = false;
            view.nodeText.fontSize = 40f;
            view.nodeText.color = Color.white;
            foreach (TMP_Text reward in new[] { view.rewardLabel, view.premiumReward })
            {
                // Phần thưởng đôi ("3,000 COINS + 50 GEMS") xuống 2 dòng thay vì co quá nhỏ.
                reward.textWrappingMode = TextWrappingModes.Normal;
                reward.overflowMode = TextOverflowModes.Overflow;
                reward.enableAutoSizing = true;
                reward.fontSizeMin = 16f;
                reward.fontSizeMax = 28f;
                reward.alignment = TextAlignmentOptions.Left;
            }

            // Tắt callback cũ gắn trong scene (theo chỉ số cố định) rồi gắn lại theo chỉ số thật.
            Button.ButtonClickedEvent onClick = view.claimButton.onClick;
            for (int i = 0; i < onClick.GetPersistentEventCount(); i++)
                onClick.SetPersistentListenerState(i, UnityEventCallState.Off);
            onClick.RemoveAllListeners();
            int captured = index;
            onClick.AddListener(() => ClaimTier(captured));
            Button.ButtonClickedEvent premiumClick = view.premiumButton.onClick;
            for (int i = 0; i < premiumClick.GetPersistentEventCount(); i++)
                premiumClick.SetPersistentListenerState(i, UnityEventCallState.Off);
            premiumClick.RemoveAllListeners();
            premiumClick.AddListener(() => Claim(captured, true));
            return view;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static Image MakeCard(RectTransform row, string name, Sprite sprite, float x, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(row, false);
            Place(rect, new Vector2(x, 0f), new Vector2(CardWidth, RowHeight - 16f));
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2.2f; // viền mảnh hơn, thẻ không bị phồng như bong bóng
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // Thẻ: icon + phần thưởng ở trên, nút nhận ở dưới.
        private static void LayoutCell(RectTransform icon, RectTransform reward, RectTransform button, float x)
        {
            if (icon != null)
                Place(icon, new Vector2(x - 88f, 30f), new Vector2(72f, 72f));
            Place(reward, new Vector2(x + 34f, 30f), new Vector2(160f, 56f));
            Place(button, new Vector2(x, -30f), new Vector2(136f, 50f));
            // Nút capsule: giữ tỉ lệ ảnh để không bị kéo dẹt / tràn khỏi thẻ.
            if (button.TryGetComponent(out Image image))
                image.preserveAspect = true;
            if (button.Find("Label") is RectTransform label)
            {
                Place(label, new Vector2(0f, 2f), new Vector2(100f, 28f));
                if (label.TryGetComponent(out TMP_Text text))
                {
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 16f;
                    text.fontSizeMax = 20f;
                }
            }
        }

        /// <summary>Tiêu đề cột FREE / PREMIUM trên danh sách và nút mở Premium dưới cùng.</summary>
        private void BuildPremiumHeader()
        {
            if (seasonTitle == null || views.Count == 0)
                return;
            var frame = (RectTransform)seasonTitle.transform.parent;
            foreach ((string label, float x, Color color) in new[]
                         { ("FREE", -CellOffset, Color.white), ("PREMIUM", CellOffset, PremiumGold) })
            {
                TMP_Text header = Instantiate(seasonTitle, frame);
                header.name = label + "_Header";
                header.text = label;
                header.color = color;
                header.alignment = TextAlignmentOptions.Center;
                header.enableAutoSizing = true;
                header.fontSizeMin = 18f;
                header.fontSizeMax = 32f;
                Place(header.rectTransform, new Vector2(x, ListTop + 26f), new Vector2(280f, 40f));
            }

            unlockButton = Instantiate(views[0].claimButton, frame);
            unlockButton.name = "Premium_Unlock";
            unlockButton.image.sprite = readyClaimSprite;
            Place((RectTransform)unlockButton.transform, new Vector2(-20f, -452f), new Vector2(440f, 80f));
            if (seasonHint != null)
                seasonHint.rectTransform.anchoredPosition = new Vector2(0f, -382f);
            unlockLabel = unlockButton.transform.Find("Label").GetComponent<TMP_Text>();
            Place(unlockLabel.rectTransform, Vector2.zero, new Vector2(400f, 56f));
            unlockLabel.textWrappingMode = TextWrappingModes.NoWrap;
            unlockLabel.enableAutoSizing = true;
            unlockLabel.fontSizeMin = 20f;
            unlockLabel.fontSizeMax = 34f;
            unlockButton.onClick.RemoveAllListeners();
            unlockButton.onClick.AddListener(UnlockPremium);
            unlockButton.interactable = true;
        }
    }
}
