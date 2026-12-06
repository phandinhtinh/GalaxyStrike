using System;

namespace GalaxyStrike.Data
{
    /// <summary>
    /// Phi công (khoa học viễn tưởng, chibi giống game gốc): mỗi người một chỉ số bị động, chỉ phi công đang chọn có hiệu lực.
    /// Mở khoá bằng Coin hoặc Gem, nâng cấp bằng Coin. Level 0 = chưa mở.
    /// </summary>
    public static class PilotCatalog
    {
        public enum Stat { Health, Exp, Damage, FireRate }

        public sealed class Pilot
        {
            public string Name, Title;
            public Stat Stat;
            public int UnlockCoins, UnlockGems;
        }

        public const int MaxLevel = 10;

        public static readonly Pilot[] All =
        {
            new Pilot { Name = "NOVA", Title = "Rookie Ace", Stat = Stat.Health },
            new Pilot { Name = "LYRA", Title = "Tech Hacker", Stat = Stat.Exp, UnlockCoins = 3000 },
            new Pilot { Name = "REX", Title = "Cyborg Gunner", Stat = Stat.Damage, UnlockGems = 150 },
            new Pilot { Name = "BOLT", Title = "Android Ace", Stat = Stat.FireRate, UnlockGems = 300 },
        };

        public static int Count => All.Length;

        /// <summary>Nova mở sẵn ở level 1.</summary>
        public static int DefaultLevel(int id) => id == 0 ? 1 : 0;

        /// <summary>Coin để lên từ <paramref name="level"/> lên level + 1.</summary>
        public static int UpgradeCost(int level) => 300 * level;

        /// <summary>Giá trị chỉ số ở level (đơn vị như GearCatalog.Bonus: HP, %EXP, ATK, %tốc bắn).</summary>
        public static float StatValue(Stat stat, int level)
        {
            if (level <= 0) return 0f;
            switch (stat)
            {
                case Stat.Health: return 1 + (level - 1) / 4;      // 1..3
                case Stat.Exp: return 10 + 2 * (level - 1);         // 10..28 %
                case Stat.Damage: return 1 + (level - 1) / 3;       // 1..4
                default: return 6 + (level - 1);                    // 6..15 %
            }
        }

        public static void AddTo(ref GearCatalog.Bonus bonus, int id, int level)
        {
            if (id < 0 || id >= Count) return;
            float value = StatValue(All[id].Stat, level);
            switch (All[id].Stat)
            {
                case Stat.Health: bonus.Health += (int)value; break;
                case Stat.Exp: bonus.ExpPercent += value; break;
                case Stat.Damage: bonus.Damage += (int)value; break;
                default: bonus.FireRatePercent = Math.Min(50f, bonus.FireRatePercent + value); break;
            }
        }

        public static string Describe(Stat stat, float value)
        {
            switch (stat)
            {
                case Stat.Health: return $"HP +{value:0}";
                case Stat.Exp: return $"EXP +{value:0}%";
                case Stat.Damage: return $"ATK +{value:0}";
                default: return $"FIRE RATE +{value:0}%";
            }
        }
    }
}
