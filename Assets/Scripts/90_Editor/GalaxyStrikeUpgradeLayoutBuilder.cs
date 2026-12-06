#if UNITY_EDITOR
using GalaxyStrike.Save;
using GalaxyStrike.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Builds the 2D-cartoon upgrade screen: title, ship hero with summary + Equipment entry,
/// and one card per upgrade (icon, level pips, current → next value, buy button).</summary>
public static class GalaxyStrikeUpgradeLayoutBuilder
{
    private const string ArtFolder = "Assets/Art/UI/Upgrade";
    private const string CoinSprite = "Assets/Art/UI/Home/coin.png";
    private const string EquipmentIcon = "Assets/Art/UI/Shop/tab_weapons.png";
    private const string OutlineMaterial = "Assets/Art/UI/GameOver/GO_Label_Outline.mat";
    private static readonly Color32 Navy = new Color32(10, 16, 46, 255);

    private static readonly ShipUpgradeType[] UpgradeTypes =
    {
        ShipUpgradeType.Damage,
        ShipUpgradeType.FireRate,
        ShipUpgradeType.MaxHealth,
        ShipUpgradeType.MoveSpeed
    };

    [MenuItem("Tools/GalaxyStrike/Build Upgrade Layout")]
    public static void BuildUpgradeLayout()
    {
        Scene scene = SceneManager.GetActiveScene();
        Transform panel = FindInScene(scene, "Upgrade_Panel");
        if (panel == null)
        {
            Debug.LogError("[Upgrade UI] Could not find Upgrade_Panel in the active scene.");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(panel.gameObject, "Build Upgrade Layout");

        // The ship showcase (pedestal + ship) is hand-tuned in the scene, so it is kept and only moved.
        for (int i = panel.childCount - 1; i >= 0; i--)
        {
            GameObject child = panel.GetChild(i).gameObject;
            if (child.name != "Ship_Showcase")
                Undo.DestroyObjectImmediate(child);
        }

        TextMeshProUGUI title = Text(panel, "Title", "UPGRADE", 72f, TextAlignmentOptions.Center, Color.white);
        title.fontStyle = FontStyles.Bold | FontStyles.Italic;
        Outline(title);
        Place(title.rectTransform, new Vector2(0f, -165f), new Vector2(760f, 100f));

        TextMeshProUGUI subtitle = Text(panel, "Subtitle", "POWER UP YOUR SHIP BEFORE BATTLE", 24f,
            TextAlignmentOptions.Center, new Color32(173, 216, 255, 255));
        subtitle.fontStyle = FontStyles.Bold;
        Place(subtitle.rectTransform, new Vector2(0f, -228f), new Vector2(840f, 36f));

        Transform showcase = panel.Find("Ship_Showcase");
        if (showcase != null)
        {
            RectTransform rect = (RectTransform)showcase;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -250f);
        }

        BuildSummary(panel);
        BuildEquipmentButton(panel);

        RectTransform rows = Rect(panel, "Upgrade_Rows");
        rows.anchorMin = Vector2.zero;
        rows.anchorMax = Vector2.one;
        rows.offsetMin = new Vector2(40f, 24f);
        rows.offsetMax = new Vector2(-40f, -700f);
        VerticalLayoutGroup layout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 22f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        for (int i = 0; i < UpgradeTypes.Length; i++)
            BuildRow(rows, UpgradeTypes[i]);

        EditorUtility.SetDirty(panel.gameObject);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[Upgrade UI] Built the upgrade layout in Upgrade_Panel.");
    }

    private static void BuildSummary(Transform panel)
    {
        ShopPanelGraphic card = Frame(panel, "Summary", new Color32(22, 48, 100, 250), new Color32(10, 24, 60, 250),
            new Color32(0, 190, 255, 255), 26f, 3f, 7f);
        Place(card.rectTransform, new Vector2(-345f, -465f), new Vector2(270f, 170f));

        TextMeshProUGUI label = Text(card.transform, "Label", "UPGRADES", 24f, TextAlignmentOptions.Center,
            new Color32(155, 186, 219, 255));
        label.fontStyle = FontStyles.Bold;
        Anchor(label.rectTransform, new Vector2(0f, 0.6f), new Vector2(1f, 0.92f));

        TextMeshProUGUI value = Text(card.transform, "Value", "0/40", 52f, TextAlignmentOptions.Center,
            new Color32(255, 213, 74, 255));
        value.fontStyle = FontStyles.Bold;
        Outline(value);
        Anchor(value.rectTransform, new Vector2(0f, 0.1f), new Vector2(1f, 0.64f));
    }

