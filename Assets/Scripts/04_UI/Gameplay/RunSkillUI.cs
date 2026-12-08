using System.Collections.Generic;
using GalaxyStrike.Data;
using GalaxyStrike.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using SkillId = GalaxyStrike.Data.RunSkillCatalog.Id;

/// <summary>
/// UI cá»§a <see cref="RunSkills"/>, dá»±ng hoÃ n toÃ n báº±ng code: báº£ng "chá»n 1 trong 3 tháº»"
/// (dá»«ng game khi má»Ÿ); EXP hiá»‡n trÃªn thanh WaveProgressHUD. CÃ³ 1 lÆ°á»£t Ä‘á»•i tháº» miá»…n phÃ­ má»—i tráº­n.
/// </summary>
public sealed class RunSkillUI : MonoBehaviour
{
    private const float FirstPickDelay = 6f;
    private const float CardWidth = 320f, CardHeight = 650f;
    private const float PipSize = 22f, PipGap = 10f;
    private const float SlotSize = 84f, SlotGap = 10f, SlotGroupGap = 44f;
    private static readonly Color WeaponTint = new Color(1f, 0.55f, 0.15f);
    private static readonly Color StatTint = new Color(0.2f, 0.75f, 1f);
    private static readonly Color PipOwned = new Color(1f, 0.82f, 0.2f);
    private static readonly Color PipNext = new Color(0.4f, 1f, 0.5f);
    private static readonly Color PipEmpty = new Color(0.12f, 0.14f, 0.2f, 0.9f);
    private static readonly Color NewBadgeColor = new Color(0.9f, 0.15f, 0.2f);
    private static readonly Color SlotEmpty = new Color(0.08f, 0.1f, 0.18f, 0.9f);

    private static readonly int MaxPips = MaxSkillLevel();
    private const int PassiveSlots = RunSkillCatalog.MaxPassives;

    private RunSkills skills;
    private RunSkillArtSO art;
    private GameObject overlay;
    private readonly List<Button> cards = new List<Button>();
    private readonly List<Image> weaponSlots = new List<Image>();
    private readonly List<Image> passiveSlots = new List<Image>();
    private Button rerollButton;
    private TextMeshProUGUI rerollText;
    private List<SkillId> choices;
    private TextMeshProUGUI titleText;
    private int rerollsLeft = 1;
    private bool isOpen, evolving;

    private const string LevelUpTitle = "LEVEL UP!\n<size=55%>CHOOSE A SKILL</size>";
    private const string EvolutionTitle = "WEAPON EVOLUTION!\n<size=55%>CHOOSE ONE PATH</size>";
    private static readonly Color EvolutionTint = new Color(1f, 0.82f, 0.35f);

    public static void Create(RunSkills owner)
    {
        var go = new GameObject("RunSkillUI", typeof(RectTransform));
        go.AddComponent<RunSkillUI>().Build(owner);
    }

    private void Build(RunSkills owner)
    {
        skills = owner;
        art = RunSkillArtSO.Load();

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 450;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        // Khá»›p theo chiá»u rá»™ng: 3 tháº» luÃ´n vá»«a ngang trÃªn mÃ¡y dÃ i (20:9).
        scaler.matchWidthOrHeight = 0f;
        gameObject.AddComponent<GraphicRaycaster>();

        RectTransform safe = Rect(transform, "Safe");
        Anchor(safe, Vector2.zero, Vector2.one);
        safe.gameObject.AddComponent<SafeAreaFitter>();

        BuildChoicePanel(safe);

        // Bản nướng sẵn trong GameScene (gốc scene, tắt) để chỉnh bố cục trong editor.
        foreach (GameObject sceneRoot in gameObject.scene.GetRootGameObjects())
            if (sceneRoot.name == "RunSkillUI_Layout")
                GalaxyStrike.UI.BakedLayout.Apply(sceneRoot.transform, transform);
    }

    private void Update()
    {
        if (skills == null)
        {
            Destroy(gameObject);
            return;
        }

        // Tráº­n vá»«a káº¿t thÃºc (boss cháº¿t cÃ¹ng lÃºc lÃªn cáº¥p): nhÆ°á»ng chá»— cho mÃ n Victory/Game Over,
        // khÃ´ng Ä‘á»¥ng timeScale vÃ¬ cÃ¡c mÃ n Ä‘Ã³ Ä‘Ã£ tá»± dá»«ng game.
        if (GameManager.Instance != null && GameManager.Instance.IsRoundOver)
        {
            if (overlay.activeSelf) overlay.SetActive(false);
            isOpen = false;
            return;
        }

        if (!isOpen && (skills.PendingPicks > 0 || skills.PendingEvolution != null) && CanOpen())
            Open();
    }

