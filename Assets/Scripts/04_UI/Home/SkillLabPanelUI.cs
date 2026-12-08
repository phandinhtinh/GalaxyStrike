using System.Collections.Generic;
using GalaxyStrike.Data;
using GalaxyStrike.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using SkillId = GalaxyStrike.Data.RunSkillCatalog.Id;

namespace GalaxyStrike.UI.Home
{
    /// <summary>
    /// Skill Lab ở Home: dùng Coin mở khoá kỹ năng trong trận và nâng bậc (mỗi bậc mở thêm
    /// 1 cấp tối đa trong trận). Tự thêm nút vào Right_Sidebar bằng cách nhân bản nút Missions,
    /// bảng dựng bằng code, dùng lại khung của Backpack.
    /// </summary>
    public sealed class SkillLabPanelUI : MonoBehaviour
    {
        private const string SidebarPath = "Canvas/SafeArea_Container/UI_Panels/Center_Panel/Right_Sidebar";
        private static readonly Color Gold = new Color(1f, 0.78f, 0.2f);
        private static readonly Color Muted = new Color(0.65f, 0.75f, 0.9f);
        internal static readonly Vector4 ButtonTextMargin = new Vector4(18f, 12f, 18f, 12f);

        private sealed class Row
        {
            public SkillId Id;
            public Image Icon;
            public TextMeshProUGUI Info;
            public Button Action;
            public TextMeshProUGUI ActionText;
        }

        private readonly List<Row> rows = new List<Row>();
        private GameObject overlay;
        private TextMeshProUGUI coinsText;
        private RunSkillArtSO art;

        /// <summary>Bảng Defeat đặt cờ này khi bấm "Recommended Skills": về Home thì mở Skill Lab luôn.</summary>
        public static bool OpenOnHomeLoad;

        private void Start()
        {
            art = RunSkillArtSO.Load();
            AddSidebarButton();
            if (OpenOnHomeLoad)
            {
                OpenOnHomeLoad = false;
                Open();
            }
        }

        private void OnDestroy()
        {
            if (SaveManager.Instance != null)
                SaveManager.Instance.OnDataChanged -= Refresh;
        }

        private void AddSidebarButton()
        {
            GameObject sidebar = GameObject.Find(SidebarPath);
            Transform baked = sidebar != null ? sidebar.transform.Find("SkillLab") : null; // nút nướng sẵn trong HomeScene
            Transform template = sidebar != null ? sidebar.transform.Find("Missions") : null;
            if (baked == null && template == null)
            {
                Debug.LogWarning("[SkillLab] Không tìm thấy Right_Sidebar/Missions để tạo nút Skill Lab.");
                return;
            }

            GameObject entry = baked != null ? baked.gameObject : CreateSidebarEntry(template, sidebar.transform);

            Button button = entry.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(Open);
        }

        /// <summary>Tạo nút sidebar từ mẫu Missions khi scene chưa có bản nướng sẵn.</summary>
        private GameObject CreateSidebarEntry(Transform template, Transform sidebar)
        {
            GameObject entry = Instantiate(template.gameObject, sidebar, false);
            entry.name = "SkillLab";
            Transform badge = entry.transform.Find("Notification_Badge");
            if (badge != null) Destroy(badge.gameObject);

            Image image = entry.GetComponent<Image>();
            if (art != null && art.labButton != null)
            {
                image.sprite = art.labButton;
                image.preserveAspect = true;
            }
            return entry;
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

            Transform baked = root.transform.Find("SkillLab_Overlay"); // bản nướng sẵn trong scene để chỉnh bố cục
            RectTransform rootRect = Rect(root.transform, "SkillLab_Overlay");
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

            Place(Text(panel, "SKILL LAB", 64f, Color.white).rectTransform, new Vector2(0f, 776f), new Vector2(600f, 90f));
            coinsText = Text(panel, "", 40f, Gold);
            Place(coinsText.rectTransform, new Vector2(0f, 705f), new Vector2(800f, 52f));
            TextMeshProUGUI hint = Text(panel, "Unlock skills to find them in battle.\nEach grade raises their max level in battle.", 30f, Muted);
            hint.fontStyle = FontStyles.Normal;
            Place(hint.rectTransform, new Vector2(0f, 628f), new Vector2(880f, 84f));

            Button close = AddButton(panel, "Close", Color.white);
            close.image.sprite = LoadSliced("BackpackCloseButton", 0f, 0f);
            if (close.image.sprite == null) close.image.color = new Color(0.9f, 0.2f, 0.2f);
            Place(close.image.rectTransform, new Vector2(440f, 810f), new Vector2(110f, 110f));
            close.onClick.AddListener(Close);

            Sprite slot = LoadSliced("BackpackItemSlot", 0.15f, 0.15f, 500f);
            Sprite tab = LoadSliced("BackpackTabActive", 0.12f, 0.22f, 500f);
            // Danh sách cuộn dọc: số skill vượt chiều cao khung.
            RectTransform viewport = Rect(panel, "Viewport");
            Place(viewport, new Vector2(0f, -120f), new Vector2(940f, 1380f));
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear; // nhận kéo cuộn
            RectTransform content = Rect(viewport, "Content");
            // Thẻ phụ/tiến hoá đi theo vũ khí gốc, không nâng ở Lab.
            var labSkills = new List<RunSkillCatalog.Skill>();
            foreach (RunSkillCatalog.Skill skill in RunSkillCatalog.All)
                if (skill.IsCore) labSkills.Add(skill);
            float contentHeight = labSkills.Count * 138f + 10f;
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 1f);
            Place(content, new Vector2(0f, 0f), new Vector2(940f, contentHeight));
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            for (int i = 0; i < labSkills.Count; i++)
                rows.Add(BuildRow(content, labSkills[i], new Vector2(0f, contentHeight * 0.5f - 69f - i * 138f), slot, tab));

