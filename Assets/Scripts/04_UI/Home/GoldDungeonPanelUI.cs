using GalaxyStrike.Data;
using GalaxyStrike.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GalaxyStrike.UI.Home.SkillLabPanelUI;

namespace GalaxyStrike.UI.Home
{
    /// <summary>
    /// Gold Dungeon ở Home: nút ở Right_Sidebar (nhân bản nút Missions) mở bảng xác nhận,
    /// hiện vé còn lại trong ngày và thưởng tối đa; ENTER vào trận qua HomeSceneManager.
    /// </summary>
    public sealed class GoldDungeonPanelUI : MonoBehaviour
    {
        private const string SidebarPath = "Canvas/SafeArea_Container/UI_Panels/Center_Panel/Right_Sidebar";
        private static readonly Color Gold = new Color(1f, 0.78f, 0.2f);
        private static readonly Color Muted = new Color(0.65f, 0.75f, 0.9f);

        private GameObject overlay;
        private TextMeshProUGUI rewardText, ticketText, enterText;
        private Button enterButton;
        private GoldDungeonArtSO art;

        private void Start()
        {
            art = GoldDungeonArtSO.Load();
            AddSidebarButton();
        }

        private void OnDestroy()
        {
            if (SaveManager.Instance != null)
                SaveManager.Instance.OnDataChanged -= Refresh;
        }

        private void AddSidebarButton()
        {
            GameObject sidebar = GameObject.Find(SidebarPath);
            Transform baked = sidebar != null ? sidebar.transform.Find("GoldDungeon") : null; // nút nướng sẵn trong HomeScene
            Transform template = sidebar != null ? sidebar.transform.Find("Missions") : null;
            if (baked == null && template == null)
            {
                Debug.LogWarning("[GoldDungeon] Không tìm thấy Right_Sidebar/Missions để tạo nút Gold Dungeon.");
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
            entry.name = "GoldDungeon";
            Transform badge = entry.transform.Find("Notification_Badge");
            if (badge != null) Destroy(badge.gameObject);

            Image image = entry.GetComponent<Image>();
            if (art != null && art.button != null)
            {
                image.sprite = art.button;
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

            Transform baked = root.transform.Find("GoldDungeon_Overlay"); // bản nướng sẵn trong scene để chỉnh bố cục
            RectTransform rootRect = Rect(root.transform, "GoldDungeon_Overlay");
            Anchor(rootRect, Vector2.zero, Vector2.one);
            overlay = rootRect.gameObject;
            Canvas canvas = overlay.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 400;
            overlay.AddComponent<GraphicRaycaster>();
            Image dim = overlay.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.07f, 0.85f);

            Image frame = AddImage(rootRect, "Frame", Color.white);
            frame.sprite = art != null && art.panelFrame != null ? art.panelFrame : LoadSliced("BackpackPanelFrame", 0.14f, 0.1f);
            frame.type = Image.Type.Sliced;
            if (frame.sprite == null) frame.color = new Color(0.02f, 0.08f, 0.2f);
            Place(frame.rectTransform, Vector2.zero, new Vector2(900f, 1200f));
            RectTransform panel = frame.rectTransform;

            // Hẹp hơn tấm tiêu đề của khung để chữ không chạm viền.
            Place(Text(panel, "GOLD DUNGEON", 46f, Color.white).rectTransform, new Vector2(0f, 508f), new Vector2(330f, 64f));

            Button close = AddButton(panel, "Close", Color.white);
            close.image.sprite = LoadSliced("BackpackCloseButton", 0f, 0f);
            if (close.image.sprite == null) close.image.color = new Color(0.9f, 0.2f, 0.2f);
            Place(close.image.rectTransform, new Vector2(390f, 550f), new Vector2(110f, 110f));
            close.onClick.AddListener(Close);

            Image icon = AddImage(panel, "Icon", Color.white);
            icon.sprite = art != null ? art.button : null;
            icon.preserveAspect = true;
            if (icon.sprite == null) icon.color = Gold;
            Place(icon.rectTransform, new Vector2(0f, 250f), new Vector2(420f, 420f));

            TextMeshProUGUI hint = Text(panel, "Blast through a vault full of treasure keepers.\nEvery kill adds to your loot, even if you fall.", 30f, Muted);
            hint.fontStyle = FontStyles.Normal;
            Place(hint.rectTransform, new Vector2(0f, -30f), new Vector2(780f, 90f));

            rewardText = Text(panel, "", 40f, Gold);
            Place(rewardText.rectTransform, new Vector2(0f, -140f), new Vector2(780f, 60f));
            ticketText = Text(panel, "", 32f, Color.white);
            Place(ticketText.rectTransform, new Vector2(0f, -215f), new Vector2(780f, 50f));

            enterButton = AddButton(panel, "Enter", Color.white);
            Sprite enterArt = art != null ? art.enterButton : null;
            enterText = Text(enterButton.transform, "ENTER", 48f, Color.white);
            Anchor(enterText.rectTransform, Vector2.zero, Vector2.one);
            if (enterArt != null)
            {
                // Nút đặc màu có icon play bên trái (cùng bộ với RESUME): chữ dồn sang phải.
                enterButton.image.sprite = enterArt;
                Place(enterButton.image.rectTransform, new Vector2(0f, -400f), new Vector2(540f, 150f));
                enterText.rectTransform.offsetMin = new Vector2(120f, 0f);
                enterText.outlineWidth = 0.25f;
                enterText.outlineColor = new Color32(10, 70, 20, 255);
            }
            else
            {
                enterButton.image.sprite = LoadSliced("BackpackTabActive", 0.12f, 0.22f, 500f);
                enterButton.image.type = Image.Type.Sliced;
                Place(enterButton.image.rectTransform, new Vector2(0f, -400f), new Vector2(480f, 130f));
            }
            enterButton.onClick.AddListener(Enter);

            BakedLayout.Apply(baked, rootRect);
            PopupTransition.Attach(overlay, panel);
            overlay.SetActive(false);
            SaveManager.Instance.OnDataChanged += Refresh;
        }

        private void Enter()
        {
            HomeSceneManager home = GetComponent<HomeSceneManager>();
            if (home == null) return;
            overlay.SetActive(false);
            home.PlayGoldDungeon();
        }

        private void Refresh()
        {
            if (overlay == null) return;
            SaveManager save = SaveManager.Instance;
            int stage = GoldDungeonCatalog.Stage(save.HighestLevel, LevelManager.CampaignLength);
            int left = save.GoldDungeonTicketsLeft;

            rewardText.text = $"STAGE {stage:00}  -  UP TO {GoldDungeonCatalog.Reward(stage):N0} COINS";
            ticketText.text = $"TICKETS  {left}/{GoldDungeonCatalog.DailyTickets}   <color=#A9B8D0><size=26>resets daily</size></color>";
            enterButton.interactable = left > 0;
            enterText.text = left > 0 ? "ENTER" : "COME BACK\nTOMORROW";
        }
    }
}