    private static void BuildEquipmentButton(Transform panel)
    {
        ShopPanelGraphic frame = Frame(panel, "Equipment_Button", new Color32(255, 176, 64, 255),
            new Color32(232, 112, 28, 255), new Color32(255, 226, 120, 255), 26f, 3f, 7f);
        frame.raycastTarget = true;
        Place(frame.rectTransform, new Vector2(345f, -465f), new Vector2(270f, 170f));
        Button button = frame.gameObject.AddComponent<Button>();
        button.targetGraphic = frame;

        Image icon = Img(frame.transform, "Icon", EquipmentIcon);
        Anchor(icon.rectTransform, new Vector2(0.3f, 0.36f), new Vector2(0.7f, 0.94f));

        TextMeshProUGUI label = Text(frame.transform, "Label", "EQUIPMENT", 28f, TextAlignmentOptions.Center, Color.white);
        label.fontStyle = FontStyles.Bold;
        Outline(label);
        Anchor(label.rectTransform, new Vector2(0f, 0.06f), new Vector2(1f, 0.38f));
    }

    private static void BuildRow(Transform rows, ShipUpgradeType type)
    {
        Color accent = UpgradePanelUI.AccentColor(type);
        ShopPanelGraphic card = Frame(rows, "UpgradeRow_" + type, new Color32(22, 46, 96, 250),
            new Color32(10, 22, 56, 250), accent, 30f, 3f, 7f);
        LayoutElement element = card.gameObject.AddComponent<LayoutElement>();
        element.minHeight = 170f;
        element.preferredHeight = 275f;

        // Round icon badge whose size follows the row height.
        ShopPanelGraphic badge = Frame(card.transform, "Badge", Color.Lerp(accent, Navy, 0.4f),
            Color.Lerp(accent, Navy, 0.7f), accent, 999f, 2.5f, 0f);
        RectTransform badgeRect = badge.rectTransform;
        badgeRect.anchorMin = new Vector2(0f, 0f);
        badgeRect.anchorMax = new Vector2(0f, 1f);
        badgeRect.pivot = new Vector2(0f, 0.5f);
        badgeRect.offsetMin = new Vector2(26f, 26f);
        badgeRect.offsetMax = new Vector2(200f, -26f);
        AspectRatioFitter fitter = badge.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
        fitter.aspectRatio = 1f;

        Image icon = Img(badge.transform, "Icon", ArtFolder + "/" + UpgradePanelUI.IconName(type) + ".png");
        Anchor(icon.rectTransform, new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.9f));

        TextMeshProUGUI name = Text(card.transform, "Name", UpgradePanelUI.UpgradeTitle(type).ToUpperInvariant(), 40f,
            TextAlignmentOptions.MidlineLeft, Color.white);
        name.fontStyle = FontStyles.Bold | FontStyles.Italic;
        Outline(name);
        Column(name.rectTransform, 0.6f, 0.92f);

        TextMeshProUGUI values = Text(card.transform, "Values", "", 30f, TextAlignmentOptions.MidlineLeft, Color.white);
        values.fontStyle = FontStyles.Bold;
        Column(values.rectTransform, 0.34f, 0.6f);

        RectTransform pips = Rect(card.transform, "Pips");
        Column(pips, 0.12f, 0.3f);
        pips.offsetMax = new Vector2(-420f, pips.offsetMax.y);
        HorizontalLayoutGroup pipLayout = pips.gameObject.AddComponent<HorizontalLayoutGroup>();
        pipLayout.spacing = 6f;
        pipLayout.childControlWidth = pipLayout.childControlHeight = true;
        pipLayout.childForceExpandWidth = pipLayout.childForceExpandHeight = true;
        for (int i = 0; i < ShipUpgradeCatalog.MaxLevel; i++)
            Frame(pips, "Pip_" + i, accent, accent, Navy, 6f, 1f, 0f);

        TextMeshProUGUI level = Text(card.transform, "Level", "Lv.0", 26f, TextAlignmentOptions.MidlineLeft,
            new Color32(255, 213, 74, 255));
        level.fontStyle = FontStyles.Bold;
        RectTransform levelRect = level.rectTransform;
        Column(levelRect, 0.1f, 0.32f);
        levelRect.offsetMin = new Vector2(levelRect.offsetMin.x + 320f, levelRect.offsetMin.y);

