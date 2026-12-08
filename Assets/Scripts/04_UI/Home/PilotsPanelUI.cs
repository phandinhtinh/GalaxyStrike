using System.Collections.Generic;
using GalaxyStrike.Data;
using GalaxyStrike.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GalaxyStrike.UI.Home.SkillLabPanelUI;

namespace GalaxyStrike.UI.Home
{
    /// <summary>
    /// Bảng Phi công ở Home: bấm avatar trên TopBar để mở. Mỗi hàng một phi công:
    /// chọn / mở khoá (Coin hoặc Gem) / nâng cấp (Coin). Avatar hiện chân dung phi công đang chọn.
    /// </summary>
    public sealed class PilotsPanelUI : MonoBehaviour
    {
        private const string AvatarPath = "Canvas/SafeArea_Container/TopBar_Panel/PlayerProfile_Block/Avatar";
        private static readonly Color Gold = new Color(1f, 0.78f, 0.2f);
        private static readonly Color Muted = new Color(0.65f, 0.75f, 0.9f);
        private static readonly Color Green = new Color(0.45f, 1f, 0.55f);

        private sealed class Row
        {
            public int Id;
            public Image Portrait;
            public TextMeshProUGUI Info;
            public Button Select, Action;
            public TextMeshProUGUI SelectText, ActionText;
        }

        private readonly List<Row> rows = new List<Row>();
        private GameObject overlay;
        private TextMeshProUGUI walletText;
        private Image avatar;
        private PilotArtSO art;

        private void Start()
        {
            art = PilotArtSO.Load();
            GameObject avatarObject = GameObject.Find(AvatarPath);
            if (avatarObject == null)
            {
                Debug.LogWarning("[Pilots] Không tìm thấy Avatar trên TopBar để mở bảng Phi công.");
                return;
            }

            avatar = avatarObject.GetComponent<Image>();
            avatar.raycastTarget = true;
            Button button = avatarObject.GetComponent<Button>() ?? avatarObject.AddComponent<Button>();
            button.onClick.AddListener(Open);
            AddAvatarTag(avatar.rectTransform);
            SaveManager.Instance.OnDataChanged += Refresh;
            Refresh();
        }

        /// <summary>Nhãn "PILOTS" dưới avatar để người chơi biết bấm vào mở bảng Phi công.</summary>
        private static void AddAvatarTag(RectTransform avatarRect)
        {
            Image tag = AddImage(avatarRect, "Pilots_Tag", new Color(0.04f, 0.1f, 0.25f, 0.92f));
            RectTransform rect = tag.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            Place(rect, new Vector2(0f, 4f), new Vector2(108f, 30f));
            tag.gameObject.AddComponent<Outline>().effectColor = new Color(0.35f, 0.88f, 1f, 0.9f);
            TextMeshProUGUI label = Text(rect, "PILOTS", 20f, Color.white);
            Anchor(label.rectTransform, Vector2.zero, Vector2.one);
        }

        private void OnDestroy()
        {
            if (SaveManager.Instance != null)
                SaveManager.Instance.OnDataChanged -= Refresh;
        }

        public void Open()
        {
            if (overlay == null)
                Build();
            if (overlay == null)
                return;

            Refresh();
            overlay.SetActive(true);
            overlay.transform.SetAsLastSibling();
        }

        private void Close() => PopupTransition.Close(overlay);

        private void Build()
        {
            Canvas root = FindFirstObjectByType<Canvas>()?.rootCanvas; // có thể trả về canvas lồng (vd TopBar_Panel)
            if (root == null) return;
            root = root.rootCanvas;

            Transform baked = root.transform.Find("Pilots_Overlay"); // bản nướng sẵn trong scene để chỉnh bố cục
            RectTransform rootRect = Rect(root.transform, "Pilots_Overlay");
            Anchor(rootRect, Vector2.zero, Vector2.one);
            overlay = rootRect.gameObject;
            Canvas canvas = overlay.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 400;
            overlay.AddComponent<GraphicRaycaster>();
            Image dim = overlay.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.07f, 0.85f);

            Image frame = AddImage(rootRect, "Frame", Color.white);
            frame.sprite = LoadSliced("BackpackPanelFrame", 0.14f, 0.1f);
            frame.type = Image.Type.Sliced;
            if (frame.sprite == null) frame.color = new Color(0.02f, 0.08f, 0.2f);
            Place(frame.rectTransform, Vector2.zero, new Vector2(1000f, 1720f));
            RectTransform panel = frame.rectTransform;

