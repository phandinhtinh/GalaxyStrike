using System.Collections.Generic;
using GalaxyStrike.Data;
using GalaxyStrike.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GalaxyStrike.UI.Home
{
    /// <summary>
    /// Bảng Equipment: 4 ô đang mặc, tổng chỉ số, kho đồ dạng lưới và bảng chi tiết để
    /// Mặc / Nâng cấp / Gộp. Nút mở được thêm vào tab Upgrade. Dựng bằng code, dùng lại khung Backpack.
    /// </summary>
    public sealed class EquipmentPanelUI : MonoBehaviour
    {
        private const float CellSize = 165f;
        private static readonly Color Muted = new Color(0.65f, 0.75f, 0.9f);
        private static readonly Color Gold = new Color(1f, 0.78f, 0.2f);
        private static readonly Color[] RarityColors =
        {
            new Color(0.78f, 0.82f, 0.88f),
            new Color(0.25f, 0.62f, 1f),
            new Color(0.72f, 0.38f, 1f),
            new Color(1f, 0.62f, 0.15f),
        };

        public static Color RarityColor(GearCatalog.Rarity rarity) => RarityColors[(int)rarity];

        private sealed class Cell
        {
            public Button Button;
            public Image Frame;
            public Image Icon;
            public TextMeshProUGUI Level;
        }

        private GearArtSO art;
        private Sprite slotSprite, tabSprite;
        private GameObject overlay, detail;
        private TextMeshProUGUI coinsText, statsText, inventoryTitle, emptyText;
        private RectTransform gridContent;
        private readonly Cell[] equippedCells = new Cell[GearCatalog.SlotCount];
        private readonly List<Cell> gridCells = new List<Cell>();

        private Cell detailCell;
        private TextMeshProUGUI detailName, detailInfo, detailStat;
        private Button equipButton, upgradeButton, mergeButton;
        private TextMeshProUGUI equipText, upgradeText, mergeText;
        private int detailUid;

        private void Start()
        {
            art = GearArtSO.Load();
            slotSprite = LoadSliced("BackpackItemSlot", 0.15f, 0.15f, 500f);
            tabSprite = LoadSliced("BackpackTabActive", 0.12f, 0.22f, 500f);
            AddEntryButton();
        }

        private void OnDestroy()
        {
            if (SaveManager.Instance != null)
                SaveManager.Instance.OnDataChanged -= Refresh;
        }

        private void AddEntryButton()
        {
            var upgrade = FindFirstObjectByType<UpgradePanelUI>(FindObjectsInactive.Include);
            if (upgrade == null)
            {
                Debug.LogWarning("[Equipment] Không tìm thấy Upgrade_Panel để thêm nút Equipment.");
                return;
            }

            // The Upgrade layout builder places a styled entry button in the scene; reuse it when present.
            Transform existing = upgrade.transform.Find("Equipment_Button");
            Button styled = existing != null ? existing.GetComponent<Button>() : null;
            if (styled != null)
            {
                styled.onClick.AddListener(Open);
                return;
            }

            Button entry = AddButton(upgrade.transform, "Equipment_Button", Color.white);
            entry.image.sprite = tabSprite;
            entry.image.type = Image.Type.Sliced;
            RectTransform rect = entry.image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            // Cùng hàng với nhãn "UPGRADE DETAILS" (phần bên phải đang trống).
            Place(rect, new Vector2(285f, -1077f), new Vector2(400f, 96f));
            Place(Text(entry.transform, "EQUIPMENT", 40f, Color.white).rectTransform, Vector2.zero, new Vector2(360f, 86f));
            entry.onClick.AddListener(Open);
        }

        public void Open()
        {
            if (overlay == null)
                Build();
            if (overlay == null)
                return;

            detail.SetActive(false);
            Refresh();
            overlay.SetActive(true);
            overlay.transform.SetAsLastSibling();
        }

        // ---------------------------------------------------------------------
        // Dựng bảng
        // ---------------------------------------------------------------------

        private void Build()
        {
            Canvas root = FindFirstObjectByType<Canvas>()?.rootCanvas; // có thể trả về canvas lồng (vd TopBar_Panel)
            if (root == null) return;
            root = root.rootCanvas;

            Transform baked = root.transform.Find("Equipment_Overlay"); // bản nướng sẵn trong scene để chỉnh bố cục
            RectTransform rootRect = Rect(root.transform, "Equipment_Overlay");
            Anchor(rootRect, Vector2.zero, Vector2.one);
            overlay = rootRect.gameObject;
            Canvas canvas = overlay.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 400;
            overlay.AddComponent<GraphicRaycaster>();
            overlay.AddComponent<Image>().color = new Color(0.01f, 0.02f, 0.07f, 0.85f);

            Image frame = AddImage(rootRect, "Frame", Color.white);
            frame.sprite = LoadSliced("BackpackPanelFrame", 0.14f, 0.1f, 100f);
            frame.type = Image.Type.Sliced;
            if (frame.sprite == null) frame.color = new Color(0.02f, 0.08f, 0.2f);
            Place(frame.rectTransform, Vector2.zero, new Vector2(1000f, 1720f));
            RectTransform panel = frame.rectTransform;

            Place(Text(panel, "EQUIPMENT", 60f, Color.white).rectTransform, new Vector2(0f, 776f), new Vector2(600f, 90f));
            coinsText = Text(panel, "", 40f, Gold);
            Place(coinsText.rectTransform, new Vector2(0f, 705f), new Vector2(800f, 52f));

            Button close = AddButton(panel, "Close", Color.white);
            close.image.sprite = LoadSliced("BackpackCloseButton", 0f, 0f, 100f);
            if (close.image.sprite == null) close.image.color = new Color(0.9f, 0.2f, 0.2f);
            Place(close.image.rectTransform, new Vector2(440f, 810f), new Vector2(110f, 110f));
            close.onClick.AddListener(() => PopupTransition.Close(overlay));

            for (int i = 0; i < GearCatalog.SlotCount; i++)
            {
                float x = -345f + i * 230f;
                Cell cell = MakeCell(panel, new Vector2(x, 530f), 200f);
                int slot = i;
                cell.Button.onClick.AddListener(() => OpenEquipped(slot));
                equippedCells[i] = cell;
                Place(Text(panel, GearCatalog.SlotNames[i], 28f, Muted).rectTransform, new Vector2(x, 405f), new Vector2(210f, 40f));
            }

            statsText = Text(panel, "", 32f, Color.white);
            Place(statsText.rectTransform, new Vector2(0f, 335f), new Vector2(900f, 50f));

            inventoryTitle = Text(panel, "", 34f, Gold);
            inventoryTitle.alignment = TextAlignmentOptions.MidlineLeft;
            Place(inventoryTitle.rectTransform, new Vector2(0f, 270f), new Vector2(880f, 50f));

            BuildGrid(panel);
            emptyText = Text(panel, "No spare gear yet.\nOpen Loot Boxes or clear stages to find more.", 32f, Muted);
            Place(emptyText.rectTransform, new Vector2(0f, -150f), new Vector2(800f, 140f));

            BuildDetail(rootRect);
            BakedLayout.Apply(baked, rootRect);
            PopupTransition.Attach(overlay, panel);
            overlay.SetActive(false);
            SaveManager.Instance.OnDataChanged += Refresh;
        }

        private void BuildGrid(RectTransform panel)
        {
            RectTransform view = Rect(panel, "Inventory_View");
            Place(view, new Vector2(0f, -300f), new Vector2(900f, 1060f));
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);

            gridContent = Rect(view, "Content");
            gridContent.anchorMin = new Vector2(0f, 1f);
            gridContent.anchorMax = new Vector2(1f, 1f);
            gridContent.pivot = new Vector2(0.5f, 1f);
            gridContent.offsetMin = gridContent.offsetMax = Vector2.zero;
            var grid = gridContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CellSize, CellSize);
            grid.spacing = new Vector2(14f, 14f);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            gridContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = gridContent;
            scroll.horizontal = false;
            scroll.viewport = view;
            scroll.movementType = ScrollRect.MovementType.Clamped;
        }

        private void BuildDetail(RectTransform rootRect)
        {
            RectTransform dim = Rect(rootRect, "Gear_Detail");
            Anchor(dim, Vector2.zero, Vector2.one);
            detail = dim.gameObject;
            Button dimButton = detail.AddComponent<Image>().gameObject.AddComponent<Button>();
            dim.GetComponent<Image>().color = new Color(0f, 0f, 0.03f, 0.7f);
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(() => detail.SetActive(false));

            Image box = AddImage(dim, "Box", Color.white);
            box.sprite = slotSprite;
            box.type = Image.Type.Sliced;
            box.raycastTarget = true; // chặn bấm xuyên xuống nền mờ (đóng bảng)
            if (slotSprite == null) box.color = new Color(0.03f, 0.1f, 0.25f);
            Place(box.rectTransform, Vector2.zero, new Vector2(860f, 800f));
            RectTransform b = box.rectTransform;

            detailCell = MakeCell(b, new Vector2(0f, 220f), 260f);
            detailCell.Button.interactable = false;
            detailName = Text(b, "", 46f, Color.white);
            Place(detailName.rectTransform, new Vector2(0f, 45f), new Vector2(780f, 64f));
            detailInfo = Text(b, "", 30f, Muted);
            Place(detailInfo.rectTransform, new Vector2(0f, -10f), new Vector2(780f, 44f));
            detailStat = Text(b, "", 38f, Gold);
            Place(detailStat.rectTransform, new Vector2(0f, -80f), new Vector2(780f, 90f));

            equipButton = DetailButton(b, -270f, out equipText);
            upgradeButton = DetailButton(b, 0f, out upgradeText);
            mergeButton = DetailButton(b, 270f, out mergeText);
            equipButton.onClick.AddListener(ToggleEquip);
            upgradeButton.onClick.AddListener(UpgradeSelected);
            mergeButton.onClick.AddListener(MergeSelected);
            detail.SetActive(false);
        }

        private Button DetailButton(RectTransform parent, float x, out TextMeshProUGUI label)
        {
            Button button = AddButton(parent, "Btn", Color.white);
            button.image.sprite = tabSprite;
            button.image.type = Image.Type.Sliced;
            Place(button.image.rectTransform, new Vector2(x, -270f), new Vector2(250f, 120f));
            label = Text(button.transform, "", 30f, Color.white);
            Anchor(label.rectTransform, Vector2.zero, Vector2.one);
            return button;
        }

        private Cell MakeCell(Transform parent, Vector2 position, float size)
        {
            Button button = AddButton(parent, "Cell", Color.white);
            button.image.sprite = slotSprite;
            button.image.type = Image.Type.Sliced;
            Place(button.image.rectTransform, position, new Vector2(size, size));

            Image icon = AddImage(button.transform, "Icon", Color.white);
            icon.preserveAspect = true;
            Anchor(icon.rectTransform, Vector2.zero, Vector2.one);
            icon.rectTransform.offsetMin = new Vector2(size * 0.1f, size * 0.1f);
            icon.rectTransform.offsetMax = new Vector2(-size * 0.1f, -size * 0.1f);

            TextMeshProUGUI level = Text(button.transform, "", size * 0.17f, Color.white);
            level.alignment = TextAlignmentOptions.BottomRight;
            Anchor(level.rectTransform, Vector2.zero, Vector2.one);
            level.rectTransform.offsetMin = new Vector2(8f, 6f);
            level.rectTransform.offsetMax = new Vector2(-12f, -8f);

            return new Cell { Button = button, Frame = button.image, Icon = icon, Level = level };
        }

        private void ShowItem(Cell cell, GearItem item, int emptySlot = -1)
        {
            if (item == null)
            {
                cell.Frame.sprite = slotSprite;
                cell.Frame.color = slotSprite != null ? Color.white : new Color(0.05f, 0.12f, 0.3f);
                Sprite ghost = art != null ? art.Icon(emptySlot, 0) : null;
                cell.Icon.sprite = ghost;
                cell.Icon.color = ghost != null ? new Color(1f, 1f, 1f, 0.22f) : Color.clear;
                cell.Level.text = "";
                return;
            }

            Sprite frame = art != null ? art.Frame(item.rarity) : null;
            cell.Frame.sprite = frame != null ? frame : slotSprite;
            cell.Frame.type = frame != null ? Image.Type.Simple : Image.Type.Sliced;
            cell.Frame.color = frame != null ? Color.white : RarityColors[item.rarity];
            Sprite icon = art != null ? art.Icon(item.slot, item.rarity) : null;
            cell.Icon.sprite = icon;
            cell.Icon.color = icon != null ? Color.white : RarityColors[item.rarity];
            cell.Level.text = "Lv" + item.level;
        }

        // ---------------------------------------------------------------------
        // Cập nhật
        // ---------------------------------------------------------------------

        private void Refresh()
        {
            if (overlay == null) return;
            SaveManager save = SaveManager.Instance;
            coinsText.text = $"COINS  {save.Coins:N0}";

            for (int i = 0; i < GearCatalog.SlotCount; i++)
                ShowItem(equippedCells[i], save.GetEquippedGear((GearCatalog.Slot)i), i);

            GearCatalog.Bonus bonus = save.GetEquippedGearBonus();
            statsText.text = $"ATK <color=#FFC733>+{bonus.Damage}</color>    HP <color=#FFC733>+{bonus.Health}</color>    " +
                             $"FIRE RATE <color=#FFC733>+{bonus.FireRatePercent:0.#}%</color>    EXP <color=#FFC733>+{bonus.ExpPercent:0}%</color>";

            var spare = new List<GearItem>();
            foreach (GearItem item in save.Gear)
                if (!save.IsEquipped(item)) spare.Add(item);
            spare.Sort((a, b) => a.rarity != b.rarity ? b.rarity.CompareTo(a.rarity)
                : a.slot != b.slot ? a.slot.CompareTo(b.slot) : b.level.CompareTo(a.level));

            while (gridCells.Count < spare.Count)
            {
                Cell cell = MakeCell(gridContent, Vector2.zero, CellSize);
                int index = gridCells.Count;
                cell.Button.onClick.AddListener(() => OpenSpare(index));
                gridCells.Add(cell);
            }
            for (int i = 0; i < gridCells.Count; i++)
            {
                bool has = i < spare.Count;
                gridCells[i].Button.gameObject.SetActive(has);
                if (has) ShowItem(gridCells[i], spare[i]);
            }
            spareOrder = spare;
            inventoryTitle.text = $"INVENTORY  ({spare.Count})";
            emptyText.gameObject.SetActive(spare.Count == 0);
            EmptyStateArt.Refresh((RectTransform)gridContent.parent, gridContent, true,
                spare.Count == 0 ? null : "Open Loot Boxes or clear stages to find more gear.", inventoryTitle.font, 110f);

            if (detail.activeSelf)
            {
                if (save.FindGear(detailUid) != null) ShowDetail(detailUid);
                else detail.SetActive(false);
            }
        }

        private List<GearItem> spareOrder = new List<GearItem>();

        private void OpenSpare(int index)
        {
            if (index < spareOrder.Count) ShowDetail(spareOrder[index].uid);
        }

        private void OpenEquipped(int slot)
        {
            GearItem item = SaveManager.Instance.GetEquippedGear((GearCatalog.Slot)slot);
            if (item != null) ShowDetail(item.uid);
            else Toast.Show("Pick a " + GearCatalog.SlotNames[slot].ToLowerInvariant() + " from your inventory.", ToastKind.Info);
        }

        private void ShowDetail(int uid)
        {
            SaveManager save = SaveManager.Instance;
            GearItem item = save.FindGear(uid);
            if (item == null) return;

            detailUid = uid;
            var slot = (GearCatalog.Slot)item.slot;
            var rarity = (GearCatalog.Rarity)item.rarity;
            int max = GearCatalog.MaxLevel(rarity);
            bool maxed = item.level >= max;
            bool equipped = save.IsEquipped(item);

            ShowItem(detailCell, item);
            detailName.text = GearCatalog.ItemName(slot, rarity).ToUpperInvariant();
            detailName.color = RarityColors[item.rarity];
            detailInfo.text = $"{GearCatalog.RarityNames[item.rarity]}  ·  {GearCatalog.SlotNames[item.slot]}  ·  LV {item.level}/{max}";
            detailStat.text = GearCatalog.Describe(slot, rarity, item.level) +
                (maxed ? "" : $"\n<size=70%><color=#A6BFE6>Next: {GearCatalog.Describe(slot, rarity, item.level + 1)}</color></size>");

            equipText.text = equipped ? "UNEQUIP" : "EQUIP";
            upgradeButton.interactable = !maxed;
            upgradeText.text = maxed ? "MAX" : $"UPGRADE\n<color=#FFE066>{GearCatalog.UpgradeCost(rarity, item.level):N0}</color>";
            int same = save.CountMergeable(item);
            bool canMerge = rarity < GearCatalog.Rarity.Legendary;
            // Clickable even when not ready so the tap can explain why; dimmed to show it is not ready.
            bool mergeReady = canMerge && same >= GearCatalog.MergeCount;
            mergeButton.interactable = true;
            mergeButton.image.color = mergeReady ? Color.white : new Color(0.55f, 0.6f, 0.7f, 1f);
            mergeText.text = canMerge ? $"MERGE\n{Mathf.Min(same, GearCatalog.MergeCount)}/{GearCatalog.MergeCount}" : "MERGE\n-";
            detail.SetActive(true);
            detail.transform.SetAsLastSibling();
        }

        private void ToggleEquip()
        {
            SaveManager save = SaveManager.Instance;
            GearItem item = save.FindGear(detailUid);
            if (item == null) return;
            if (save.IsEquipped(item)) save.UnequipGear((GearCatalog.Slot)item.slot);
            else save.EquipGear(item.uid);
            AudioManager.Play(SfxCue.PowerUp);
        }

        private void UpgradeSelected()
        {
            if (SaveManager.Instance.TryUpgradeGear(detailUid))
                AudioManager.Play(SfxCue.Reward);
            else
                Toast.Show("Not enough coins! Get more coins in the Shop.", ToastKind.Warning);
        }

        private void MergeSelected()
        {
            SaveManager save = SaveManager.Instance;
            GearItem selected = save.FindGear(detailUid);
            if (selected == null) return;
            if ((GearCatalog.Rarity)selected.rarity >= GearCatalog.Rarity.Legendary)
            {
                Toast.Show("Legendary gear is already the highest rarity.", ToastKind.Info);
                return;
            }
            int same = save.CountMergeable(selected);
            if (same < GearCatalog.MergeCount)
            {
                Toast.Show($"Need {GearCatalog.MergeCount} identical items to merge (have {same}).", ToastKind.Warning);
                return;
            }
            if (!save.TryMergeGear(detailUid, out GearItem result)) return;
            AudioManager.Play(SfxCue.ChestOpen);
            var rarity = (GearCatalog.Rarity)result.rarity;
            Toast.Show("MERGED: " + GearCatalog.RarityNames[result.rarity] + " " + GearCatalog.ItemName((GearCatalog.Slot)result.slot, rarity), ToastKind.Success);
            ShowDetail(result.uid);
        }

        // ---------------------------------------------------------------------
        // Tiện ích dựng UI (giống SkillLabPanelUI)
        // ---------------------------------------------------------------------

        private static Sprite LoadSliced(string resourceName, float horizontalBorder, float verticalBorder, float pixelsPerUnit)
        {
            Texture2D texture = Resources.Load<Texture2D>(resourceName);
            if (texture == null) return null;
            var border = new Vector4(texture.width * horizontalBorder, texture.height * verticalBorder,
                texture.width * horizontalBorder, texture.height * verticalBorder);
            return Sprite.Create(texture, new UnityEngine.Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
        }

        private static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Anchor(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static Image AddImage(Transform parent, string name, Color color)
        {
            Image image = Rect(parent, name).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Button AddButton(Transform parent, string name, Color color)
        {
            Image image = AddImage(parent, name, color);
            image.raycastTarget = true;
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            return button;
        }

        private static TextMeshProUGUI Text(Transform parent, string value, float size, Color color)
        {
            TextMeshProUGUI text = Rect(parent, "Text").gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.enableAutoSizing = true;
            text.fontSizeMin = size * 0.5f;
            text.fontSizeMax = size;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.raycastTarget = false;
            if (TMP_Settings.defaultFontAsset != null)
                text.font = TMP_Settings.defaultFontAsset;
            return text;
        }
    }
}