            BakedLayout.Apply(baked, rootRect);
            PopupTransition.Attach(overlay, panel);
            overlay.SetActive(false);
            SaveManager.Instance.OnDataChanged += Refresh;
        }

        private Row BuildRow(RectTransform panel, RunSkillCatalog.Skill skill, Vector2 position, Sprite slot, Sprite tab)
        {
            Image back = AddImage(panel, "Row_" + skill.Id, Color.white);
            back.sprite = slot;
            back.type = Image.Type.Sliced;
            if (slot == null) back.color = new Color(0.05f, 0.12f, 0.3f);
            Place(back.rectTransform, position, new Vector2(900f, 128f));
            RectTransform row = back.rectTransform;

            Image icon = AddImage(row, "Icon", Color.white);
            icon.sprite = art != null ? art.Icon(skill.Id) : null;
            icon.preserveAspect = true;
            Place(icon.rectTransform, new Vector2(-385f, 0f), new Vector2(112f, 112f));

            TextMeshProUGUI name = Text(row, skill.Name, 34f, Color.white);
            name.alignment = TextAlignmentOptions.MidlineLeft;
            Place(name.rectTransform, new Vector2(-95f, 24f), new Vector2(460f, 46f));

            TextMeshProUGUI info = Text(row, "", 26f, Muted);
            info.fontStyle = FontStyles.Normal;
            info.alignment = TextAlignmentOptions.MidlineLeft;
            Place(info.rectTransform, new Vector2(-95f, -24f), new Vector2(460f, 44f));

            Button action = AddButton(row, "Action", Color.white);
            action.image.sprite = tab;
            action.image.type = Image.Type.Sliced;
            Place(action.image.rectTransform, new Vector2(325f, 0f), new Vector2(230f, 96f));
            TextMeshProUGUI actionText = Text(action.transform, "", 28f, Color.white);
            Anchor(actionText.rectTransform, Vector2.zero, Vector2.one);
            actionText.margin = ButtonTextMargin; // chữ 2 dòng không chạm viền khung nút
            SkillId id = skill.Id;
            action.onClick.AddListener(() => Upgrade(id));

            return new Row { Id = id, Icon = icon, Info = info, Action = action, ActionText = actionText };
        }

        private void Upgrade(SkillId id)
        {
            SaveManager save = SaveManager.Instance;
            int level = save.GetSkillLabLevel(id);
            if (save.TryUpgradeSkillLab(id))
            {
                AudioManager.Play(SfxCue.Reward);
                Toast.Show(level == 0
                    ? RunSkillCatalog.Get(id).Name + " UNLOCKED"
                    : RunSkillCatalog.Get(id).Name + " GRADE " + (level + 1), ToastKind.Success);
            }
            else if (level < RunSkillCatalog.MaxLabLevel)
            {
                Toast.NotEnough(false, RunSkillCatalog.LabCost(level), save.Coins);
            }
        }

        private void Refresh()
        {
            if (overlay == null) return;
            SaveManager save = SaveManager.Instance;
            coinsText.text = $"COINS  {save.Coins:N0}";

            foreach (Row row in rows)
            {
                RunSkillCatalog.Skill skill = RunSkillCatalog.Get(row.Id);
                int lab = save.GetSkillLabLevel(row.Id);
                int cap = RunSkillCatalog.RunCap(row.Id, lab);
                int cost = RunSkillCatalog.LabCost(lab);
                bool maxed = lab >= RunSkillCatalog.MaxLabLevel;

                row.Icon.color = lab > 0 ? Color.white : new Color(0.35f, 0.35f, 0.4f);
                row.Info.text = lab == 0
                    ? (skill.IsWeapon ? "LOCKED  -  weapon" : "LOCKED")
                    : $"GRADE {lab}/{RunSkillCatalog.MaxLabLevel}   <color=#FFC733>MAX LV {cap}/{skill.MaxLevel}</color>";
                row.ActionText.text = maxed ? "MAX" : $"{(lab == 0 ? "UNLOCK" : "UPGRADE")}\n<color=#FFE066>{cost:N0}</color>";
                row.Action.interactable = !maxed;
                row.ActionText.color = !maxed && save.Coins < cost ? new Color(1f, 0.55f, 0.55f) : Color.white;
            }
        }

        // ---------------------------------------------------------------------
        // Tiện ích dựng UI (giống LootBoxUIController), GoldDungeonPanelUI dùng chung
        // ---------------------------------------------------------------------

        internal static Sprite LoadSliced(string resourceName, float horizontalBorder, float verticalBorder, float pixelsPerUnit = 100f)
        {
            Texture2D texture = Resources.Load<Texture2D>(resourceName);
            if (texture == null) return null;
            var border = new Vector4(texture.width * horizontalBorder, texture.height * verticalBorder,
                texture.width * horizontalBorder, texture.height * verticalBorder);
            return Sprite.Create(texture, new UnityEngine.Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
        }

        internal static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        internal static void Anchor(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        internal static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        internal static Image AddImage(Transform parent, string name, Color color)
        {
            Image image = Rect(parent, name).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static Button AddButton(Transform parent, string name, Color color)
        {
            Image image = AddImage(parent, name, color);
            image.raycastTarget = true;
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            return button;
        }

        internal static TextMeshProUGUI Text(Transform parent, string value, float size, Color color)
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