            Place(Text(panel, "PILOTS", 64f, Color.white).rectTransform, new Vector2(0f, 776f), new Vector2(600f, 90f));
            walletText = Text(panel, "", 40f, Gold);
            Place(walletText.rectTransform, new Vector2(0f, 705f), new Vector2(800f, 52f));

            Button close = AddButton(panel, "Close", Color.white);
            close.image.sprite = LoadSliced("BackpackCloseButton", 0f, 0f);
            if (close.image.sprite == null) close.image.color = new Color(0.9f, 0.2f, 0.2f);
            Place(close.image.rectTransform, new Vector2(440f, 810f), new Vector2(110f, 110f));
            close.onClick.AddListener(Close);

            Sprite slot = LoadSliced("BackpackItemSlot", 0.15f, 0.15f, 500f);
            Sprite tab = LoadSliced("BackpackTabActive", 0.12f, 0.22f, 500f);
            for (int i = 0; i < PilotCatalog.Count; i++)
                rows.Add(BuildRow(panel, i, new Vector2(0f, 480f - i * 340f), slot, tab));

            BakedLayout.Apply(baked, rootRect);
            PopupTransition.Attach(overlay, panel);
            overlay.SetActive(false);
        }

        private Row BuildRow(RectTransform panel, int id, Vector2 position, Sprite slot, Sprite tab)
        {
            PilotCatalog.Pilot pilot = PilotCatalog.All[id];
            Image back = AddImage(panel, "Pilot_" + pilot.Name, Color.white);
            back.sprite = slot;
            back.type = Image.Type.Sliced;
            if (slot == null) back.color = new Color(0.05f, 0.12f, 0.3f);
            Place(back.rectTransform, position, new Vector2(900f, 320f));
            RectTransform row = back.rectTransform;

            Image portrait = AddImage(row, "Portrait", Color.white);
            portrait.sprite = art != null ? art.Portrait(id) : null;
            portrait.preserveAspect = true;
            if (portrait.sprite == null) portrait.color = new Color(0.2f, 0.3f, 0.5f);
            Place(portrait.rectTransform, new Vector2(-305f, 0f), new Vector2(270f, 290f));

            TextMeshProUGUI name = Text(row, $"{pilot.Name}  <size=30><color=#A9B8D0>{pilot.Title}</color></size>", 46f, Color.white);
            name.alignment = TextAlignmentOptions.MidlineLeft;
            Place(name.rectTransform, new Vector2(120f, 105f), new Vector2(560f, 60f));

            TextMeshProUGUI info = Text(row, "", 30f, Muted);
            info.fontStyle = FontStyles.Normal;
            info.alignment = TextAlignmentOptions.MidlineLeft;
            Place(info.rectTransform, new Vector2(120f, 25f), new Vector2(560f, 80f));

            Button select = AddButton(row, "Select", Color.white);
            select.image.sprite = tab;
            select.image.type = Image.Type.Sliced;
            Place(select.image.rectTransform, new Vector2(-15f, -95f), new Vector2(250f, 96f));
            TextMeshProUGUI selectText = Text(select.transform, "", 30f, Color.white);
            Anchor(selectText.rectTransform, Vector2.zero, Vector2.one);
            select.onClick.AddListener(() => SaveManager.Instance.SelectPilot(id));

            Button action = AddButton(row, "Action", Color.white);
            action.image.sprite = tab;
            action.image.type = Image.Type.Sliced;
            Place(action.image.rectTransform, new Vector2(270f, -95f), new Vector2(270f, 96f));
            TextMeshProUGUI actionText = Text(action.transform, "", 28f, Color.white);
            Anchor(actionText.rectTransform, Vector2.zero, Vector2.one);
            actionText.margin = ButtonTextMargin; // chữ 2 dòng không chạm viền khung nút
            action.onClick.AddListener(() => UnlockOrUpgrade(id));

            return new Row { Id = id, Portrait = portrait, Info = info, Select = select, SelectText = selectText, Action = action, ActionText = actionText };
        }

