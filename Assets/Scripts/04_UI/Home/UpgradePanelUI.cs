using System.Collections.Generic;
using GalaxyStrike.Data;
using GalaxyStrike.Save;
using GalaxyStrike.UI.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Refreshes the scene-authored upgrade screen (built by GalaxyStrikeUpgradeLayoutBuilder)
/// and applies purchased upgrades.</summary>
public class UpgradePanelUI : MonoBehaviour
{
    [Header("--- Data ---")]
    [Tooltip("ShipDataSO list used to show base stats for the selected ship")]
    [SerializeField] private ShipDataSO[] allShipsData;

    private static readonly ShipUpgradeType[] UpgradeOrder =
    {
        ShipUpgradeType.Damage,
        ShipUpgradeType.FireRate,
        ShipUpgradeType.MaxHealth,
        ShipUpgradeType.MoveSpeed
    };

    private static readonly Color PipEmpty = new Color32(14, 26, 60, 255);
    private static readonly Color Gold = new Color32(255, 213, 74, 255);
    private static readonly Color NextGreen = new Color32(92, 255, 138, 255);

    private readonly Dictionary<ShipUpgradeType, UpgradeRow> rows = new Dictionary<ShipUpgradeType, UpgradeRow>();

    private Image showcaseShip;
    private TextMeshProUGUI summaryValue;

    private sealed class UpgradeRow
    {
        public TextMeshProUGUI values;
        public TextMeshProUGUI level;
        public ShopPanelGraphic[] pips;
        public Button button;
        public ShopPanelGraphic buttonFrame;
        public TextMeshProUGUI label;
        public GameObject costRow;
        public TextMeshProUGUI cost;
    }

    private void OnEnable()
    {
        BindLayout();
        SaveManager save = SaveManager.Instance;
        if (save != null)
            save.OnDataChanged += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        SaveManager save = FindFirstObjectByType<SaveManager>();
        if (save != null)
            save.OnDataChanged -= Refresh;
    }

    private void BindLayout()
    {
        rows.Clear();

        Transform ship = transform.Find("Ship_Showcase/Ship");
        showcaseShip = ship != null ? ship.GetComponent<Image>() : null;
        summaryValue = FindText(transform, "Summary/Value");

        foreach (ShipUpgradeType type in UpgradeOrder)
        {
            Transform rowTransform = transform.Find("Upgrade_Rows/UpgradeRow_" + type);
            if (rowTransform == null)
                continue;

            Transform pips = rowTransform.Find("Pips");
            Transform buttonTransform = rowTransform.Find("UpgradeButton");
            UpgradeRow row = new UpgradeRow
            {
                values = FindText(rowTransform, "Values"),
                level = FindText(rowTransform, "Level"),
                pips = pips != null ? pips.GetComponentsInChildren<ShopPanelGraphic>(true) : new ShopPanelGraphic[0],
                button = buttonTransform != null ? buttonTransform.GetComponent<Button>() : null,
                buttonFrame = buttonTransform != null ? buttonTransform.GetComponent<ShopPanelGraphic>() : null,
                label = FindText(rowTransform, "UpgradeButton/Label"),
                cost = FindText(rowTransform, "UpgradeButton/Cost_Row/Cost")
            };
            Transform costRow = rowTransform.Find("UpgradeButton/Cost_Row");
            row.costRow = costRow != null ? costRow.gameObject : null;

            if (row.button != null)
            {
                ShipUpgradeType capturedType = type;
                row.button.onClick.RemoveAllListeners();
                row.button.onClick.AddListener(() => OnUpgradeButtonClicked(capturedType));
            }

            rows[type] = row;
        }
    }

    private static TextMeshProUGUI FindText(Transform parent, string path)
    {
        Transform child = parent.Find(path);
        return child != null ? child.GetComponent<TextMeshProUGUI>() : null;
    }

    /// <summary>Called by the row buttons after binding (also safe for direct UnityEvent use).</summary>
    public void OnUpgradeButtonClicked(ShipUpgradeType type)
    {
        SaveManager save = SaveManager.Instance;
        if (save == null)
            return;

        if (!save.TryUpgrade(type))
        {
            if (save.IsUpgradeMaxed(type))
                GalaxyStrike.UI.Toast.Show($"{UpgradeTitle(type)} is already at max level.", GalaxyStrike.UI.ToastKind.Info);
            else
                GalaxyStrike.UI.Toast.Show(
                    $"Not enough coins! Need {save.GetUpgradeCost(type):N0}, you have {save.Coins:N0}.",
                    GalaxyStrike.UI.ToastKind.Warning);
            Refresh();
            return;
        }

        if (AudioManager.Instance != null && AudioManager.Instance.buttonClickSFX != null)
            AudioManager.Instance.PlaySFX(AudioManager.Instance.buttonClickSFX);
        AudioManager.Play(SfxCue.Reward);
        GalaxyStrike.UI.Toast.Show($"{UpgradeTitle(type)} upgraded to Lv.{save.GetUpgradeLevel(type)}!",
            GalaxyStrike.UI.ToastKind.Success);

        Refresh();
    }

    public static string UpgradeTitle(ShipUpgradeType type)
    {
        switch (type)
        {
            case ShipUpgradeType.Damage: return "Firepower";
            case ShipUpgradeType.FireRate: return "Fire Rate";
            case ShipUpgradeType.MaxHealth: return "Max HP";
            case ShipUpgradeType.MoveSpeed: return "Move Speed";
            default: return type.ToString();
        }
    }