    private bool CanOpen()
    {
        PlayerController player = PlayerController.Instance;
        return Time.timeScale > 0f && Time.timeSinceLevelLoad >= FirstPickDelay &&
               player != null && !player.IsDowned &&
               (GameManager.Instance == null || !GameManager.Instance.IsRoundOver);
    }

    // ---------------------------------------------------------------------
    // Báº£ng chá»n tháº»
    // ---------------------------------------------------------------------

    private void BuildChoicePanel(RectTransform parent)
    {
        RectTransform root = Rect(parent, "SkillChoice_Overlay");
        // Phá»§ cáº£ vÃ¹ng ngoÃ i safe area Ä‘á»ƒ khÃ´ng lá»™ game phÃ­a sau.
        Anchor(root, Vector2.zero, Vector2.one);
        root.offsetMin = new Vector2(-400f, -400f);
        root.offsetMax = new Vector2(400f, 400f);
        overlay = root.gameObject;
        Image dim = overlay.AddComponent<Image>();
        dim.color = new Color(0.01f, 0.02f, 0.07f, 0.88f);

        titleText = Text(root, LevelUpTitle, 84f, new Color(1f, 0.85f, 0.25f));
        Place(titleText.rectTransform, new Vector2(0f, 580f), new Vector2(1000f, 200f));

        BuildSlotBar(root);

        for (int i = 0; i < RunSkillCatalog.ChoiceCount; i++)
        {
            Button card = AddButton(root, "Card_" + i, Color.white);
            Place(card.image.rectTransform, new Vector2((i - 1) * (CardWidth + 22f), -20f), new Vector2(CardWidth, CardHeight));

            Image icon = AddImage(card.transform, "Icon", Color.white);
            icon.preserveAspect = true;
            Place(icon.rectTransform, new Vector2(0f, 134f), new Vector2(190f, 190f));

            Place(Text(card.transform, "", 34f, Color.white, "Name").rectTransform, new Vector2(0f, 285f), new Vector2(270f, 52f));
            Place(Text(card.transform, "", 30f, new Color(1f, 0.85f, 0.25f), "Level").rectTransform, new Vector2(0f, -54f), new Vector2(270f, 46f));

            RectTransform pips = Rect(card.transform, "Pips");
            Place(pips, new Vector2(0f, -14f), new Vector2(270f, PipSize));
            for (int p = 0; p < MaxPips; p++)
                AddImage(pips, "Pip_" + p, Color.white);

            Image badge = AddImage(card.transform, "NewBadge", NewBadgeColor);
            Place(badge.rectTransform, new Vector2(CardWidth * 0.5f - 50f, CardHeight * 0.5f + 6f), new Vector2(112f, 48f));
            Anchor(Text(badge.transform, "NEW", 30f, Color.white).rectTransform, Vector2.zero, Vector2.one);
            TextMeshProUGUI desc = Text(card.transform, "", 30f, new Color(0.9f, 0.95f, 1f), "Desc");
            desc.fontStyle = FontStyles.Normal;
            Place(desc.rectTransform, new Vector2(0f, -168f), new Vector2(270f, 170f));

            Image element = AddImage(card.transform, "Element", Color.white);
            Place(element.rectTransform, new Vector2(0f, -284f), new Vector2(160f, 40f));
            Anchor(Text(element.transform, "", 26f, Color.white).rectTransform, Vector2.zero, Vector2.one);

            int index = i;
            card.onClick.AddListener(() => Pick(index));
            cards.Add(card);
        }

        Sprite rerollArt = art != null ? art.rerollButton : null;
        rerollButton = AddButton(root, "Reroll_Button", rerollArt != null ? Color.white : new Color(0.15f, 0.5f, 0.95f));
        rerollButton.image.sprite = rerollArt;
        Place(rerollButton.image.rectTransform, new Vector2(0f, -520f), rerollArt != null ? new Vector2(470f, 175f) : new Vector2(420f, 120f));
        rerollText = Text(rerollButton.transform, "", 42f, Color.white);
        Anchor(rerollText.rectTransform, Vector2.zero, Vector2.one);
        if (rerollArt != null)
        {
            // Icon xoay vòng nằm ở 1/3 trái của ảnh nút: chữ dồn sang phải.
            rerollText.rectTransform.offsetMin = new Vector2(200f, 0f);
            rerollText.rectTransform.offsetMax = new Vector2(-30f, 0f);
            rerollText.textWrappingMode = TextWrappingModes.NoWrap; // co chữ thay vì xuống dòng
            rerollText.outlineWidth = 0.25f;
            rerollText.outlineColor = new Color32(120, 40, 0, 255);
        }
        rerollButton.onClick.AddListener(Reroll);

        PopupTransition.Attach(overlay);
        overlay.SetActive(false);
    }