        private void UnlockOrUpgrade(int id)
        {
            SaveManager save = SaveManager.Instance;
            int level = save.GetPilotLevel(id);
            PilotCatalog.Pilot pilot = PilotCatalog.All[id];
            if (level == 0)
            {
                if (save.TryUnlockPilot(id))
                {
                    AudioManager.Play(SfxCue.Reward);
                    Toast.Show(pilot.Name + " JOINED YOUR CREW", ToastKind.Success);
                }
                else
                {
                    bool gems = pilot.UnlockGems > 0;
                    Toast.NotEnough(gems, gems ? pilot.UnlockGems : pilot.UnlockCoins, gems ? save.Gems : save.Coins);
                }
            }
            else if (save.TryUpgradePilot(id))
            {
                AudioManager.Play(SfxCue.Reward);
                Toast.Show($"{pilot.Name} LV {level + 1}", ToastKind.Success);
            }
            else if (level < PilotCatalog.MaxLevel)
            {
                Toast.NotEnough(false, PilotCatalog.UpgradeCost(level), save.Coins);
            }
        }

        /// <summary>Mốc kế tiếp chỉ số tăng (HP/ATK chỉ tăng sau vài level).</summary>
        private static string NextStep(PilotCatalog.Stat stat, int level)
        {
            float current = PilotCatalog.StatValue(stat, level);
            for (int next = level + 1; next <= PilotCatalog.MaxLevel; next++)
            {
                float value = PilotCatalog.StatValue(stat, next);
                if (value > current)
                    return $"{PilotCatalog.Describe(stat, value)} at LV {next}";
            }
            return "";
        }

        private void Refresh()
        {
            SaveManager save = SaveManager.Instance;
            Sprite selected = art != null ? art.Portrait(save.SelectedPilot) : null;
            if (avatar != null && selected != null)
            {
                avatar.sprite = selected;
                avatar.preserveAspect = true;
            }

            if (overlay == null) return;
            walletText.text = $"COINS  {save.Coins:N0}     <color=#D9A6FF>GEMS  {save.Gems:N0}</color>";

            foreach (Row row in rows)
            {
                PilotCatalog.Pilot pilot = PilotCatalog.All[row.Id];
                int level = save.GetPilotLevel(row.Id);
                bool unlocked = level > 0;
                bool maxed = level >= PilotCatalog.MaxLevel;
                bool inUse = save.SelectedPilot == row.Id;

                row.Portrait.color = unlocked ? Color.white : new Color(0.2f, 0.2f, 0.26f);
                string now = PilotCatalog.Describe(pilot.Stat, PilotCatalog.StatValue(pilot.Stat, Mathf.Max(1, level)));
                row.Info.text = !unlocked
                    ? $"LOCKED   <color=#FFC733>{now}</color>"
                    : maxed
                        ? $"LV {level}/{PilotCatalog.MaxLevel}   <color=#FFC733>{now}</color>"
                        : $"LV {level}/{PilotCatalog.MaxLevel}   <color=#FFC733>{now}</color>\n<size=24>{NextStep(pilot.Stat, level)}</size>";

                // Khoá: chỉ còn nút UNLOCK (nút LOCKED cạnh nó chỉ lặp lại thông tin).
                row.Select.gameObject.SetActive(unlocked);
                row.Action.image.rectTransform.anchoredPosition = new Vector2(unlocked ? 270f : 120f, -95f);
                row.Select.interactable = unlocked && !inUse;
                row.SelectText.text = inUse ? "IN USE" : unlocked ? "SELECT" : "LOCKED";
                row.SelectText.color = inUse ? Green : Color.white;

                int cost;
                bool canPay;
                if (!unlocked)
                {
                    bool gems = pilot.UnlockGems > 0;
                    cost = gems ? pilot.UnlockGems : pilot.UnlockCoins;
                    canPay = gems ? save.Gems >= cost : save.Coins >= cost;
                    row.ActionText.text = $"UNLOCK\n<color={(gems ? "#D9A6FF" : "#FFE066")}>{cost:N0} {(gems ? "GEMS" : "COINS")}</color>";
                }
                else
                {
                    cost = PilotCatalog.UpgradeCost(level);
                    canPay = save.Coins >= cost;
                    row.ActionText.text = maxed ? "MAX" : $"UPGRADE\n<color=#FFE066>{cost:N0}</color>";
                }
                row.Action.interactable = !maxed;
                row.ActionText.color = !maxed && !canPay ? new Color(1f, 0.55f, 0.55f) : Color.white;
            }
        }
    }
}