    /// <summary>One colour per stat, used for the row rim, icon badge and level pips.</summary>
    public static Color AccentColor(ShipUpgradeType type)
    {
        switch (type)
        {
            case ShipUpgradeType.Damage: return new Color32(255, 92, 72, 255);
            case ShipUpgradeType.FireRate: return new Color32(255, 196, 40, 255);
            case ShipUpgradeType.MaxHealth: return new Color32(92, 220, 92, 255);
            default: return new Color32(40, 200, 255, 255);
        }
    }

    public static string IconName(ShipUpgradeType type)
    {
        switch (type)
        {
            case ShipUpgradeType.Damage: return "upg_firepower";
            case ShipUpgradeType.FireRate: return "upg_firerate";
            case ShipUpgradeType.MaxHealth: return "upg_maxhp";
            default: return "upg_movespeed";
        }
    }

    /// <summary>Updates values and costs from the existing save data/catalog.</summary>
    public void Refresh()
    {
        SaveManager save = SaveManager.Instance;
        if (save == null)
            return;

        ShipDataSO ship = GetSelectedShip(save);
        if (showcaseShip != null && ship != null && ship.shipSprite != null)
            showcaseShip.sprite = ship.shipSprite;
        int baseHealth = ship != null ? ship.maxHealth : 3;
        float baseFireRate = ship != null ? ship.fireRate : 0.5f;
        float baseMoveSpeed = ship != null ? ship.moveSpeed : 8f;

        int totalLevels = 0;
        foreach (ShipUpgradeType type in UpgradeOrder)
        {
            int level = save.GetUpgradeLevel(type);
            totalLevels += level;
            if (!rows.TryGetValue(type, out UpgradeRow row))
                continue;

            bool maxed = save.IsUpgradeMaxed(type);
            string current = FormatValue(type, level, baseHealth, baseFireRate, baseMoveSpeed);
            if (row.values != null)
                row.values.text = maxed
                    ? current
                    : current + "  <color=#" + ColorUtility.ToHtmlStringRGB(NextGreen) + ">→ " +
                      FormatValue(type, level + 1, baseHealth, baseFireRate, baseMoveSpeed) + "</color>";
            if (row.level != null)
                row.level.text = "Lv." + level;

            Color accent = AccentColor(type);
            for (int i = 0; i < row.pips.Length; i++)
            {
                bool filled = i < level;
                row.pips[i].topColor = filled ? Color.Lerp(accent, Color.white, 0.3f) : PipEmpty;
                row.pips[i].bottomColor = filled ? accent : PipEmpty;
                row.pips[i].SetVerticesDirty();
            }

            int cost = maxed ? 0 : save.GetUpgradeCost(type);
            bool affordable = !maxed && save.Coins >= cost;
            if (row.cost != null)
            {
                row.cost.text = cost.ToString("N0");
                row.cost.color = affordable ? Color.white : new Color32(255, 128, 128, 255);
            }
            if (row.costRow != null)
                row.costRow.SetActive(!maxed);
            if (row.label != null)
            {
                row.label.text = maxed ? "MAX" : "UPGRADE";
                RectTransform labelRect = row.label.rectTransform;
                labelRect.anchorMin = new Vector2(0f, maxed ? 0.06f : 0.5f);
            }
            // Unaffordable stays clickable so the tap explains why (toast) instead of doing nothing.
            if (row.button != null)
                row.button.interactable = !maxed;
            if (row.buttonFrame != null)
                PaintButton(row.buttonFrame, maxed ? ButtonState.Max : affordable ? ButtonState.Ready : ButtonState.Locked);
        }

        if (summaryValue != null)
            summaryValue.text = totalLevels + "/" + UpgradeOrder.Length * ShipUpgradeCatalog.MaxLevel;
    }

    private enum ButtonState { Ready, Locked, Max }

    private static void PaintButton(ShopPanelGraphic frame, ButtonState state)
    {
        switch (state)
        {
            case ButtonState.Ready:
                frame.topColor = new Color32(124, 232, 84, 255);
                frame.bottomColor = new Color32(38, 158, 52, 255);
                frame.borderColor = new Color32(196, 255, 128, 255);
                break;
            case ButtonState.Locked:
                frame.topColor = new Color32(78, 96, 136, 255);
                frame.bottomColor = new Color32(46, 60, 98, 255);
                frame.borderColor = new Color32(118, 138, 178, 255);
                break;
            default:
                frame.topColor = new Color32(255, 214, 80, 255);
                frame.bottomColor = new Color32(232, 150, 20, 255);
                frame.borderColor = new Color32(255, 240, 160, 255);
                break;
        }
        frame.SetVerticesDirty();
    }

    private ShipDataSO GetSelectedShip(SaveManager save)
    {
        if (allShipsData == null || allShipsData.Length == 0)
            return null;

        int index = save.SelectedShipIndex;
        return index >= 0 && index < allShipsData.Length ? allShipsData[index] : null;
    }

    private static string FormatValue(ShipUpgradeType type, int level,
        int baseHealth, float baseFireRate, float baseMoveSpeed)
    {
        switch (type)
        {
            case ShipUpgradeType.Damage:
                return "x" + ShipUpgradeCatalog.ApplyDamage(1, level);
            case ShipUpgradeType.FireRate:
                return ShipUpgradeCatalog.ApplyFireRate(baseFireRate, level).ToString("0.00") + "s";
            case ShipUpgradeType.MaxHealth:
                return ShipUpgradeCatalog.ApplyHealth(baseHealth, level) + " HP";
            default:
                return ShipUpgradeCatalog.ApplyMoveSpeed(baseMoveSpeed, level).ToString("0.0");
        }
    }
}