    private void Open()
    {
        evolving = skills.PendingEvolution != null;
        choices = evolving ? skills.EvolutionChoices() : skills.RollChoices();
        if (evolving && choices.Count == 0)
        {
            evolving = false;
            choices = skills.RollChoices();
            if (skills.PendingPicks <= 0) return;
        }
        if (choices.Count == 0)
        {
            // Má»i ká»¹ nÄƒng Ä‘Ã£ max: láº§n lÃªn cáº¥p nÃ y thÃ nh há»“i 1 mÃ¡u.
            skills.SkipPick();
            PlayerController.Instance?.SetHealth(PlayerController.Instance.CurrentHealth + 1);
            return;
        }

        isOpen = true;
        Time.timeScale = 0f;
        ShowChoices();
        overlay.SetActive(true);
        AudioManager.Play(SfxCue.Reward);
    }

    private void ShowChoices()
    {
        titleText.text = evolving ? EvolutionTitle : LevelUpTitle;
        for (int i = 0; i < cards.Count; i++)
        {
            bool has = i < choices.Count;
            cards[i].gameObject.SetActive(has);
            if (!has) continue;

            RunSkillCatalog.Skill skill = RunSkillCatalog.Get(choices[i]);
            RunSkillCatalog.Skill parent = skill.Requires != null ? RunSkillCatalog.Get(skill.Requires.Value) : null;
            // Tháº» phá»¥/tiáº¿n hoÃ¡ mang dÃ¡ng vÅ© khÃ­ gá»‘c.
            bool weaponLook = skill.IsWeapon || parent != null;
            int next = skills.Level(skill.Id) + 1;
            Transform card = cards[i].transform;
            Place((RectTransform)card, new Vector2((i - (choices.Count - 1) * 0.5f) * (CardWidth + 22f), -20f), new Vector2(CardWidth, CardHeight));

            Sprite frame = art != null ? (weaponLook ? art.weaponCard : art.statCard) : null;
            cards[i].image.sprite = frame;
            Color baseTint = frame != null ? Color.white : (weaponLook ? WeaponTint : StatTint) * 0.6f;
            cards[i].image.color = skill.IsEvolution ? EvolutionTint : baseTint;

            Sprite iconSprite = art != null ? (art.Icon(skill.Id) ?? (parent != null ? art.Icon(parent.Id) : null)) : null;
            Image icon = card.Find("Icon").GetComponent<Image>();
            icon.sprite = iconSprite;
            icon.color = iconSprite != null ? Color.white : (weaponLook ? WeaponTint : StatTint);

            card.Find("Name").GetComponent<TextMeshProUGUI>().text = skill.Name;
            card.Find("Level").GetComponent<TextMeshProUGUI>().text =
                skill.IsEvolution ? "EVOLUTION"
                : parent != null ? $"{parent.Name} +"
                : next == 1 ? (skill.IsWeapon ? "WEAPON" : "PASSIVE") : $"LV {next - 1} > {next}";
            card.Find("Desc").GetComponent<TextMeshProUGUI>().text = skill.Levels[next - 1];
            card.Find("NewBadge").gameObject.SetActive(next == 1 && skill.IsCore);
            ShowPips(card.Find("Pips"), next - 1, skill.IsEvolution ? 0 : RunSkills.RunCap(skill.Id));
            ShowElement(card.Find("Element"), RunSkillCatalog.ElementOf(skill.Id));
        }

        RefreshSlots();
        rerollButton.gameObject.SetActive(!evolving);
        rerollButton.interactable = rerollsLeft > 0;
        rerollText.text = $"REFRESH ({rerollsLeft})";
    }

    private static void ShowElement(Transform pill, RunSkillCatalog.Element element)
    {
        pill.gameObject.SetActive(element != RunSkillCatalog.Element.None);
        if (element == RunSkillCatalog.Element.None) return;
        pill.GetComponent<Image>().color = ElementColor(element);
        pill.GetComponentInChildren<TextMeshProUGUI>().text = element.ToString().ToUpperInvariant();
    }

    private static Color ElementColor(RunSkillCatalog.Element element)
    {
        switch (element)
        {
            case RunSkillCatalog.Element.Fire: return new Color(0.9f, 0.35f, 0.12f);
            case RunSkillCatalog.Element.Frost: return new Color(0.2f, 0.6f, 0.95f);
            case RunSkillCatalog.Element.Energy: return new Color(0.6f, 0.3f, 0.95f);
            default: return new Color(0.5f, 0.5f, 0.55f);
        }
    }

