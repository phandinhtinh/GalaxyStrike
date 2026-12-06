using System;

namespace GalaxyStrike.Data
{
    /// <summary>
    /// Trang bị: 4 ô (Weapon / Armor / Engine / Chip) × 4 độ hiếm. Nâng cấp bằng Coin,
    /// gộp <see cref="MergeCount"/> món cùng ô + cùng độ hiếm thành 1 món hiếm hơn.
    /// Chỉ chứa dữ liệu + công thức; lưu trữ ở SaveManager, áp chỉ số ở PlayerController.
    /// </summary>
    public static class GearCatalog
    {
        public enum Slot { Weapon, Armor, Engine, Chip }
        public enum Rarity { Common, Rare, Epic, Legendary }

        public const int SlotCount = 4;
        public const int RarityCount = 4;
        public const int MergeCount = 3;

        public static readonly string[] SlotNames = { "WEAPON", "ARMOR", "ENGINE", "RUNE" };
        public static readonly string[] RarityNames = { "COMMON", "RARE", "EPIC", "LEGENDARY" };

        // Chủ đề Fantasy + Space: phép thuật, rune, rồng giữa vũ trụ.
        private static readonly string[,] ItemNames =
        {
            { "Star Wand", "Arcane Blaster", "Dragonfire Cannon", "Celestial Scepter" },
            { "Moonsteel Plate", "Runic Hull", "Dragonscale Armor", "Astral Aegis" },
            { "Wisp Thruster", "Phoenix Booster", "Comet Wings", "Nebula Drive" },
            { "Rune Stone", "Mana Crystal", "Prism Rune", "Cosmic Orb" },
        };

        /// <summary>Tổng chỉ số từ các món đang mặc.</summary>
        public struct Bonus
        {
            public int Damage;
            public int Health;
            /// <summary>% giảm chu kỳ bắn (0..50).</summary>
            public float FireRatePercent;
            /// <summary>% EXP nhận thêm trong trận.</summary>
            public float ExpPercent;

            public void Add(Slot slot, Rarity rarity, int level)
            {
                float value = StatValue(slot, rarity, level);
                switch (slot)
                {
                    case Slot.Weapon: Damage += (int)value; break;
                    case Slot.Armor: Health += (int)value; break;
                    case Slot.Engine: FireRatePercent = Math.Min(50f, FireRatePercent + value); break;
                    case Slot.Chip: ExpPercent += value; break;
                }
            }
        }

        public static string ItemName(Slot slot, Rarity rarity) => ItemNames[(int)slot, (int)rarity];

        public static int MaxLevel(Rarity rarity) => 10 + 10 * (int)rarity;

        /// <summary>Giá Coin để lên từ <paramref name="level"/> lên level + 1.</summary>
        public static int UpgradeCost(Rarity rarity, int level) => 50 * level * ((int)rarity + 1) + 50;

        /// <summary>Giá trị chỉ số: Weapon = +ATK, Armor = +HP, Engine = % tốc độ bắn, Chip = % EXP.</summary>
        public static float StatValue(Slot slot, Rarity rarity, int level)
        {
            int r = (int)rarity, l = Math.Max(1, level) - 1;
            switch (slot)
            {
                case Slot.Weapon: return new[] { 1, 2, 3, 5 }[r] + l / 6;
                case Slot.Armor: return new[] { 1, 1, 2, 3 }[r] + l / 10;
                case Slot.Engine: return new[] { 4f, 7f, 11f, 16f }[r] + l * 0.5f;
                default: return new[] { 10f, 15f, 25f, 40f }[r] + l;
            }
        }

        public static string Describe(Slot slot, Rarity rarity, int level)
        {
            float v = StatValue(slot, rarity, level);
            switch (slot)
            {
                case Slot.Weapon: return $"ATK +{v:0}";
                case Slot.Armor: return $"HP +{v:0}";
                case Slot.Engine: return $"FIRE RATE +{v:0.#}%";
                default: return $"EXP +{v:0}%";
            }
        }

        // Trọng số độ hiếm (Common, Rare, Epic, Legendary) theo nguồn rơi.
        public static readonly int[][] LootBoxWeights =
        {
            new[] { 80, 18, 2, 0 },   // Supply Crate
            new[] { 40, 45, 13, 2 },  // Tech Crate
            new[] { 0, 40, 45, 15 },  // Nova Crate
        };
        public static readonly int[] VictoryWeights = { 80, 20, 0, 0 };
        /// <summary>Xác suất rơi trang bị khi thắng một màn chiến dịch.</summary>
        public const float VictoryDropChance = 0.4f;

        /// <summary>Rút ô + độ hiếm. <paramref name="roll01"/> trong [0, 1).</summary>
        public static void Roll(int[] rarityWeights, float roll01, out Slot slot, out Rarity rarity)
        {
            float roll = Math.Max(0f, Math.Min(roll01, 0.999999f));
            slot = (Slot)(int)(roll * SlotCount);
            // Dùng phần lẻ còn lại cho độ hiếm để một số ngẫu nhiên là đủ.
            float rest = roll * SlotCount - (int)slot;

            int total = 0;
            foreach (int w in rarityWeights) total += w;
            int pick = (int)(rest * total);
            for (int i = 0; i < rarityWeights.Length; i++)
            {
                pick -= rarityWeights[i];
                if (pick < 0) { rarity = (Rarity)i; return; }
            }
            rarity = Rarity.Common;
        }
    }
}