        ShopPanelGraphic buttonFrame = Frame(card.transform, "UpgradeButton", Color.white, Color.white, Color.white,
            24f, 3f, 6f);
        buttonFrame.raycastTarget = true;
        RectTransform buttonRect = buttonFrame.rectTransform;
        buttonRect.anchorMin = new Vector2(1f, 0.16f);
        buttonRect.anchorMax = new Vector2(1f, 0.84f);
        buttonRect.pivot = new Vector2(1f, 0.5f);
        buttonRect.sizeDelta = new Vector2(250f, 0f);
        buttonRect.anchoredPosition = new Vector2(-26f, 0f);
        Button button = buttonFrame.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonFrame;
        // MAX disables the button; keep its gold instead of the default grey tint.
        ColorBlock colors = button.colors;
        colors.disabledColor = Color.white;
        button.colors = colors;

        TextMeshProUGUI label = Text(buttonRect, "Label", "UPGRADE", 28f, TextAlignmentOptions.Center, Color.white);
        label.fontStyle = FontStyles.Bold;
        Outline(label);
        Anchor(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.94f));

        RectTransform costRow = Rect(buttonRect, "Cost_Row");
        Anchor(costRow, new Vector2(0f, 0.08f), new Vector2(1f, 0.52f));
        Image coin = Img(costRow, "Coin_Icon", CoinSprite);
        Anchor(coin.rectTransform, new Vector2(0.1f, 0f), new Vector2(0.34f, 1f));
        TextMeshProUGUI cost = Text(costRow, "Cost", "0", 30f, TextAlignmentOptions.MidlineLeft, Color.white);
        cost.fontStyle = FontStyles.Bold;
        Outline(cost);
        Anchor(cost.rectTransform, new Vector2(0.38f, 0f), new Vector2(0.96f, 1f));
    }

    // Shared navy-outline material: setting outlineWidth in edit mode would spawn per-object material instances.
    private static void Outline(TextMeshProUGUI tmp)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterial);
        if (material != null)
            tmp.fontSharedMaterial = material;
    }

    // Text column between the icon badge and the buy button.
    private static void Column(RectTransform rect, float yMin, float yMax)
    {
        rect.anchorMin = new Vector2(0f, yMin);
        rect.anchorMax = new Vector2(1f, yMax);
        rect.offsetMin = new Vector2(275f, 0f);
        rect.offsetMax = new Vector2(-300f, 0f);
    }

    private static ShopPanelGraphic Frame(Transform parent, string name, Color top, Color bottom, Color border,
        float corner, float borderWidth, float shadow)
    {
        RectTransform rect = Rect(parent, name);
        ShopPanelGraphic frame = rect.gameObject.AddComponent<ShopPanelGraphic>();
        frame.topColor = top;
        frame.bottomColor = bottom;
        frame.borderColor = border;
        frame.cornerCut = corner;
        frame.borderWidth = borderWidth;
        frame.glowWidth = shadow;
        frame.raycastTarget = false;
        return frame;
    }

    private static Image Img(Transform parent, string name, string path)
    {
        Image image = Rect(parent, name).gameObject.AddComponent<Image>();
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (image.sprite == null)
            Debug.LogError("[Upgrade UI] Missing sprite: " + path);
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI Text(Transform parent, string name, string text, float size,
        TextAlignmentOptions alignment, Color color)
    {
        TextMeshProUGUI tmp = Rect(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.color = color;
        tmp.raycastTarget = false;
        if (TMP_Settings.defaultFontAsset != null)
            tmp.font = TMP_Settings.defaultFontAsset;
        return tmp;
    }

    private static RectTransform Rect(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Create Upgrade UI Element");
        go.layer = parent.gameObject.layer;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Anchor(rect, Vector2.zero, Vector2.one);
        return rect;
    }

    private static void Anchor(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    // Top-centre anchored element at a fixed size.
    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static Transform FindInScene(Scene scene, string name)
    {
        foreach (Transform candidate in Resources.FindObjectsOfTypeAll<Transform>())
            if (candidate.name == name && candidate.gameObject.scene == scene)
                return candidate;
        return null;
    }
}
#endif