    /// <summary>Cháº¥m cáº¥p: vÃ ng = Ä‘Ã£ cÃ³, xanh = cáº¥p sáº¯p nháº­n, tá»‘i = cÃ²n láº¡i (tá»›i cáº¥p tá»‘i Ä‘a trong tráº­n).</summary>
    private static void ShowPips(Transform pips, int owned, int cap)
    {
        float left = -(cap * PipSize + (cap - 1) * PipGap) * 0.5f + PipSize * 0.5f;
        for (int p = 0; p < pips.childCount; p++)
        {
            Image pip = pips.GetChild(p).GetComponent<Image>();
            bool shown = p < cap;
            pip.gameObject.SetActive(shown);
            if (!shown) continue;
            Place(pip.rectTransform, new Vector2(left + p * (PipSize + PipGap), 0f), new Vector2(PipSize, PipSize));
            pip.color = p < owned ? PipOwned : p == owned ? PipNext : PipEmpty;
        }
    }

    // ---------------------------------------------------------------------
    // HÃ ng Ã´ ká»¹ nÄƒng Ä‘ang cÃ³ (vÅ© khÃ­ | chá»‰ sá»‘)
    // ---------------------------------------------------------------------

    private void BuildSlotBar(RectTransform parent)
    {
        int total = RunSkillCatalog.MaxWeapons + PassiveSlots;
        float width = total * SlotSize + (total - 2) * SlotGap + SlotGroupGap;
        float x = -width * 0.5f + SlotSize * 0.5f;
        for (int i = 0; i < total; i++)
        {
            bool weapon = i < RunSkillCatalog.MaxWeapons;
            Image slot = AddImage(parent, "Slot_" + i, SlotEmpty);
            Place(slot.rectTransform, new Vector2(x, 410f), new Vector2(SlotSize, SlotSize));
            x += SlotSize + (i == RunSkillCatalog.MaxWeapons - 1 ? SlotGroupGap : SlotGap);

            Image icon = AddImage(slot.transform, "Icon", Color.white);
            icon.preserveAspect = true;
            Place(icon.rectTransform, Vector2.zero, new Vector2(SlotSize - 14f, SlotSize - 14f));

            TextMeshProUGUI level = Text(slot.transform, "", 26f, Color.white, "Lv");
            level.alignment = TextAlignmentOptions.BottomRight;
            Place(level.rectTransform, new Vector2(4f, -4f), new Vector2(SlotSize, SlotSize));

            (weapon ? weaponSlots : passiveSlots).Add(slot);
        }
    }

    private void RefreshSlots()
    {
        int w = 0, s = 0;
        foreach (KeyValuePair<SkillId, int> pair in skills.Owned)
        {
            if (pair.Value <= 0) continue;
            RunSkillCatalog.Skill skill = RunSkillCatalog.Get(pair.Key);
            if (!skill.IsCore) continue;
            List<Image> row = skill.IsWeapon ? weaponSlots : passiveSlots;
            int index = skill.IsWeapon ? w++ : s++;
            if (index < row.Count) FillSlot(row[index], skill, pair.Value);
        }
        for (; w < weaponSlots.Count; w++) FillSlot(weaponSlots[w], null, 0);
        for (; s < passiveSlots.Count; s++) FillSlot(passiveSlots[s], null, 0);
    }

    private void FillSlot(Image slot, RunSkillCatalog.Skill skill, int level)
    {
        Color tint = skill == null ? Color.clear : skill.IsWeapon ? WeaponTint : StatTint;
        slot.color = skill == null ? SlotEmpty : tint * 0.45f + new Color(0f, 0f, 0f, 0.55f);

        Image icon = slot.transform.Find("Icon").GetComponent<Image>();
        Sprite sprite = skill != null && art != null ? art.Icon(skill.Id) : null;
        icon.sprite = sprite;
        icon.enabled = skill != null;
        icon.color = sprite != null ? Color.white : tint;

        slot.transform.Find("Lv").GetComponent<TextMeshProUGUI>().text = skill != null ? level.ToString() : "";
    }

    private static int MaxSkillLevel()
    {
        int max = 1;
        foreach (RunSkillCatalog.Skill skill in RunSkillCatalog.All)
            max = Mathf.Max(max, skill.MaxLevel);
        return max;
    }

    private void Reroll()
    {
        if (rerollsLeft <= 0 || evolving) return;
        rerollsLeft--;
        choices = skills.RollChoices();
        ShowChoices();
    }

    private void Pick(int index)
    {
        if (!isOpen || choices == null || index >= choices.Count) return;
        isOpen = false;
        overlay.SetActive(false);
        Time.timeScale = 1f;
        skills.Choose(choices[index]);
    }

    // ---------------------------------------------------------------------
    // Tiá»‡n Ã­ch dá»±ng UI
    // ---------------------------------------------------------------------

    internal static RectTransform Rect(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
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

    internal static TextMeshProUGUI Text(Transform parent, string value, float size, Color color, string name = "Text")
    {
        TextMeshProUGUI text = Rect(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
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
